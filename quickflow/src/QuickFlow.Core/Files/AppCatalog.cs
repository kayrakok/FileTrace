using QuickFlow.Core.Search;

namespace QuickFlow.Core.Files;

public sealed record AppEntry(string Id, string Name, string Target, bool IsPackaged, string? IconPath, string? Description)
{
    public string NormalizedName { get; } = TextNormalizer.Normalize(Name);
    /// <summary>Executable file name without extension, normalized ("winword" for Word).</summary>
    public string NormalizedExe { get; init; } = "";
}

public sealed record OpenWindowEntry(long Handle, string Title, string ProcessName, string? ExePath);

/// <summary>Platform side: scans Start menu shortcuts, packaged apps and open windows.</summary>
public interface IAppSource
{
    IReadOnlyList<AppEntry> ScanApps(CancellationToken ct);
    IReadOnlyList<OpenWindowEntry> GetOpenWindows();
}

/// <summary>Cached list of applications; scanning happens in the background.</summary>
public sealed class AppCatalog(IAppSource source)
{
    private volatile IReadOnlyList<AppEntry> _apps = [];
    private int _scanning;

    public IReadOnlyList<AppEntry> Apps => _apps;
    public IAppSource Source => source;
    public event EventHandler? Changed;

    public void Refresh(CancellationToken ct = default)
    {
        if (Interlocked.Exchange(ref _scanning, 1) == 1) return;
        try
        {
            var list = source.ScanApps(ct);
            // Same name twice (user + all users Start menu): keep one.
            _apps = list.GroupBy(a => a.NormalizedName).Select(g => g.First()).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        finally
        {
            Interlocked.Exchange(ref _scanning, 0);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public IReadOnlyList<(AppEntry App, double Score)> Search(string normalizedQuery, int max = 8)
    {
        if (normalizedQuery.Length == 0) return [];
        var res = new List<(AppEntry, double)>();
        foreach (var a in _apps)
        {
            var s = FuzzyMatcher.Score(normalizedQuery, a.NormalizedName);
            if (a.NormalizedExe.Length > 0) s = Math.Max(s, FuzzyMatcher.Score(normalizedQuery, a.NormalizedExe) - 5);
            if (s > 0) res.Add((a, s));
        }
        return res.OrderByDescending(r => r.Item2).ThenBy(r => r.Item1.Name.Length).Take(max).ToList();
    }
}
