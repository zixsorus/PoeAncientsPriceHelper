using PoeAncientsPriceHelper;

namespace PoeAncientsPriceHelper.Tests;

public class PriceHighlightTests
{
    private static PriceRow Row(string name, decimal divine, int multiplier = 1, MemeKind meme = MemeKind.None, bool hasPrice = true) =>
        new(100, name, divine, divine * 100, hasPrice, multiplier, name, true, meme, ChaosValue: divine * 10);

    private static void AssertTop(string? expected, params PriceRow[] rows)
    {
        foreach (var currency in Enum.GetValues<PriceCurrency>())
            Assert.Equal(expected, PriceDisplay.TopRow(rows, currency)?.Name);
    }

    private static readonly PriceRow Mirrors = Row("random currency", 0m, 5, MemeKind.Mirror);
    private static readonly PriceRow Headhunter = Row("unique belt", 0m, 1, MemeKind.Headhunter);

    [Fact]
    public void MemeRowsAreSkipped() =>
        AssertTop("best", Mirrors, Row("cheap", 0.1m), Row("best", 0.5m), Headhunter);

    [Fact]
    public void StackTotalDecides() =>
        AssertTop("stack", Row("single", 0.5m), Row("stack", 0.2m, 3));

    [Fact]
    public void ASingleRealPriceIsNotHighlighted() =>
        AssertTop(null, Mirrors, Row("only", 0.5m), Row("no data", 0m, meme: MemeKind.NoInfo), Row("unread", 0m, hasPrice: false));
}
