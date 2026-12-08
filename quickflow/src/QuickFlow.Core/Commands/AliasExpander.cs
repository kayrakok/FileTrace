using QuickFlow.Core.Settings;

namespace QuickFlow.Core.Commands;

public static class AliasExpander
{
    /// <summary>Replaces a leading user alias ("c" → "calc") once. Aliases never expand recursively.</summary>
    public static string Expand(string query, IReadOnlyList<CommandAlias> aliases)
    {
        if (aliases.Count == 0 || string.IsNullOrWhiteSpace(query)) return query;
        var t = query.TrimStart();
        var sp = t.IndexOf(' ');
        var first = sp < 0 ? t : t[..sp];
        foreach (var a in aliases)
        {
            if (string.Equals(a.Alias.Trim(), first, StringComparison.OrdinalIgnoreCase))
                return a.Expansion.Trim() + (sp < 0 ? "" : t[sp..]);
        }
        return query;
    }
}
