using System.IO;
using System.Net.Http;

namespace PoeAncientsPriceHelper.Tests;

public class PriceDisplayTests
{
    private static readonly PriceRow Stack = new(10, "3x Foo", 0.4m, 32m, true, 3, ChaosValue: 4.25m);

    [Fact]
    public void AllChoicesUseOneSnapshotAndKeepUnitAndTotalLabels()
    {
        Assert.Equal("96 (32 each)", PriceDisplay.For(Stack, PriceCurrency.Auto).Label(false));
        Assert.Equal("96 (32 ต่อชิ้น)", PriceDisplay.For(Stack, PriceCurrency.Exalted).Label(true));
        Assert.Equal("12.75 (4.25 ต่อชิ้น)", PriceDisplay.For(Stack, PriceCurrency.Chaos).Label(true));
        Assert.Equal("1.20 (0.40 each)", PriceDisplay.For(Stack, PriceCurrency.Divine).Label(false));
    }

    [Fact]
    public void AutoThresholdUsesUnitButHighlightUsesStack()
    {
        var other = new PriceRow(50, "Bar", 1m, 80m, true, ChaosValue: 10.625m);
        Assert.Equal(PriceCurrency.Exalted, PriceDisplay.For(Stack, PriceCurrency.Auto).Currency);
        Assert.Equal(PriceCurrency.Divine, PriceDisplay.For(other, PriceCurrency.Auto).Currency);
        Assert.Equal("80", PriceDisplay.For(other, PriceCurrency.Exalted).Label(false));
        foreach (var currency in Enum.GetValues<PriceCurrency>())
            Assert.Same(Stack, PriceDisplay.TopRow([other, Stack], currency));
    }

    [Fact]
    public void PrecisionIsAppliedAfterMultiplying()
    {
        Assert.Equal("3.4 (1.1 each)", new PriceDisplay(PriceCurrency.Exalted, 1.13m, 3).Label(false));
        Assert.Equal("0.0012", new PriceDisplay(PriceCurrency.Divine, 0.0012m, 1).Label(false));
        foreach (var currency in new[] { PriceCurrency.Divine, PriceCurrency.Chaos, PriceCurrency.Exalted })
            Assert.Equal("<0.0001", new PriceDisplay(currency, 0.000001m, 1).Label(false));
    }

    [Theory]
    [InlineData("""{"primary":"divine","rates":{"exalted":80,"chaos":25}}""", "50")]
    [InlineData("""{"primary":"exalted","rates":{"divine":0.02,"chaos":0.5}}""", "1")]
    [InlineData("""{"primary":"chaos","rates":{"divine":0.04,"exalted":3}}""", "2")]
    [InlineData("""{"primary":"divine","rates":{"exalted":80}}""", "0")]
    [InlineData("""{"primary":"divine","rates":{"exalted":80,"chaos":null}}""", "0")]
    [InlineData("""{"primary":"divine","rates":{"exalted":80,"chaos":-1}}""", "0")]
    public async Task ThaiRowUsesLeagueRatesAndNeverInventsMissingChaos(string core, string expected)
    {
        using var dir = new TempDir();
        string json = $$"""
            {"core":{{core}},"items":[{"id":"iron","name":"Iron Rune"}],"lines":[{"id":"iron","primaryValue":2}]}
            """;
        using var http = new HttpClient(new FakeHttpMessageHandler(json));
        using var repo = new PriceRepository(http);
        await repo.InitialFetchAsync(new AppConfig { CustomPricesPath = Path.Combine(dir.Path, "prices.json") });
        var row = ThaiPanel.Price(ThaiPanel.Parse("2x อักขระเหล็ก", 12), NameTranslator.ForLanguage("th"), repo.Prices);
        Assert.True(row.HasPrice);
        Assert.Equal(2, row.Multiplier);
        Assert.Equal(decimal.Parse(expected), PriceDisplay.For(row, PriceCurrency.Chaos).Unit);
        Assert.True(PriceDisplay.For(row, PriceCurrency.Divine).Unit > 0);
        if (expected == "0")
            Assert.Null(PriceDisplay.TopRow([Stack, row], PriceCurrency.Chaos));
    }

    [Fact]
    public async Task CustomPricesUseTheLeagueRateUnlessChaosIsExplicit()
    {
        using var dir = new TempDir();
        var config = new AppConfig { CustomPricesPath = Path.Combine(dir.Path, "prices.json") };
        File.WriteAllText(config.CustomPricesPath, """
            {"Example":{"divineValue":2,"exaltedValue":160},"Override":{"divineValue":1,"chaosValue":7}}
            """);
        using var http = new HttpClient(new FakeHttpMessageHandler("""
            {"core":{"primary":"divine","rates":{"exalted":80,"chaos":25}},
             "items":[{"id":"a","name":"Reference"}],"lines":[{"id":"a","primaryValue":0.6}]}
            """));
        using var repo = new PriceRepository(http);
        await repo.InitialFetchAsync(config);
        Assert.Equal(50m, repo.Prices["example"].ChaosValue);
        Assert.Equal(7m, repo.Prices["override"].ChaosValue);
    }

    [Fact]
    public void CurrencyPersistsAndOldOrUnknownSettingsKeepCalibration()
    {
        using var dir = new TempDir();
        foreach (var json in new[] { """{"RegionWidth":400}""", """{"RegionWidth":400,"DisplayCurrency":"unknown"}""" })
        {
            File.WriteAllText(Path.Combine(dir.Path, "config.json"), json);
            var cfg = ConfigStore.Load(dir.Path);
            Assert.Equal(PriceCurrency.Auto, cfg.DisplayCurrency);
            Assert.Equal(400, cfg.RegionWidth);
        }
        foreach (var currency in Enum.GetValues<PriceCurrency>())
        {
            ConfigStore.Save(new AppConfig { DisplayCurrency = currency }, dir.Path);
            Assert.Equal(currency, ConfigStore.Load(dir.Path).DisplayCurrency);
        }
    }
}
