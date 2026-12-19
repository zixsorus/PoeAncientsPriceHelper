using System.Drawing;
using PoeAncientsPriceHelper;

namespace PoeAncientsPriceHelper.Tests;

public class ThaiScannerTests
{
    [Fact]
    public void MissingModelsNeverSelectEnglish()
    {
        using var dir = new TempDir();
        Assert.Throws<FileNotFoundException>(() => new ThaiPricePanelScanner(dir.Path));
    }

    [Fact]
    public void BrokenModelIsRejectedBeforeBilingualEngineCanSilentlyFallBack()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "tha.traineddata"), "corrupt");
        File.Copy(Path.Combine(ThaiPricePanelScanner.Models, "eng.traineddata"), Path.Combine(dir.Path, "eng.traineddata"));
        Assert.Throws<InvalidDataException>(() => new ThaiPricePanelScanner(dir.Path));
    }

    [Fact]
    public void ForkKeepsItsOwnConfiguration()
    {
        Assert.Equal("PoeAncientsPriceHelper-TH", Path.GetFileName(AppPaths.DataDir));
    }

    [Fact]
    public void BilingualImageProducesSeparateRows()
    {
        using var panel = new Bitmap(900, 270);
        using var g = Graphics.FromImage(panel);
        g.Clear(Color.Black);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var font = new Font("Tahoma", 26, GraphicsUnit.Pixel);
        string[] expected = ["Chaos Orb", "Chaos Orb ชั้นสูง", "Chaos Orb ไร้ที่ติ", "อักขระเหล็ก", "Divine Orb"];
        for (int i = 0; i < expected.Length; i++)
            g.DrawString(expected[i], font, Brushes.White, 286, 12 + 50*i);
        using var scanner = new ThaiPricePanelScanner(ThaiPricePanelScanner.Models, Console.WriteLine);
        var rows = scanner.Scan(panel);
        var names = NameTranslator.ForLanguage("th");
        var prices = new Dictionary<string, PriceEntry>();
        foreach (var label in expected) prices[names.Translate(NameNormalizer.Normalize(label))] = new(1, 1);
        int hits = 0;
        foreach (var row in rows)
        {
            var price = ThaiPanel.Price(row, names, prices);
            if (!price.HasPrice) continue;
            int index = (row.CenterY - 4) / 50;
            Assert.InRange(index, 0, expected.Length - 1);
            Assert.Equal(names.Translate(NameNormalizer.Normalize(expected[index])), price.Name);
            hits++;
        }
        Assert.True(hits >= 4, string.Join(" | ", rows.Select(r => $"{r.CenterY}: {r.RawText} → {r.NormalizedName}")));
    }
}
