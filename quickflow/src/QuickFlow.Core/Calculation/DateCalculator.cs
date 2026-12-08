using System.Globalization;
using System.Text.RegularExpressions;

namespace QuickFlow.Core.Calculation;

public enum DateQueryKind
{
    /// <summary>Days between two dates.</summary>
    Difference,
    /// <summary>A date plus or minus an amount of time.</summary>
    Offset,
    /// <summary>Days from today until a date.</summary>
    Until,
    /// <summary>Age / time since a date.</summary>
    Since,
}

public sealed record DateQueryResult(DateQueryKind Kind, DateOnly From, DateOnly To, int Days)
{
    public int Weeks => Math.Abs(Days) / 7;
    public int RemainderDays => Math.Abs(Days) % 7;

    /// <summary>Full years, months and days between From and To (absolute).</summary>
    public (int Years, int Months, int Days) Ymd()
    {
        var a = From <= To ? From : To;
        var b = From <= To ? To : From;
        var years = b.Year - a.Year;
        if (a.AddYears(years) > b) years--;
        var t = a.AddYears(years);
        var months = 0;
        while (t.AddMonths(months + 1) <= b) months++;
        t = t.AddMonths(months);
        return (years, months, b.DayNumber - t.DayNumber);
    }
}

/// <summary>
/// Date arithmetic: "2026-12-31 - 2026-01-01", "today + 30 days", "bugün + 2 hafta", "days until 2027-01-01",
/// "2027-01-01'e kaç gün", "age 1990-05-17", "15.03.2027 - bugün".
/// </summary>
public static partial class DateCalculator
{
    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd", "yyyy-M-d", "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy", "yyyy/MM/dd", "dd-MM-yyyy", "d-M-yyyy",
    ];

    private static readonly string[] TodayWords = ["today", "bugün", "bugun", "now", "şimdi", "simdi"];
    private static readonly string[] TomorrowWords = ["tomorrow", "yarın", "yarin"];
    private static readonly string[] YesterdayWords = ["yesterday", "dün", "dun"];

    [GeneratedRegex(@"^(?<a>.+?)\s*(?<op>[+-])\s*(?<n>\d+)\s*(?<unit>[\p{L}]+)$", RegexOptions.IgnoreCase)]
    private static partial Regex OffsetRx();

    [GeneratedRegex(@"^(?<a>\S+)\s+(?<op>-|–|to|until|→|ile)\s+(?<b>\S+?)(\s+aras[ıi](\s+kaç\s+gün)?)?$", RegexOptions.IgnoreCase)]
    private static partial Regex DiffRx();

    [GeneratedRegex(@"^(days?\s+(until|till|to)|until|gün\s+kaldı|kaç\s+gün\s+kaldı)\s+(?<d>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex UntilRx();

    [GeneratedRegex(@"^(?<d>\S+?)('?[yn]?[ea])?\s+(kaç\s+gün(\s+kaldı|\s+var)?|ne\s+kadar\s+kaldı)$", RegexOptions.IgnoreCase)]
    private static partial Regex UntilTrRx();

    [GeneratedRegex(@"^(age|yaş|yas|since|days\s+since)\s+(?<d>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex SinceRx();

    public static bool TryParseDate(string text, DateOnly today, out DateOnly date)
    {
        var t = text.Trim().TrimEnd('\'').ToLowerInvariant();
        if (TodayWords.Contains(t)) { date = today; return true; }
        if (TomorrowWords.Contains(t)) { date = today.AddDays(1); return true; }
        if (YesterdayWords.Contains(t)) { date = today.AddDays(-1); return true; }
        // Named days: the next occurrence (today counts).
        (int Month, int Day)? named = t switch
        {
            "yılbaşı" or "yilbasi" or "yeniyıl" or "new year" or "newyear" or "new year's day" => (1, 1),
            "noel" or "christmas" or "xmas" => (12, 25),
            "sevgililer günü" or "valentine" or "valentines" or "valentine's day" => (2, 14),
            _ => null,
        };
        if (named is { } nd)
        {
            var candidate = new DateOnly(today.Year, nd.Month, nd.Day);
            date = candidate < today ? candidate.AddYears(1) : candidate;
            return true;
        }
        return DateOnly.TryParseExact(text.Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    private static bool IsDateToken(string s) => s.Any(char.IsDigit) && (s.Contains('-') || s.Contains('.') || s.Contains('/'));

    public static DateQueryResult? TryEvaluate(string query, DateOnly today)
    {
        var q = query.Trim();
        if (q.Length < 5 || q.Length > 80) return null;

        var m = UntilRx().Match(q);
        if (m.Success && TryParseDate(m.Groups["d"].Value, today, out var u))
            return new DateQueryResult(DateQueryKind.Until, today, u, u.DayNumber - today.DayNumber);

        m = UntilTrRx().Match(q);
        if (m.Success && TryParseDate(m.Groups["d"].Value, today, out u))
            return new DateQueryResult(DateQueryKind.Until, today, u, u.DayNumber - today.DayNumber);

        m = SinceRx().Match(q);
        if (m.Success && TryParseDate(m.Groups["d"].Value, today, out var s))
            return new DateQueryResult(DateQueryKind.Since, s, today, today.DayNumber - s.DayNumber);

        m = OffsetRx().Match(q);
        if (m.Success && TryParseDate(m.Groups["a"].Value, today, out var a))
        {
            var n = int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture);
            if (n > 100000) return null;
            if (m.Groups["op"].Value == "-") n = -n;
            var unit = m.Groups["unit"].Value.ToLowerInvariant();
            DateOnly? r = unit switch
            {
                "d" or "day" or "days" or "gün" or "gun" => a.AddDays(n),
                "w" or "week" or "weeks" or "hafta" => a.AddDays(7 * n),
                "month" or "months" or "ay" => a.AddMonths(n),
                "y" or "year" or "years" or "yıl" or "yil" or "sene" => a.AddYears(n),
                "is" or "iş" or "işgünü" or "isgunu" or "workday" or "workdays" or "businessday" or "businessdays" => AddBusinessDays(a, n),
                _ => null,
            };
            if (r is { } res) return new DateQueryResult(DateQueryKind.Offset, a, res, res.DayNumber - a.DayNumber);
            return null;
        }

        m = DiffRx().Match(q);
        if (m.Success && (IsDateToken(m.Groups["a"].Value) || IsDateToken(m.Groups["b"].Value))
            && TryParseDate(m.Groups["a"].Value, today, out var d1) && TryParseDate(m.Groups["b"].Value, today, out var d2))
        {
            // "a - b" is a subtraction (a − b days); "a to b" counts from a to b. Shown earliest → latest.
            var days = m.Groups["op"].Value is "-" or "–" ? d1.DayNumber - d2.DayNumber : d2.DayNumber - d1.DayNumber;
            return new DateQueryResult(DateQueryKind.Difference, d1 < d2 ? d1 : d2, d1 < d2 ? d2 : d1, days);
        }

        return null;
    }

    public static DateOnly AddBusinessDays(DateOnly start, int days)
    {
        var step = days >= 0 ? 1 : -1;
        var d = start;
        var left = Math.Abs(days);
        while (left > 0)
        {
            d = d.AddDays(step);
            if (d.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday) left--;
        }
        return d;
    }
}
