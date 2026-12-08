using System.Text.RegularExpressions;
using QuickFlow.Core.Util;

namespace QuickFlow.Core.Units;

public sealed record ConversionRequest(double Value, UnitDef From, UnitDef? To);

public static partial class UnitConverter
{
    private static readonly string[] Connectors = ["to", "in", "into", "=", "->", "→", "kac", "kaç", "olarak", "ise", "as"];

    public static double Convert(double value, UnitDef from, UnitDef to)
    {
        if (from.Category != to.Category) throw new ArgumentException("Units are in different categories.");
        return to.FromBase(from.ToBase(value));
    }

    [GeneratedRegex(@"^\s*(?<num>[-+]?\d[\d.,]*(?:[eE][-+]?\d+)?)\s*(?<rest>.*)$")]
    private static partial Regex LeadingNumber();

    /// <summary>
    /// Parses "10 km mile", "10km to mi", "10 km in miles", "100 f c", "5 metre kaç inç", "1,5 gb mb", "10 km".
    /// Returns null when the text is not a conversion.
    /// </summary>
    public static ConversionRequest? Parse(string text)
    {
        var m = LeadingNumber().Match(text);
        if (!m.Success) return null;
        if (!NumberFormat.TryParseFlexible(m.Groups["num"].Value, out var value)) return null;
        var rest = m.Groups["rest"].Value.Trim().TrimEnd('?', '.');
        if (rest.Length == 0) return null;
        var tokens = rest.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries).ToList();
        // "10 km = ? mi"
        tokens.RemoveAll(t => t == "?");
        if (tokens.Count == 0 || tokens.Count > 8) return null;

        // Only a source unit: "10 km".
        var only = UnitCatalog.Find(string.Join(' ', tokens));
        if (only is not null) return new ConversionRequest(value, only, null);

        for (var i = 1; i < tokens.Count; i++)
        {
            var from = UnitCatalog.Find(string.Join(' ', tokens.Take(i)));
            if (from is null) continue;
            var right = tokens.Skip(i).ToList();
            // Connector form first: "10 km in mi" (but "10 in cm" still works because "in" is the source unit).
            if (right.Count > 1 && Connectors.Contains(right[0], StringComparer.OrdinalIgnoreCase))
            {
                var to1 = UnitCatalog.Find(string.Join(' ', right.Skip(1)));
                if (to1 is not null && to1.Category == from.Category) return new ConversionRequest(value, from, to1);
            }
            var to2 = UnitCatalog.Find(string.Join(' ', right));
            if (to2 is not null && to2.Category == from.Category) return new ConversionRequest(value, from, to2);
        }
        return null;
    }

    /// <summary>Common targets shown when only a source unit was typed.</summary>
    public static IEnumerable<UnitDef> SuggestedTargets(UnitDef from)
    {
        string[] ids = from.Category switch
        {
            UnitCategory.Length => from.Id is "mi" or "ft" or "in" or "yd" ? ["km", "m", "cm"] : ["mi", "ft", "in", "m", "km"],
            UnitCategory.Mass => from.Id is "lb" or "oz" ? ["kg", "g"] : ["lb", "oz", "kg", "g"],
            UnitCategory.Temperature => ["c", "f", "k"],
            UnitCategory.Area => ["m2", "ft2", "ha", "donum", "acre"],
            UnitCategory.Volume => ["l", "ml", "gal", "m3"],
            UnitCategory.Speed => ["kmh", "mph", "mps", "kn"],
            UnitCategory.Data => ["mb", "gb", "mib", "gib", "kb"],
            UnitCategory.Time => ["s", "min", "h", "day"],
            UnitCategory.Energy => ["kj", "kcal", "kwh"],
            UnitCategory.Pressure => ["bar", "psi", "atm", "kpa"],
            _ => [],
        };
        return ids.Where(id => id != from.Id).Select(UnitCatalog.Get).Take(4);
    }
}
