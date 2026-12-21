using System.Globalization;

namespace PoeAncientsPriceHelper;

internal enum PriceCurrency { Auto, Exalted, Chaos, Divine }

internal readonly record struct PriceDisplay(PriceCurrency Currency, decimal Unit, int Quantity)
{
    public decimal Total => Unit * Quantity;

    public static PriceDisplay For(PriceRow row, PriceCurrency currency)
    {
        if (currency == PriceCurrency.Auto)
        {
            // Choose by unit price, even when the entire stack exceeds one Divine.
            currency = row.DivineValue >= 1m ? PriceCurrency.Divine
                : row.ExaltedValue > 0 ? PriceCurrency.Exalted
                : row.DivineValue > 0 ? PriceCurrency.Divine : PriceCurrency.Chaos;
        }

        var unit = currency switch
        {
            PriceCurrency.Divine => row.DivineValue,
            PriceCurrency.Exalted => row.ExaltedValue,
            PriceCurrency.Chaos => row.ChaosValue,
            _ => 0m
        };
        return new(currency, unit, Math.Max(1, row.Multiplier));
    }

    public static PriceRow? TopRow(IReadOnlyList<PriceRow> rows, PriceCurrency currency)
    {
        // Compare unrounded totals in one currency. Auto can show a mix of icons.
        var basis = currency;
        if (basis == PriceCurrency.Auto)
        {
            basis = PriceCurrency.Divine;
            foreach (var row in rows)
            {
                if (!row.HasPrice || row.Meme != MemeKind.None || row.DivineValue > 0) continue;
                basis = row.ExaltedValue > 0 ? PriceCurrency.Exalted : PriceCurrency.Chaos;
                break;
            }
        }

        PriceRow? best = null;
        decimal maximum = 0;
        int count = 0;
        foreach (var row in rows)
        {
            if (!row.HasPrice || row.Meme == MemeKind.NoInfo) continue;
            decimal value = row.Meme switch
            {
                MemeKind.Mirror => decimal.MaxValue,
                MemeKind.Headhunter => decimal.MaxValue - 1m,
                _ => For(row, basis).Total
            };
            if (value <= 0) continue;
            count++;
            if (value > maximum) { maximum = value; best = row; }
        }
        return count > 1 ? best : null;
    }

    public string Label(bool thai) => Quantity == 1 ? Format(Unit)
        : $"{Format(Total)} ({Format(Unit)} {(thai ? "ต่อชิ้น" : "each")})";

    private string Format(decimal value)
    {
        if (value is > 0m and < 0.0001m) return "<0.0001";
        string format = Currency switch
        {
            PriceCurrency.Divine => value < 1m ? "0.00##" : "0.00",
            PriceCurrency.Chaos => value < 1m ? "0.####" : "0.##",
            _ => value < 0.1m ? "0.####" : "0.#"
        };
        return value.ToString(format, CultureInfo.InvariantCulture);
    }
}
