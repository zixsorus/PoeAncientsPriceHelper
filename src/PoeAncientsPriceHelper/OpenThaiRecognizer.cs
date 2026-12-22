using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.ML.OnnxRuntime;

namespace PoeAncientsPriceHelper;

// iApp OpenThai 2.2 OCR Text. ThaiPaperPanel already finds each label and
// normalizes the background, so only the line recognizer and alphabet are needed.
internal sealed class OpenThaiRecognizer : IDisposable
{
    private const int Height = 48;
    private readonly InferenceSession _session;
    private readonly string[] _alphabet;

    internal OpenThaiRecognizer(string directory)
    {
        byte[] ReadVerified(string file, string hash)
        {
            var bytes = File.ReadAllBytes(Path.Combine(directory, file));
            if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)) != hash)
                throw new InvalidDataException("Unexpected OCR model: " + file);
            return bytes;
        }

        var dict = ReadVerified("openthai-rec_dict.txt", "259EF2636CEC0EEAE225AE9FD9A63FA9305285650C22D7EC34FE8A82B24C2F1A");
        _alphabet = ["", .. Encoding.UTF8.GetString(dict).Split('\n', StringSplitOptions.RemoveEmptyEntries), " "];
        var model = ReadVerified("openthai-rec.onnx", "82EC89533346FAADCB30DF96703DAD2DD7521DE65709E60D83FD9745B8968124");
        using var options = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1 };
        _session = new InferenceSession(model, options);
    }

    internal (OcrRow Row, float Confidence) Read(Bitmap paper, Rectangle box, bool retry)
    {
        int center = box.Top + box.Height / 2;
        if (box.Height < 10 || box.Width < 16) return (new OcrRow("", "", center), 0);
        // Change character width and contrast on a second pass without changing the model input height.
        int width = (int)Math.Ceiling((retry ? 1.15 : 1.0) * Height * box.Width / box.Height);
        if (width is < 16 or > 3200)
            return (new OcrRow("", "", center), 0);

        // NCHW input, three identical grey planes, normalized to [-1, 1].
        using var scaled = new Bitmap(width, Height, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(scaled))
        {
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(paper, new Rectangle(0, 0, width, Height), box, GraphicsUnit.Pixel);
        }
        int size = width * Height;
        using var input = OrtValue.CreateAllocatedTensorValue(OrtAllocator.DefaultInstance,
            Microsoft.ML.OnnxRuntime.Tensors.TensorElementType.Float, [1, 3, Height, width]);
        var data = input.GetTensorMutableDataAsSpan<float>();
        var bits = scaled.LockBits(new Rectangle(0, 0, width, Height), ImageLockMode.ReadOnly, scaled.PixelFormat);
        try
        {
            var line = new byte[3 * width];
            for (int y = 0; y < Height; y++)
            {
                Marshal.Copy(bits.Scan0 + y * bits.Stride, line, 0, line.Length);
                for (int x = 0; x < width; x++)
                {
                    float pixel = line[3 * x] / 127.5f - 1f;
                    data[y * width + x] = retry ? Math.Clamp(pixel * 1.6f, -1f, 1f) : pixel;
                }
            }
        }
        finally { scaled.UnlockBits(bits); }
        data[..size].CopyTo(data[size..]);
        data[..size].CopyTo(data[(2 * size)..]);

        using var options = new RunOptions();
        using var outputs = _session.Run(options, ["x"], [input], ["probs"]);
        var (text, confidence) = Decode(outputs[0].GetTensorDataAsSpan<float>(), _alphabet);
        return (ThaiPanel.Parse(text, center), confidence);
    }

    // CTC: collapse repeated predictions, except when separated by a blank.
    internal static (string Text, float Confidence) Decode(ReadOnlySpan<float> scores, string[] alphabet)
    {
        var text = new StringBuilder();
        int previous = 0, count = 0;
        float total = 0;
        for (int i = 0; i < scores.Length; i += alphabet.Length)
        {
            var frame = scores.Slice(i, alphabet.Length);
            int best = 0;
            for (int j = 1; j < frame.Length; j++)
                if (frame[j] > frame[best]) best = j;
            if (best != 0 && best != previous)
            {
                text.Append(alphabet[best]);
                total += frame[best];
                count++;
            }
            previous = best;
        }
        return (text.ToString(), count == 0 ? 0 : total / count);
    }

    public void Dispose() => _session.Dispose();
}
