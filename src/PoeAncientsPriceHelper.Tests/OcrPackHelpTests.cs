using PoeAncientsPriceHelper;

namespace PoeAncientsPriceHelper.Tests;

public class OcrPackHelpTests
{
    [Theory]
    [InlineData(null, "en-US")]
    [InlineData("en", "en-US")]
    [InlineData("de", "de-DE")]
    [InlineData("fr", "fr-FR")]
    [InlineData("pt", "pt-BR")]
    [InlineData("ru", "ru-RU")]
    [InlineData("sp", "es-ES")]      // the app's own code for Spanish
    [InlineData("zh-TW", "zh-TW")]
    [InlineData("nonsense", "en-US")]
    public void InstallCommand_NamesTheRegionalPack(string? gameLanguage, string pack) =>
        Assert.Equal($"Add-WindowsCapability -Online -Name \"Language.OCR~~~{pack}~0.0.1.0\"",
            OcrPackHelp.InstallCommand(gameLanguage));

    [Fact]
    public void EveryShippedLocale_HasItsOwnPackOrBundledOcr()
    {
        foreach (var locale in NameTranslator.AvailableLocales())
        {
            var pack = OcrPackHelp.PackTag(locale.Code);
            if (PricePanelScanner.IsThai(locale.Code))
                Assert.Null(pack);
            else
            {
                Assert.NotNull(pack);
                Assert.NotEqual("en-US", pack);
            }
        }
    }

    [Theory]
    [InlineData("th")]
    [InlineData("TH")]
    public void ThaiOcr_NeverSuggestsAWindowsPack(string language)
    {
        Assert.True(PricePanelScanner.IsThai(language));
        Assert.Null(OcrPackHelp.InstallCommand(language));
        Assert.False(OcrScanner.ReadsWrongAlphabet(language));
        Assert.False(OcrScanner.IsAlphabetMismatch(language, "ru-RU"));
    }

    [Fact]
    public void Message_IncludesTheCommand()
    {
        Assert.Contains("THE COMMAND", OcrPackHelp.Message("THE COMMAND"));
        Assert.Contains("THE COMMAND", OcrPackHelp.WrongAlphabetMessage("THE COMMAND"));
    }

    [Theory]
    [InlineData("en", "ru-RU", true)]        // #84
    [InlineData(null, "ru-RU", true)]
    [InlineData("de", "zh-TW", true)]
    [InlineData("en", "en-GB", false)]
    [InlineData("en", "pt-PT", false)]       // another Latin pack reads English names fine
    [InlineData("ru", "ru-RU", false)]
    [InlineData("zh-TW", "en-US", false)]    // not about the Latin alphabet
    public void AlphabetMismatch_IsOnlyALatinGameReadWithAnotherAlphabet(string? gameLanguage, string recognizer, bool expected) =>
        Assert.Equal(expected, OcrScanner.IsAlphabetMismatch(gameLanguage, recognizer));
}
