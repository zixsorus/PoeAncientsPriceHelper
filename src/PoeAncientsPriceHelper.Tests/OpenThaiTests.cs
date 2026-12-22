using System.Drawing;

namespace PoeAncientsPriceHelper.Tests;

public class OpenThaiTests
{
    [Fact]
    public void DecoderPreservesRepeatedDigitsAcrossBlanksAndThaiMarks()
    {
        string[] chars = ["", "1", "x", "ก", "ั"];
        var scores = new List<float>();
        foreach (int id in new[] { 1, 1, 0, 1, 2, 0, 3, 4, 4 })
            for (int j = 0; j < chars.Length; j++)
                scores.Add(j == id ? 0.95f : 0.01f);
        var (text, confidence) = OpenThaiRecognizer.Decode(scores.ToArray(), chars);
        Assert.Equal("11xกั", text);
        Assert.InRange(confidence, 0.949f, 0.951f);
        Assert.Equal(("", 0f), OpenThaiRecognizer.Decode([1, 0, 0, 0, 0], chars));
    }

    [Fact]
    public void BrokenDictionaryIsRejected()
    {
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, "openthai-rec_dict.txt"), "corrupt");
        Assert.Throws<InvalidDataException>(() => new ThaiPricePanelScanner(dir.Path));
    }

    [Fact]
    public void PaperAlloysUseOpenThaiWithCountAndPosition()
    {
        using var panel = Paper("1x โลหะปรับตัว", "2x โลหะเจืออักขระ");
        var log = new List<string>();
        using var scanner = new ThaiPricePanelScanner(ThaiPricePanelScanner.Models, log.Add);
        var rows = scanner.Scan(panel);
        Assert.True(log.Count(l => l.StartsWith("OpenThai y=")) == 2 && !log.Any(l => l.Contains("retry")),
            string.Join(Environment.NewLine, log));
        var names = NameTranslator.ForLanguage("th");
        Assert.Equal(2, rows.Count);
        Assert.Equal("adaptive alloy", ThaiPanel.Key(rows[0], names));
        Assert.Equal(1, rows[0].Multiplier);
        Assert.InRange(rows[0].CenterY, 25, 35);
        Assert.Equal("runic alloy", ThaiPanel.Key(rows[1], names));
        Assert.Equal(2, rows[1].Multiplier);
        Assert.InRange(rows[1].CenterY, 85, 95);
    }

    [Theory]
    [InlineData("2x Unknown Reward")]
    [InlineData("โลหะเจืออักขระ")]
    public void OnlyAmbiguousRowIsRetriedAndShownAsUnknown(string label)
    {
        using var panel = Paper("1x โลหะปรับตัว", label, "2x โลหะเจืออักขระ");
        var log = new List<string>();
        using var scanner = PricePanelScanner.Create("th", log.Add, debug: true);
        var rows = scanner.Scan(panel);
        var names = NameTranslator.ForLanguage("th");
        Assert.Equal(3, rows.Count);
        Assert.Equal("adaptive alloy", ThaiPanel.Key(rows[0], names));
        Assert.True(ThaiPanel.Price(rows[1], names, new Dictionary<string, PriceEntry>()).ShowUnknown);
        Assert.InRange(rows[1].CenterY, 85, 95);
        Assert.Equal("runic alloy", ThaiPanel.Key(rows[2], names));
        Assert.Equal(2, rows[2].Multiplier);
        Assert.Single(log, line => line.StartsWith("OpenThai retry"));
    }

    private static Bitmap Paper(params string[] labels)
    {
        var panel = new Bitmap(420, 60 * labels.Length);
        using (var g = Graphics.FromImage(panel))
        using (var font = new Font("Tahoma", 24, GraphicsUnit.Pixel))
        using (var fmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
        {
            g.Clear(Color.Black);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            for (int i = 0; i < labels.Length; i++)
            {
                var rect = new Rectangle(0, 4 + 60 * i, 410, 52);
                g.FillRectangle(Brushes.Wheat, rect);
                rect.Width -= 8;
                g.DrawString(labels[i], font, Brushes.Black, rect, fmt);
            }
        }
        return panel;
    }
}
