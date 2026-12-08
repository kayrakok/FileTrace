namespace QuickFlow.Core.Search;

/// <summary>
/// Scores how well a query matches a candidate name. Exact &gt; prefix &gt; word start &gt; acronym &gt; substring
/// &gt; in-order letters &gt; small typos. Returns 0 for no match, otherwise 1..100.
/// Both inputs should be normalized with <see cref="TextNormalizer"/>.
/// </summary>
public static class FuzzyMatcher
{
    public static double Score(string query, string candidate)
    {
        if (query.Length == 0 || candidate.Length == 0) return 0;
        if (candidate == query) return 100;
        if (candidate.StartsWith(query, StringComparison.Ordinal))
            return 90 + 8.0 * query.Length / candidate.Length;

        var words = SplitWords(candidate);
        // Query matches the start of a later word ("code" in "visual studio code").
        foreach (var w in words.Skip(1))
            if (w.StartsWith(query, StringComparison.Ordinal))
                return 78 + 8.0 * query.Length / candidate.Length;

        // Multi-word query: every query word starts some candidate word ("vis cod").
        var qWords = SplitWords(query);
        if (qWords.Count > 1 && qWords.All(q => words.Any(w => w.StartsWith(q, StringComparison.Ordinal))))
            return 74;

        // Acronym: "vsc" -> "Visual Studio Code".
        if (words.Count > 1 && query.Length >= 2 && query.Length <= words.Count)
        {
            var acronym = string.Concat(words.Select(w => w[0]));
            if (acronym.StartsWith(query, StringComparison.Ordinal)) return 72;
        }

        var idx = candidate.IndexOf(query, StringComparison.Ordinal);
        if (idx >= 0) return 60 + 10.0 * query.Length / candidate.Length;

        // All letters in order ("chrm" -> "chrome"), only for reasonably dense matches.
        if (query.Length >= 3 && IsSubsequence(query, candidate, out var span) && span <= query.Length * 2 + 1)
            return 40 + 10.0 * query.Length / span;

        // Typos: compare against each word and against the whole name.
        if (query.Length >= 4)
        {
            var allowed = query.Length >= 8 ? 2 : 1;
            var best = int.MaxValue;
            foreach (var w in words.Append(candidate))
            {
                // Compare with the word's prefix of the same length so "chrom" still matches "chromebook".
                var target = w.Length > query.Length + allowed ? w[..(query.Length + allowed)] : w;
                best = Math.Min(best, Math.Min(Distance(query, target, allowed), Distance(query, w.Length > query.Length ? w[..query.Length] : w, allowed)));
            }
            if (best <= allowed) return 35 - best * 8;
        }
        return 0;
    }

    public static List<string> SplitWords(string s)
    {
        var list = new List<string>();
        var start = -1;
        for (var i = 0; i <= s.Length; i++)
        {
            var sep = i == s.Length || !char.IsLetterOrDigit(s[i]);
            if (sep)
            {
                if (start >= 0) list.Add(s[start..i]);
                start = -1;
            }
            else if (start < 0) start = i;
        }
        return list;
    }

    private static bool IsSubsequence(string q, string c, out int span)
    {
        span = 0;
        var qi = 0;
        var first = -1;
        for (var i = 0; i < c.Length && qi < q.Length; i++)
        {
            if (c[i] == q[qi])
            {
                if (first < 0) first = i;
                qi++;
                if (qi == q.Length) span = i - first + 1;
            }
        }
        return qi == q.Length;
    }

    /// <summary>Optimal string alignment (Damerau-Levenshtein) distance, stops early above <paramref name="max"/>.</summary>
    public static int Distance(string a, string b, int max)
    {
        if (Math.Abs(a.Length - b.Length) > max) return max + 1;
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            var rowMin = int.MaxValue;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                var v = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    v = Math.Min(v, d[i - 2, j - 2] + 1);
                d[i, j] = v;
                rowMin = Math.Min(rowMin, v);
            }
            if (rowMin > max) return max + 1;
        }
        return d[a.Length, b.Length];
    }
}
