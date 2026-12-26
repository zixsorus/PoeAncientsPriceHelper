using System.Drawing;
using PoeAncientsPriceHelper;

namespace PoeAncientsPriceHelper.Tests;

public class ThaiPriceTests
{
    private readonly NameTranslator _names = NameTranslator.ForLanguage("th");
    private readonly Dictionary<string, PriceEntry> _prices = new()
    {
        ["chaos orb"] = new(1, 10),
        ["greater chaos orb"] = new(2, 20),
        ["perfect chaos orb"] = new(3, 30),
        ["iron rune"] = new(4, 40),
        ["runic alloy"] = new(7, 70),
        ["uncut skill gem level 19"] = new(5, 50),
        ["thaumaturgic flux level 11"] = new(6, 60)
    };

    [Theory]
    [InlineData("3× Chaos Orb ชั้น สูง", 6)]
    [InlineData("Chaos Orb ไร้ที่ติ x14", 42)]
    [InlineData("1xChaos Orb", 1)]
    [InlineData("3% Chaos Orb ชั้นสูง", 6)]
    [InlineData("4% อักขระเหล็ก", 16)]
    [InlineData("2%โลหะเจืออักขระ", 14)]
    [InlineData("4%อักขระเหล็ก", 16)]
    [InlineData("อัก ขระ เหล็ก", 4)]
    [InlineData("หินสกิลหยาบ (เลเวล 19)", 5)]
    [InlineData("มนต์มณีไหลเวียน (เลเวล 11)", 6)]
    [InlineData("หินสกิลหยาบ ระดับ 19", 5)]
    public void PricesExactRows(string input, int total)
    {
        var row = ThaiPanel.Parse(input, 44);
        var price = ThaiPanel.Price(row, _names, _prices);
        Assert.True(price.HasPrice);
        Assert.Equal(44, price.CenterY);
        Assert.Equal(total, price.DivineValue * price.Multiplier);
    }

    [Theory]
    [InlineData("Chaos Orb ไร้ที่")]
    [InlineData("Chaos Or")]
    [InlineData("Chaos Orb ชั้นสู")]
    [InlineData("3x Chaos Orb x4")]
    [InlineData("0x Chaos Orb")]
    [InlineData("2%Chaos Orb")]
    [InlineData("2%โลหะเจืออักขร")]
    [InlineData("0%โลหะเจืออักขระ")]
    [InlineData("2%โลหะเจืออักขระ x3")]
    [InlineData("Chaos Orb 2%")]
    [InlineData("อักขระเหลก")]
    [InlineData("มนต์มณีไหลเวียน")]
    [InlineData("มนต์มณีไหลเวียน (เลเวล 1)")]
    [InlineData("มนต์มณีไหลเวียน (เลเวล 18)")]
    [InlineData("มนต์มณีไหลเวียน (เลเวล 1b)")]
    [InlineData("หินสกิลหยาบ")]
    [InlineData("หินสกิลหยาบ (เลเวล 18)")]
    [InlineData("หินสกิลหยาบ เลเวล 1 9")]
    [InlineData("หินสกิลหยาบ ระดับ l9")]
    [InlineData("หินสกิลหยาบ เลเวล 19.5")]
    [InlineData("หินสกิลหยาบ (19)")]
    [InlineData("หินสกิลหยาบ เลเวล 19?")]
    public void NeverGuess(string input)
    {
        Assert.False(ThaiPanel.Price(ThaiPanel.Parse(input, 12), _names, _prices).HasPrice);
    }

    [Theory]
    [InlineData("Ix อักขระบุ่งมั่นชั้นสูง", "greater resolve rune")]
    [InlineData("Ix อักขระมุ่งมั่นชั้นสูง", "greater resolve rune")]
    [InlineData("Ix อักขระมุ่งมั่น", "resolve rune")]
    [InlineData("Ix อักขระมุ่งมั่นชั้นต่ำ", "lesser resolve rune")]
    [InlineData("Ix อักขระมุ่งมั่นไร้ที่ติ", "perfect resolve rune")]
    [InlineData("Ix อักขระบุ่งมั่นชั้นสู", null)]
    [InlineData("Ix อักขระบุ่งมั่น", null)]
    [InlineData("Ix อักขระบุ่งมั่นชั้นต่ำ", null)]
    [InlineData("Ix อักขระบุ่งมั่นไร้ที่ติ", null)]
    public void ResolveRuneCorrectionRequiresTheFullObservedLabel(string input, string? expected)
    {
        Assert.Equal(expected, ThaiPanel.Key(ThaiPanel.Parse(input, 171), _names));
    }

    [Theory]
    [InlineData("Ix อักขระวิสัยทัศน์", "vision rune")]
    [InlineData("Ix อักขระวิสัยทัศน์ชั้นสูง", "greater vision rune")]
    public void DistinguishesMissingMarketFromUnreadableText(string label, string key)
    {
        var row = ThaiPanel.Parse(label, 44);
        var missing = ThaiPanel.Price(row, _names, _prices);
        Assert.Equal(key, missing.Name);
        Assert.Equal(MemeKind.NoInfo, missing.Meme);
        Assert.False(missing.HasPrice);
        Assert.False(missing.ShowUnknown);
        Assert.True(missing.MultiplierExplicit);
        Assert.Equal(1, missing.Multiplier);
        var invalid = ThaiPanel.Price(ThaiPanel.Parse(label + "?", 44), _names, _prices);
        Assert.True(invalid.ShowUnknown);
        Assert.NotEqual(MemeKind.NoInfo, invalid.Meme);
        _prices[key] = new(12, 40);
        Assert.Equal(12, ThaiPanel.Price(row, _names, _prices).DivineValue);
    }

    [Fact]
    public void DetectsDroppedSuffixAndClippedEdge()
    {
        using var image = new Bitmap(180, 40);
        using var g = Graphics.FromImage(image);
        g.Clear(Color.White);
        var text = new Rectangle(5, 5, 80, 24);
        Assert.False(ThaiPanel.TailUncertain(image, text));
        g.FillRectangle(Brushes.Black, 106, 10, 7, 14);
        Assert.True(ThaiPanel.TailUncertain(image, text));
        Assert.True(ThaiPanel.TailUncertain(image, new Rectangle(5, 5, 174, 24)));
    }

    [Theory]
    [InlineData("1x อักขระบ้้าค้างแข็ง", "glacial rune")]
    [InlineData("1x อักขระกําเน็ดใหม่ชั้นสูง", "greater rebirth rune")]
    [InlineData("Ix อักขระปิดเป้าแห่งการคุ้มครอง", "warding rune of protection")]
    [InlineData("Ix อักขระแรงบันดาสใจ", "inspiration rune")]
    [InlineData("อักขระช่าชองชั้นต่า", "lesser adept rune")]
    [InlineData("อักขระน้ําค้างแข็ง", "glacial rune")]
    [InlineData("อักขระน้าค้างแข็ง", "glacial rune")]
    [InlineData("อักขระน้้าค้างแข็ง", "glacial rune")]
    [InlineData("อักขระน้้าค้างแข็งชั้นสูง", "greater glacial rune")]
    [InlineData("อักขระเหล็กชั้นตํา", "lesser iron rune")]
    [InlineData("ลักขระเหล็ก", "iron rune")]
    [InlineData("ลอักขระเหล็ก", "iron rune")]
    [InlineData("Ix ไสพะปรับตัว", "adaptive alloy")]
    [InlineData("Ix ไลหะปรับตัว", "adaptive alloy")]
    [InlineData("Chaos Orb ไร้ที่ดิ", "perfect chaos orb")]
    public void ObservedVariantsAreCollisionChecked(string text, string expected)
    {
        Assert.Equal(expected, _names.StrictPanelKey(ThaiPanel.Parse(text, 1).NormalizedName));
        var conflict = NameTranslator.FromPairs([("A","น้ำ"), ("B","น้า")]);
        Assert.Null(conflict.StrictPanelKey("น้ํา"));
    }

    [Theory]
    [InlineData("3x Chaos Orb", "2x Chaos Orb")]
    [InlineData("1x Chaos Orb", "Chaos Orb")]
    [InlineData("Chaos Orb ชั้นสูง", "Chaos Orb ไร้ที่ติ")]
    [InlineData("หินสกิลหยาบ เลเวล 19", "หินสกิลหยาบ เลเวล 18")]
    [InlineData("Chaos Orb ชั้นสู", "Chaos Orb ชั้นสูง")]
    [InlineData("Chaos Orb ชั้น", "Chaos Orb")]
    public void RetryCannotChangeProperties(string first, string second)
    {
        Assert.False(ThaiPanel.ConsistentRetry(ThaiPanel.Parse(first, 1), ThaiPanel.Parse(second, 1)));
    }

    [Theory]
    [InlineData("6x 3!ล๐รทาาป่า'ร5 Whetstone", "6x Blacksmith's Whetstone", true)]
    [InlineData("1x Jeweller's Orb Such", "1% Jeweller's Orb ชั้นต่า", true)]
    [InlineData("1x Jeweller's Orb ชั้นสู", "1x Jeweller's Orb ชั้นต่ำ", false)]
    [InlineData("1x Jeweller's Orb ชั้นสูง", "1x Jeweller's Orb ชั้นต่ำ", false)]
    [InlineData("1x Jeweller's Orb", "1x Jeweller's Orb ชั้นต่ำ", false)]
    [InlineData("1x Jeweller's Orb Such", "1x Jeweller's Orb", false)]
    [InlineData("6x X Whetstone", "4x Blacksmith's Whetstone", false)]
    [InlineData("6x X Whetstone", "6x Armourer's Scrap", false)]
    [InlineData("6x X Whetstone", "6x Whetstone", false)]
    public void IsolatedCurrencyReadNeedsMatchingStackAndFullName(string first, string second, bool expected)
    {
        Assert.Equal(expected, ThaiPanel.ConfirmCurrency(ThaiPanel.Parse(first, 1),
            ThaiPanel.Parse(second, 1), _names));
    }

    [Theory]
    [InlineData("ไ% อักขระกํายํา", "Ix อักขระกํายํา", true)]
    [InlineData("า% อักขระแห่งการผลิบาน", "1x อักขระแห่งการผลิบาน", true)]
    [InlineData("า% อักขระแรงบันดาลใจชั้นสูง", "1x อักขระแรงบันดาลใจชั้นสูง", true)]
    [InlineData(@"\x ไลหะปรับตัว", "Ix ไลหะปรับตัว", true)]
    [InlineData(@"\x ไลหะปรับตัว", "Ix โลหะคุ้มครอง", false)]
    [InlineData(@"\x ไลหะปรับตัว", "2x โลหะปรับตัว", false)]
    [InlineData("า% โลหะปรับตัว", "1x โลหะปรับตัว", true)]
    [InlineData("า% โลหะปรับตัว", "2x โลหะปรับตัว", false)]
    [InlineData("า% โลหะปรับตัว", "โลหะปรับตัว", false)]
    [InlineData("า% โลหะปรับตัว", "1x โลหะว่องไว", false)]
    [InlineData("ไม Exalted Orb", "1x Exalted Orb", true)]
    [InlineData("ไม Exalted Orb", "2x Exalted Orb", false)]
    [InlineData("ไม Exalted Orb", "Exalted Orb", false)]
    [InlineData("ไม Exalted Orb", "1x Divine Orb", false)]
    [InlineData("ไ% อักขระกํายํา", "1x อักขระกำยำชั้นสูง", false)]
    [InlineData("า% อักขระแรงบันดาลใจชั้นสูง", "1x อักขระแรงบันดาลใจ", false)]
    [InlineData("า% อักขระไม่รู้จัก", "1x อักขระไม่รู้จัก", false)]
    [InlineData("า% อักขระเหล็กชั้นสู", "1x อักขระเหล็กชั้นสูง", false)]
    [InlineData("ไ% Chaos Orb", "1x Chaos Orb", false)]
    [InlineData("4% อักขระเหล็ก", "1x อักขระเหล็ก", false)]
    public void DamagedStackNeedsIndependentConfirmation(string first, string retry, bool expected)
    {
        var original = ThaiPanel.Parse(first, 100);
        Assert.Equal(expected, ThaiPanel.ConfirmSingleStack(original, ThaiPanel.Parse(retry, 100), _names));
    }

    [Fact]
    public void ExactDuplicatesBlockTheWholeThaiAlias()
    {
        var names = NameTranslator.FromPairs([("Iron Rune", "อักขระ"), ("Chaos Orb", "อักขระ")]);
        Assert.Null(names.StrictPanelKey("อักขระ"));
        Assert.Equal("chaos orb", names.Translate("อักขระ")); // legacy lookup keeps override order
    }

    [Fact]
    public void AmbiguousSpacesDoNotSelectAnItem()
    {
        var names = NameTranslator.FromPairs([("Iron Rune", "อัก ขระ"), ("Chaos Orb", "อักขระ")]);
        Assert.False(ThaiPanel.Price(ThaiPanel.Parse("อักขระ", 12), names, _prices).HasPrice);
    }
}
