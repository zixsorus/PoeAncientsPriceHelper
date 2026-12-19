using System.Diagnostics;
using System.Drawing;
using System.Text.Json;
using PoeAncientsPriceHelper;
using Xunit.Abstractions;

namespace PoeAncientsPriceHelper.Tests;

// Longer run. These generated labels are a reproducible OCR smoke test, not game footage.
public class ThaiBenchmarkTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(20)]
    [InlineData(26)]
    public void FullCatalogue(int px)
    {
        var (hits, count) = ScanLabels(px, false);
        Assert.True(hits >= count * 0.95, $"{px}px: {hits}/{count} correct");
    }

    [Fact]
    public void ShuffledStacks()
    {
        var small = ScanLabels(22, true);
        var large = ScanLabels(28, true);
        Assert.Equal(100, small.Count + large.Count);
        Assert.InRange(small.Hits + large.Hits, 95, 100);
    }

    private (int Hits, int Count) ScanLabels(int px, bool shuffled)
    {
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(
            AppContext.BaseDirectory, "locales", "th.json")));
        var labels = json.RootElement.GetProperty("entries").EnumerateObject().ToList();
        var names = NameTranslator.ForLanguage("th");
        string Expected(JsonProperty p) => NameNormalizer.Normalize(p.Name) +
            (p.Name.StartsWith("Uncut ") || p.Name == "Thaumaturgic Flux" ? " level 19" : "");
        var prices = labels.ToDictionary(Expected, _ => new PriceEntry(2, 10));
        using var scanner = new ThaiPricePanelScanner(ThaiPricePanelScanner.Models);
        var wrong = new List<string>();
        if (shuffled)
        {
            var rng = new Random(871 + px);
            labels = labels.OrderBy(_ => rng.Next()).Take(50).ToList();
        }
        int Count(int i) => shuffled ? 2 * i + 3 : i + 1;
        var times = new List<double>();
        int hits = 0;
        using var font = new Font("Tahoma", px, GraphicsUnit.Pixel);
        int step = px * 2;
        int width = px * 34;
        foreach (var batch in labels.Chunk(10))
        {
            using var panel = new Bitmap(width, step * batch.Length + 10);
            using (var g = Graphics.FromImage(panel))
            {
                g.Clear(Color.FromArgb(20, 18, 16));
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                for (int i = 0; i < batch.Length; i++)
                {
                    var p = batch[i];
                    string level = Expected(p).EndsWith("19") ? " (เลเวล 19)" : "";
                    g.DrawString($"{Count(i)}x {p.Value.GetString()}{level}", font, Brushes.Wheat, width * .32f, i * step + px * .3f);
                }
            }
            var clock = Stopwatch.StartNew();
            var rows = scanner.Scan(panel);
            times.Add(clock.Elapsed.TotalMilliseconds);
            var matched = new HashSet<int>();
            foreach (var row in rows)
            {
                var price = ThaiPanel.Price(row, names, prices);
                int i = row.CenterY / step;
                if (!price.HasPrice) { output.WriteLine($"MISS {px} {row.RawText} => {row.NormalizedName}"); continue; }
                if (i >= batch.Length || price.Name != Expected(batch[i]) || price.Multiplier != Count(i) || !matched.Add(i))
                    wrong.Add($"{px}px {row.RawText} => {price.Name} x{price.Multiplier}, expected line {i+1}");
                else hits++;
            }
        }
        times.Sort();
        output.WriteLine($"SUMMARY {px}px {hits}/{labels.Count} correct, panel median {times[times.Count/2]:F0}ms, p95 {times[(int)Math.Ceiling(.95*times.Count)-1]:F0}ms");
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
        return (hits, labels.Count);
    }
}
