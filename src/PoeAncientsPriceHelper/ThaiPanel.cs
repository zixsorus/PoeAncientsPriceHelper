using System.Drawing;

namespace PoeAncientsPriceHelper;

// Thai clients mix untranslated currency names with significant Thai suffixes.
// Never let an unknown or truncated row reach the English prefix/fuzzy matcher.
internal static class ThaiPanel
{
    // Thai OCR can join a misread stack marker to the name ("2%โลหะเจืออักขระ").
    // Keep the space requirement for other scripts. Key still checks the whole item name.
    private static readonly Regex Count = new(@"^(?<n>[1-9][0-9]{0,2})\s*(?:[x×]|%(?=[\sก-ฮเ-ไ]))\s*|\s+[x×]\s*(?<n>[1-9][0-9]{0,2})$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Level = new(@"^(?<item>.+?)\s*(?:ระดับ|เลเวล|level|lvl)\s*(?<n>[1-9][0-9]?)$", RegexOptions.Compiled);

    internal static OcrRow Parse(string raw, int centerY)
    {
        var text = raw.Trim().Replace("\u200b", "").Replace("\u0e4d\u0e32", "\u0e33");
        // On the light game panel OCR may read the single stack
        // marker as "Ix". Only correct an isolated marker at the start of a row.
        text = Regex.Replace(text, @"^[Ii][xX×](?=\s)", "1x");
        var marker = Count.Match(text);
        var quantity = marker.Success ? int.Parse(marker.Groups["n"].Value) : 1;
        if (marker.Success) text = text.Remove(marker.Index, marker.Length).Trim();
        // Only a separate trailing stock indicator is disposable; do not strip a gem's level.
        text = Regex.Replace(text, @"\s+\([0-9]{1,3}\)$", "");
        var name = Regex.IsMatch(text, @"[^\p{L}\p{M}0-9\s'’()]") ? "" : NameNormalizer.Normalize(text);
        return new(name, raw, centerY, quantity, marker.Success);
    }

    internal static string? Key(OcrRow row, NameTranslator names)
    {
        var level = Level.Match(row.NormalizedName);
        string? key = names.StrictPanelKey(level.Success ? level.Groups["item"].Value : row.NormalizedName);
        bool needsLevel = key is "uncut skill gem" or "uncut spirit gem" or "uncut support gem" or "thaumaturgic flux";
        if (needsLevel && level.Success) key += " level " + level.Groups["n"].Value;
        return needsLevel == level.Success ? key : null;
    }

    // A retry can correct the body of a name only. Never promote/demote a tier,
    // add a missing stack count, or complete a partial numeric level.
    internal static bool ConsistentRetry(OcrRow first, OcrRow retry)
    {
        static string Tier(string s) => Regex.Match(s.Replace(" ", ""), "ชั้นสูง|ชั้นต่ำ|ไร้ที่ติ").Value;
        return first.Multiplier == retry.Multiplier && first.MultiplierExplicit == retry.MultiplierExplicit
            && !Regex.IsMatch(first.NormalizedName + retry.NormalizedName, @"[0-9]")
            && Tier(first.NormalizedName) == Tier(retry.NormalizedName)
            && Math.Abs(first.NormalizedName.Length - retry.NormalizedName.Length) <= 2;
    }

    // A damaged 1x may be two Thai glyphs. It is only a cue to read the line
    // again, never evidence of a quantity on its own.
    internal static bool NeedsSingleStackRead(OcrRow row) => !row.MultiplierExplicit &&
        (row.RawText.StartsWith("ไ% อักขระ", StringComparison.Ordinal) ||
         row.RawText.StartsWith("า% อักขระ", StringComparison.Ordinal) ||
         row.RawText.StartsWith("า% โลหะ", StringComparison.Ordinal) ||
         row.RawText.Equals(@"\x ไลหะปรับตัว", StringComparison.Ordinal) ||
         row.RawText.Equals("ไม Exalted Orb", StringComparison.OrdinalIgnoreCase));

    internal static bool ConfirmSingleStack(OcrRow first, OcrRow retry, NameTranslator names)
    {
        if (!NeedsSingleStackRead(first) || !retry.MultiplierExplicit || retry.Multiplier != 1) return false;
        var original = Parse(first.RawText[3..], first.CenterY);
        return !original.MultiplierExplicit && Key(original, names) is { } key && key == Key(retry, names);
    }

    // In a bilingual block the engine can switch languages midway through an
    // English currency name. Re-read just that line, never translate noise into a tier.
    internal static bool NeedsCurrencyRead(OcrRow first) => first.MultiplierExplicit &&
        (first.RawText.EndsWith(" Whetstone", StringComparison.OrdinalIgnoreCase) ||
         Regex.IsMatch(first.NormalizedName, @"^jeweller s orb [a-z]{3,}$"));

    internal static bool ConfirmCurrency(OcrRow first, OcrRow retry, NameTranslator names)
    {
        if (!NeedsCurrencyRead(first) || !retry.MultiplierExplicit || first.Multiplier != retry.Multiplier)
            return false;
        var key = Key(retry, names);
        return first.RawText.EndsWith(" Whetstone", StringComparison.OrdinalIgnoreCase)
            ? key == "blacksmith s whetstone"
            : key is "lesser jeweller s orb" or "greater jeweller s orb" or "perfect jeweller s orb";
    }

    internal static PriceRow Price(OcrRow row, NameTranslator names, IReadOnlyDictionary<string, PriceEntry> prices)
    {
        var key = Key(row, names);
        if (key is null || !prices.TryGetValue(key, out var price))
        {
            // An unlisted numeric level could be an OCR error. Never infer a price for it.
            bool known = key != null && !Level.IsMatch(row.NormalizedName);
            return new(row.CenterY, row.RawText, 0, 0, false, row.Multiplier, key ?? row.NormalizedName,
                ExactMatch: known, Meme: known ? MemeKind.NoInfo : MemeKind.None,
                MultiplierExplicit: row.MultiplierExplicit, ShowUnknown: !known);
        }
        return new(row.CenterY, row.RawText, price.DivineValue, price.ExaltedValue, true, row.Multiplier,
            key, true, price.HasMarketData ? MemeKind.None : MemeKind.NoInfo, row.MultiplierExplicit,
            DisplayName: price.DisplayName, ChaosValue: price.ChaosValue);
    }

    // Input has dark glyphs on a light background. Check beyond the OCR box for a dropped suffix.
    internal static bool TailUncertain(Bitmap image, Rectangle box)
    {
        if (box.Right >= image.Width - 3 || box.Height < 1) return true;
        int hits = 0;
        int limit = Math.Min(image.Width, box.Right + box.Height * 4);
        for (int x = box.Right + 3; x < limit; x += 2)
        for (int y = Math.Max(0, box.Top); y < Math.Min(box.Bottom, image.Height); y += 2)
        {
            var color = image.GetPixel(x, y);
            if (color.R + color.G + color.B < 330 && ++hits >= Math.Max(4, box.Height / 4)) return true;
        }
        return false;
    }
}
