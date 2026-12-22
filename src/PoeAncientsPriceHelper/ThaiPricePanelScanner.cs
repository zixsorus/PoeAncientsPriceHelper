using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PoeAncientsPriceHelper;

internal interface IPricePanelScanner : IDisposable
{
    IReadOnlyList<OcrRow> Scan(Bitmap regionBitmap);
    void IDisposable.Dispose() { } // Windows.Media.Ocr has no disposable engine.
}

internal static class PricePanelScanner
{
    internal static bool IsThai(string? language) => string.Equals(language, "th", StringComparison.OrdinalIgnoreCase);

    internal static IPricePanelScanner Create(string? language, Action<string>? log = null, bool debug = false, NameTranslator? names = null) =>
        IsThai(language) ? new ThaiPricePanelScanner(ThaiPricePanelScanner.Models, debug ? log : null, names)
                         : new OcrScanner(log, debug, language);
}

// Kept alive for the whole scan session. No subprocess, network calls, or frame files.
internal sealed class ThaiPricePanelScanner : IPricePanelScanner
{
    internal static string Models => Path.Combine(AppContext.BaseDirectory, "openthai");
    private readonly OpenThaiRecognizer _reader;
    private readonly NameTranslator _names;
    private readonly Action<string>? _log;

    public ThaiPricePanelScanner(string models, Action<string>? log = null, NameTranslator? names = null)
    {
        _names = names ?? NameTranslator.ForLanguage("th");
        _reader = new OpenThaiRecognizer(models);
        _log = log;
    }

    public IReadOnlyList<OcrRow> Scan(Bitmap regionBitmap)
    {
        var labels = new List<Rectangle>();
        using var paper = ThaiPaperPanel.Prepare(regionBitmap, _log, labels);
        if (paper != null) return Recognize(paper, labels, requireCount: true);

        // Light text on a dark background has no paper separators.
        int left = Math.Max(1, (int)(regionBitmap.Width * OcrScanner.IconColumnFraction));
        int width = regionBitmap.Width - left - (int)(regionBitmap.Width * OcrScanner.RightTrimFraction);
        if (width < 8 || regionBitmap.Height < 8) return [];
        using var crop = OcrScanner.CropBitmap(regionBitmap, left, 0, width, regionBitmap.Height);
        using var inverted = OcrScanner.Preprocess(crop);
        return Recognize(inverted, DarkLabels(inverted), requireCount: false);
    }

    private List<OcrRow> Recognize(Bitmap image, IEnumerable<Rectangle> labels, bool requireCount)
    {
        var rows = new List<OcrRow>();
        foreach (var box in labels)
        {
            if (box.Width == 0)
            {
                // A clipped label still needs a placeholder at the correct height.
                rows.Add(new OcrRow("", "", box.Top + box.Height / 2));
                continue;
            }
            var (first, score) = _reader.Read(image, box, retry: false);
            _log?.Invoke($"OpenThai y={first.CenterY} confidence={score:P1} '{first.RawText}'");
            var key = ThaiPanel.Key(first, _names);
            if (score >= 0.90f && (!requireCount || first.MultiplierExplicit) && key != null)
            {
                rows.Add(first);
                continue;
            }

            var (second, secondScore) = _reader.Read(image, box, retry: true);
            _log?.Invoke($"OpenThai retry y={second.CenterY} confidence={secondScore:P1} '{second.RawText}'");
            bool accept = secondScore >= 0.90f && (!requireCount || second.MultiplierExplicit)
                && ThaiPanel.Key(second, _names) is { } secondKey
                && (key != null
                    ? key == secondKey && first.MultiplierExplicit == second.MultiplierExplicit
                        && first.Multiplier == second.Multiplier
                    : ThaiPanel.ConfirmSingleStack(first, second, _names)
                        || ThaiPanel.ConfirmCurrency(first, second, _names)
                        || ThaiPanel.ConsistentRetry(first, second));
            rows.Add(accept ? second : first with { NormalizedName = "" });
        }
        return rows;
    }

    // Group ink by y, bridging small gaps between Thai marks and base glyphs.
    // The crop only removes columns so the y coordinates still match the overlay.
    private static List<Rectangle> DarkLabels(Bitmap image)
    {
        int w = image.Width, h = image.Height;
        var labels = new List<Rectangle>();
        var bits = image.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            var line = new byte[w * 3];
            int top = -1, bottom = -1, left = w, right = 0;
            for (int y = 0; y < h + 7; y++)
            {
                if (y < h)
                {
                    Marshal.Copy(bits.Scan0 + y * bits.Stride, line, 0, line.Length);
                    for (int x = 0; x < w; x++)
                    {
                        if (line[3*x+1] >= 125) continue;
                        if (top < 0) top = y;
                        bottom = y + 1;
                        left = Math.Min(left, x);
                        right = Math.Max(right, x + 1);
                    }
                }
                if (top < 0 || y - bottom < 6) continue;
                int height = bottom - top;
                if (height >= 7 && right - left >= 16)
                {
                    int pad = Math.Clamp(height / 5, 3, 7);
                    var box = Rectangle.FromLTRB(Math.Max(0, left - pad), Math.Max(0, top - pad),
                        Math.Min(w, right + pad), Math.Min(h, bottom + pad));
                    labels.Add(left < 3 || right >= w - 3 ? box with { Width = 0 } : box);
                }
                top = -1;
                left = w;
                right = 0;
            }
        }
        finally { image.UnlockBits(bits); }
        return labels;
    }

    public void Dispose() => _reader.Dispose();
}
