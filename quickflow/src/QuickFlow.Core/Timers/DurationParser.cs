using System.Globalization;
using System.Text.RegularExpressions;

namespace QuickFlow.Core.Timers;

/// <summary>Parses "15m", "1h30m", "90s", "1:30", "01:02:03", "15 dk", "2 saat 10 dakika", "25" (minutes).</summary>
public static partial class DurationParser
{
    public static readonly TimeSpan Max = TimeSpan.FromDays(7);

    [GeneratedRegex(@"(?<n>\d+(?:[.,]\d+)?)\s*(?<u>[\p{L}]*)", RegexOptions.IgnoreCase)]
    private static partial Regex Part();

    [GeneratedRegex(@"^(?:(?<h>\d{1,3}):)?(?<m>\d{1,3}):(?<s>\d{1,2})$")]
    private static partial Regex Clock();

    public static bool TryParse(string? text, out TimeSpan duration)
    {
        duration = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var t = text.Trim().ToLowerInvariant();

        var c = Clock().Match(t);
        if (c.Success)
        {
            var h = c.Groups["h"].Success ? int.Parse(c.Groups["h"].Value, CultureInfo.InvariantCulture) : 0;
            var m = int.Parse(c.Groups["m"].Value, CultureInfo.InvariantCulture);
            var s = int.Parse(c.Groups["s"].Value, CultureInfo.InvariantCulture);
            if (s >= 60) return false;
            duration = new TimeSpan(h, m, s);
            return Valid(duration);
        }

        var total = TimeSpan.Zero;
        var pos = 0;
        var any = false;
        foreach (Match m in Part().Matches(t))
        {
            // Only spaces and connector words may appear between parts.
            var gap = t[pos..m.Index].Trim();
            if (gap.Length > 0 && gap is not "ve" and not "and" and not ",") return false;
            pos = m.Index + m.Length;
            var n = double.Parse(m.Groups["n"].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
            var unit = m.Groups["u"].Value;
            TimeSpan? part = unit switch
            {
                "" => TimeSpan.FromMinutes(n),
                "s" or "sn" or "sec" or "secs" or "second" or "seconds" or "saniye" => TimeSpan.FromSeconds(n),
                "m" or "min" or "mins" or "minute" or "minutes" or "dk" or "dak" or "dakika" => TimeSpan.FromMinutes(n),
                "h" or "hr" or "hrs" or "hour" or "hours" or "sa" or "saat" => TimeSpan.FromHours(n),
                "d" or "day" or "days" or "gün" or "gun" => TimeSpan.FromDays(n),
                _ => null,
            };
            if (part is null) return false;
            total += part.Value;
            any = true;
        }
        if (!any || t[pos..].Trim().Length > 0) return false;
        duration = TimeSpan.FromSeconds(Math.Round(total.TotalSeconds));
        return Valid(duration);
    }

    private static bool Valid(TimeSpan d) => d > TimeSpan.Zero && d <= Max;

    public static string Format(TimeSpan d, bool showTenths = false)
    {
        if (d < TimeSpan.Zero) d = TimeSpan.Zero;
        var core = d.TotalHours >= 1
            ? $"{(int)d.TotalHours}:{d.Minutes:00}:{d.Seconds:00}"
            : $"{d.Minutes:00}:{d.Seconds:00}";
        return showTenths ? core + "." + (d.Milliseconds / 100).ToString(CultureInfo.InvariantCulture) : core;
    }
}
