namespace QuickFlow.Core.Text;

public enum DiffKind { Same, Added, Removed }

public sealed record DiffLine(DiffKind Kind, string Text, int? LeftNumber, int? RightNumber);

public sealed record DiffResult(IReadOnlyList<DiffLine> Lines, int Added, int Removed, int Unchanged)
{
    public bool Identical => Added == 0 && Removed == 0;
}

/// <summary>Line based diff (longest common subsequence, Myers-style linear-space would be overkill for UI input sizes).</summary>
public static class TextDiff
{
    public const int MaxLines = 20000;
    /// <summary>Upper bound for the LCS table after removing the common prefix and suffix (~16 MB).</summary>
    public const long MaxCells = 4_000_000;

    public static DiffResult Compare(string left, string right, bool ignoreCase = false, bool ignoreWhitespace = false)
    {
        var a = TextTools.SplitLines(left);
        var b = TextTools.SplitLines(right);
        if (a.Length > MaxLines || b.Length > MaxLines) throw new ArgumentException($"Too many lines (max {MaxLines}).");

        string Key(string s)
        {
            if (ignoreWhitespace) s = string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            return ignoreCase ? s.ToLowerInvariant() : s;
        }
        var ka = a.Select(Key).ToArray();
        var kb = b.Select(Key).ToArray();

        // Trim common prefix and suffix to keep the table small.
        var pre = 0;
        while (pre < ka.Length && pre < kb.Length && ka[pre] == kb[pre]) pre++;
        var suf = 0;
        while (suf < ka.Length - pre && suf < kb.Length - pre && ka[^(suf + 1)] == kb[^(suf + 1)]) suf++;

        var n = ka.Length - pre - suf;
        var m = kb.Length - pre - suf;
        if ((long)n * m > MaxCells) throw new ArgumentException("The texts differ in too many lines to compare.");
        var lcs = new int[n + 1, m + 1];
        for (var i = n - 1; i >= 0; i--)
            for (var j = m - 1; j >= 0; j--)
                lcs[i, j] = ka[pre + i] == kb[pre + j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

        var lines = new List<DiffLine>();
        for (var k = 0; k < pre; k++) lines.Add(new DiffLine(DiffKind.Same, a[k], k + 1, k + 1));
        int x = 0, y = 0;
        while (x < n || y < m)
        {
            if (x < n && y < m && ka[pre + x] == kb[pre + y])
            {
                lines.Add(new DiffLine(DiffKind.Same, a[pre + x], pre + x + 1, pre + y + 1));
                x++; y++;
            }
            else if (x < n && (y == m || lcs[x + 1, y] >= lcs[x, y + 1]))
            {
                lines.Add(new DiffLine(DiffKind.Removed, a[pre + x], pre + x + 1, null));
                x++;
            }
            else
            {
                lines.Add(new DiffLine(DiffKind.Added, b[pre + y], null, pre + y + 1));
                y++;
            }
        }
        for (var k = 0; k < suf; k++)
        {
            var ia = ka.Length - suf + k;
            var ib = kb.Length - suf + k;
            lines.Add(new DiffLine(DiffKind.Same, a[ia], ia + 1, ib + 1));
        }
        return new DiffResult(lines, lines.Count(l => l.Kind == DiffKind.Added), lines.Count(l => l.Kind == DiffKind.Removed), lines.Count(l => l.Kind == DiffKind.Same));
    }
}
