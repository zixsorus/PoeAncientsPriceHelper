using System.Drawing;
using ImageFormat = System.Drawing.Imaging.ImageFormat;
using Tesseract;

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
    internal static string Models => Path.Combine(AppContext.BaseDirectory, "tessdata");
    private readonly TesseractEngine _engine;
    private readonly NameTranslator _names;
    private readonly Action<string>? _log;

    public ThaiPricePanelScanner(string models, Action<string>? log = null, NameTranslator? names = null)
    {
        // The native engine can silently load only one of the two requested languages.
        // Verify both pinned model files before loading it.
        void Verify(string file, string hash)
        {
            using var stream = File.OpenRead(Path.Combine(models, file));
            if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream)) != hash)
                throw new InvalidDataException("Unexpected OCR model: " + file);
        }
        Verify("tha.traineddata", "294227CC2D1292B0ACB28D61D4115C88252B96D466CA90B417CF4CF0C67BF07C");
        Verify("eng.traineddata", "7D4322BD2A7749724879683FC3912CB542F19906C83BCC1A52132556427170B2");
        _names = names ?? NameTranslator.ForLanguage("th");
        _engine = new TesseractEngine(models, "tha+eng", EngineMode.LstmOnly);
        _log = log;
    }

    public IReadOnlyList<OcrRow> Scan(Bitmap regionBitmap)
    {
        using var paper = ThaiPaperPanel.Prepare(regionBitmap, _log);
        if (paper != null) return Recognize(paper);

        int left = Math.Max(1, (int)(regionBitmap.Width * OcrScanner.IconColumnFraction));
        int width = regionBitmap.Width - left - (int)(regionBitmap.Width * OcrScanner.RightTrimFraction);
        if (width < 8 || regionBitmap.Height < 8) return [];
        using var crop = OcrScanner.CropBitmap(regionBitmap, left, 0, width, regionBitmap.Height);
        using var inverted = OcrScanner.Preprocess(crop);
        return Recognize(inverted);
    }

    private List<OcrRow> Recognize(Bitmap inverted)
    {
        int width = inverted.Width;
        int scale = Math.Clamp(2400 / Math.Max(width, inverted.Height), 1, 2);
        using var image = OcrScanner.Upscale(inverted, scale);
        var isolatedReads = new HashSet<OcrRow>();
        var rows = Read(image, scale, PageSegMode.SingleBlock, isolatedReads);
        if (scale == 1) return rows;
        for (int i = 0; i < rows.Count; i++)
        {
            var first = rows[i];
            if (ThaiPanel.Key(first, _names) != null) continue;
            if (isolatedReads.Contains(first))
            {
                // Bound the first/last row too: an empty page can extend far below the label.
                bool checkStack = ThaiPanel.NeedsSingleStackRead(first);
                int radius = Math.Min(checkStack ? 20 : 32, Math.Min(
                    i == 0 ? 32 : (first.CenterY - rows[i-1].CenterY) / 2,
                    i == rows.Count-1 ? 32 : (rows[i+1].CenterY - first.CenterY) / 2));
                if (radius < 8) continue;
                int y0 = Math.Max(0, first.CenterY - radius);
                int y1 = Math.Min(inverted.Height, first.CenterY + radius);
                using var band = OcrScanner.CropBitmap(inverted, 0, y0, width, y1 - y0);
                // A different scale helps distinguish the marker from Thai glyphs.
                // Only the damaged-stack path needs a second scale.
                ReadOnlySpan<int> scales = checkStack ? [1, 4] : [scale];
                foreach (int factor in scales)
                {
                    using var line = factor == 1 ? null : OcrScanner.Upscale(band, factor);
                    var retry = Read(line ?? band, factor, PageSegMode.SingleLine);
                    if (retry.Count != 1 || Math.Abs(retry[0].CenterY + y0 - first.CenterY) > 4) continue;
                    bool confirmed = checkStack
                        ? ThaiPanel.ConfirmSingleStack(first, retry[0], _names)
                        : ThaiPanel.ConfirmCurrency(first, retry[0], _names);
                    if (!confirmed) continue;
                    rows[i] = retry[0] with { CenterY = first.CenterY };
                    break;
                }
                continue;
            }
            if (first.NormalizedName.Length == 0) continue;
            int top = i == 0 ? 0 : (rows[i-1].CenterY + first.CenterY) / 2;
            int bottom = i == rows.Count-1 ? inverted.Height : (rows[i+1].CenterY + first.CenterY) / 2;
            if (bottom - top is < 12 or > 100) continue;
            using var strip = OcrScanner.CropBitmap(inverted, 0, top, width, bottom - top);
            var second = Read(strip, 1, PageSegMode.SingleLine);
            if (second.Count == 1 && Math.Abs(second[0].CenterY + top - first.CenterY) <= 4
                && ThaiPanel.ConsistentRetry(first, second[0]) && ThaiPanel.Key(second[0], _names) != null)
                rows[i] = second[0] with { CenterY = first.CenterY };
        }
        return rows;
    }

    private List<OcrRow> Read(Bitmap image, int scale, PageSegMode mode, HashSet<OcrRow>? isolatedReads = null)
    {
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Bmp);
        using var pix = Pix.LoadFromMemory(stream.ToArray());
        using var page = _engine.Process(pix, mode);
        using var it = page.GetIterator();
        const PageIteratorLevel line = PageIteratorLevel.TextLine;
        List<OcrRow> rows = [];
        it.Begin();
        do
        {
            if (!it.TryGetBoundingBox(line, out var box)) continue;
            string raw = it.GetText(line)?.Trim() ?? "";
            if (raw.Length == 0) continue;
            var bounds = Rectangle.FromLTRB(box.X1, box.Y1, box.X2, box.Y2);
            int y = (box.Y1 + box.Y2) / (2 * scale);
            var row = ThaiPanel.Parse(raw, y);
            float confidence = it.GetConfidence(line);
            bool uncertain = confidence < 50 || bounds.Left < 3 || ThaiPanel.TailUncertain(image, bounds);
            _log?.Invoke($"Thai OCR {mode} y={y} confidence={confidence:F0} uncertain={uncertain} '{raw}'");
            if (!uncertain && isolatedReads != null &&
                (ThaiPanel.NeedsCurrencyRead(row) || ThaiPanel.NeedsSingleStackRead(row)))
                isolatedReads.Add(row);
            rows.Add(uncertain ? row with { NormalizedName = "" } : row);
        } while (it.Next(line));
        return rows.OrderBy(r => r.CenterY).ToList();
    }

    public void Dispose() => _engine.Dispose();
}
