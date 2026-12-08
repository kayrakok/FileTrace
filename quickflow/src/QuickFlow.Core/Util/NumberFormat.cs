using System.Globalization;
using QuickFlow.Core.Localization;

namespace QuickFlow.Core.Util;

public static class NumberFormat
{
    public static CultureInfo Culture(AppLanguage lang) => lang == AppLanguage.Turkish
        ? CultureInfo.GetCultureInfo("tr-TR")
        : CultureInfo.GetCultureInfo("en-US");

    /// <summary>Rounds away floating point noise (0.1+0.2 → 0.3) keeping 12 significant digits.</summary>
    public static double Clean(double v)
    {
        if (v == 0 || double.IsNaN(v) || double.IsInfinity(v)) return v;
        var mag = Math.Floor(Math.Log10(Math.Abs(v)));
        var decimals = (int)(11 - mag);
        if (decimals is >= 0 and <= 15) return Math.Round(v, decimals, MidpointRounding.AwayFromZero);
        if (decimals > 15) return double.Parse(v.ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return v;
    }

    /// <summary>Formats for display with digit grouping ("1.234.567,89" in Turkish).</summary>
    public static string Display(double v, AppLanguage lang, int maxDecimals = 10)
    {
        var c = Culture(lang);
        v = Clean(v);
        var abs = Math.Abs(v);
        if (abs != 0 && (abs >= 1e15 || abs < 1e-9))
            return v.ToString("0.##########E+0", c);
        return v.ToString("#,0." + new string('#', maxDecimals), c);
    }

    /// <summary>Formats for copying: no grouping, culture decimal separator.</summary>
    public static string Plain(double v, AppLanguage lang, int maxDecimals = 10)
    {
        var c = Culture(lang);
        v = Clean(v);
        var abs = Math.Abs(v);
        if (abs != 0 && (abs >= 1e15 || abs < 1e-9))
            return v.ToString("0.##########E+0", c);
        return v.ToString("0." + new string('#', maxDecimals), c);
    }

    /// <summary>Parses "1.5", "1,5", "1.234,5" and "1,234.5".</summary>
    public static bool TryParseFlexible(string? s, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(s)) return false;
        s = s.Trim().Replace(" ", "").Replace("_", "");
        var lastDot = s.LastIndexOf('.');
        var lastComma = s.LastIndexOf(',');
        string normalized;
        if (lastDot >= 0 && lastComma >= 0)
        {
            // The later one is the decimal separator.
            normalized = lastComma > lastDot ? s.Replace(".", "").Replace(',', '.') : s.Replace(",", "");
        }
        else if (lastComma >= 0)
        {
            // "1,234" with exactly 3 digits after and more groups could be thousands; we treat a single comma as decimal
            // unless there are several commas ("1,234,567").
            normalized = s.Count(ch => ch == ',') > 1 ? s.Replace(",", "") : s.Replace(',', '.');
        }
        else if (s.Count(ch => ch == '.') > 1)
        {
            normalized = s.Replace(".", ""); // "1.234.567"
        }
        else normalized = s;
        return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
               && !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
