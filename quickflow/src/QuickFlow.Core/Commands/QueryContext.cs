using QuickFlow.Core.Localization;
using QuickFlow.Core.Search;

namespace QuickFlow.Core.Commands;

public sealed class QueryContext
{
    public QueryContext(string raw, AppLanguage language, DateTimeOffset now, CancellationToken cancellation = default)
    {
        Raw = raw ?? "";
        Text = Raw.Trim();
        Language = language;
        Now = now;
        Cancellation = cancellation;
        var space = Text.IndexOfAny([' ', '\t']);
        Keyword = (space < 0 ? Text : Text[..space]).ToLowerInvariant();
        Rest = space < 0 ? "" : Text[(space + 1)..].Trim();
        Normalized = TextNormalizer.Normalize(Text);
    }

    public string Raw { get; }
    /// <summary>The trimmed query.</summary>
    public string Text { get; }
    /// <summary>First word, lower case.</summary>
    public string Keyword { get; }
    /// <summary>Everything after the first word.</summary>
    public string Rest { get; }
    /// <summary>Lower case, Turkish letters folded, used for matching.</summary>
    public string Normalized { get; }
    public AppLanguage Language { get; }
    public DateTimeOffset Now { get; }
    public CancellationToken Cancellation { get; }
    public bool IsEmpty => Text.Length == 0;

    /// <summary>When the query starts with one of the keywords, returns the remaining text.</summary>
    public bool TryKeyword(IEnumerable<string> keywords, out string rest)
    {
        foreach (var k in keywords)
        {
            if (Keyword == k || TextNormalizer.Normalize(Keyword) == TextNormalizer.Normalize(k))
            {
                rest = Rest;
                return true;
            }
        }
        rest = "";
        return false;
    }
}

public interface ICommandProvider
{
    /// <summary>Short id for diagnostics and settings.</summary>
    string Id { get; }

    /// <summary>Must be fast (in-memory work only); called on a background thread for every keystroke.</summary>
    IEnumerable<SearchResult> Query(QueryContext context);
}
