using System.Text.Json;
using PoeAncientsPriceHelper;

namespace PoeAncientsPriceHelper.Tests;

public class ThaiOcrRegressionTests
{
    private static readonly string Dir = Path.Combine(AppContext.BaseDirectory, "locales");
    private static readonly NameTranslator Thai = NameTranslator.ForLanguage("th");

    [Theory]
    [InlineData("3× Chaos Orb ไร้ที่ติ", "perfect chaos orb", 3)]
    [InlineData("2x อักขระเหล็ก", "iron rune", 2)]
    [InlineData("โลหะปรับตัว x14", "adaptive alloy", 14)]
    [InlineData("1x Chaos Orb ชั้นสูง (3)", "greater chaos orb", 1)]
    [InlineData("2x หินสกิลหยาบ (ระดับ 19)", "uncut skill gem level 19", 2)]
    [InlineData("1x หินพลังวิญญาณหยาบ ระดับ 18", "uncut spirit gem level 18", 1)]
    [InlineData("2x อักขระโบราณแห่งคมดาบ", "ancient rune of blades", 2)]
    [InlineData("2x อักขระโบราณแห่งการสกัด", "ancient rune of extraction", 2)]
    [InlineData("2x อักขระโบราณแห่งกลไก", "ancient rune of mechanism", 2)]
    [InlineData("2x อักขระแห่งการปลดแอก", "rune of liberation", 2)]
    public void ThaiRows(string raw, string expected, int count)
    {
        var name = OcrScanner.StripLeadingNoise(
            NameNormalizer.Normalize(OcrScanner.StripTrailingStackCount(raw)));
        Assert.Null(OcrScanner.NameGateRejectReason(name));
        Assert.Equal(expected, Thai.Translate(name));
        Assert.Equal((count, true), OcrScanner.ExtractMultiplierWithConfidence(NameNormalizer.Normalize(raw)));
    }

    [Fact]
    public void ThaiLocaleIsDiscoverableAndRoundTrips()
    {
        Assert.Contains(NameTranslator.AvailableLocales([Dir]), l => l.Code == "th");
        using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(Dir, "th.json")));
        var values = json.RootElement.GetProperty("entries").EnumerateObject().ToArray();
        Assert.True(values.Length > 200);
        var unique = new HashSet<string>();
        foreach (var pair in values)
        {
            var text = NameNormalizer.Normalize(pair.Value.GetString()!);
            Assert.True(unique.Add(text.Replace(" ", "")), text);
            Assert.Equal(NameNormalizer.Normalize(pair.Name), Thai.Translate(text));
            Assert.Equal(NameNormalizer.Normalize(pair.Name), Thai.StrictPanelKey(text));
        }
    }
}
