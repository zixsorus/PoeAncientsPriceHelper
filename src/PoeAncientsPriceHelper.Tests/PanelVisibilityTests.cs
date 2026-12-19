namespace PoeAncientsPriceHelper.Tests;

public class PanelVisibilityTests
{
    private static readonly PriceRow Unreadable = new(100, "quest", 0, 0, false, ShowUnknown: true);
    private static readonly PriceRow Known = new(150, "Exalted Orb", 0, 1, true);

    [Fact]
    public void ThaiPanelHidesOnFirstUnrecognizedPassAndReopens()
    {
        // The old confirmation stays latched for three OCR passes in a bright scene.
        Assert.True(ScanEngine.ShouldShowPanel(true, true, false, [Known, Unreadable]));
        Assert.False(ScanEngine.ShouldShowPanel(true, true, false, [Unreadable]));
        Assert.False(ScanEngine.ShouldShowPanel(true, true, false, []));
        Assert.True(ScanEngine.ShouldShowPanel(true, true, false, [Known]));
    }

    [Fact]
    public void KnownThaiItemWithoutMarketStillConfirmsPanel()
    {
        var noMarket = Known with { HasPrice = false, Meme = MemeKind.NoInfo };
        Assert.True(ScanEngine.ShouldShowPanel(true, true, false, [Unreadable, noMarket]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LateReadCannotReshowDismissedOrUnconfirmedPanel(bool thai)
    {
        Assert.False(ScanEngine.ShouldShowPanel(thai, true, true, [Known]));
        Assert.False(ScanEngine.ShouldShowPanel(thai, false, false, [Known]));
    }

    [Fact]
    public void OtherLanguagesKeepExistingConfirmation()
    {
        Assert.True(ScanEngine.ShouldShowPanel(false, true, false, [Unreadable]));
    }
}
