using QuickFlow.Core.Search;

namespace QuickFlow.Core.Files;

public sealed record IndexedFile(string FullPath, string Name, string NormalizedName, bool IsDirectory, DateTime Modified);

public sealed record FileIndexOptions
{
    public IReadOnlyList<string> Roots { get; init; } = [];
    public int MaxDepth { get; init; } = 6;
    public int MaxEntries { get; init; } = 150_000;
    public bool IncludeHidden { get; init; }
    public IReadOnlyList<string> ExcludedFolderNames { get; init; } = DefaultExcluded;

    public static readonly IReadOnlyList<string> DefaultExcluded =
    [
        "node_modules", ".git", ".svn", ".hg", ".vs", ".idea", "bin", "obj", "__pycache__", ".venv", "venv",
        "$RECYCLE.BIN", "System Volume Information", "AppData", ".cache", ".nuget", "packages",
    ];
}

/// <summary>
/// In-memory index of file and folder names under the user's chosen folders. Built on a background thread at low
/// priority; searches are lock-free reads of an immutable snapshot.
/// </summary>
public sealed class FileIndex
{
    private volatile IReadOnlyList<IndexedFile> _entries = [];
    private int _building;

    public int Count => _entries.Count;
    public DateTimeOffset? LastBuilt { get; private set; }
    public bool IsBuilding => _building == 1;
    public event EventHandler? Rebuilt;

    public IReadOnlyList<IndexedFile> Snapshot => _entries;

    /// <summary>Scans the roots. Returns false when a build is already running.</summary>
    public bool Rebuild(FileIndexOptions options, CancellationToken ct = default)
    {
        if (Interlocked.Exchange(ref _building, 1) == 1) return false;
        try
        {
            var list = new List<IndexedFile>(Math.Min(options.MaxEntries, 50_000));
            var excluded = new HashSet<string>(options.ExcludedFolderNames, StringComparer.OrdinalIgnoreCase);
            var seenRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var root in options.Roots)
            {
                if (ct.IsCancellationRequested || list.Count >= options.MaxEntries) break;
                string full;
                try { full = Path.GetFullPath(root); } catch { continue; }
                if (!Directory.Exists(full) || !seenRoots.Add(full)) continue;
                Walk(full, 0, options, excluded, list, ct);
            }
            _entries = list;
            LastBuilt = DateTimeOffset.UtcNow;
        }
        finally
        {
            Interlocked.Exchange(ref _building, 0);
        }
        Rebuilt?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private static void Walk(string dir, int depth, FileIndexOptions o, HashSet<string> excluded, List<IndexedFile> list, CancellationToken ct)
    {
        if (depth > o.MaxDepth || ct.IsCancellationRequested) return;
        var opts = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            AttributesToSkip = o.IncludeHidden ? FileAttributes.System : FileAttributes.System | FileAttributes.Hidden,
            ReturnSpecialDirectories = false,
        };
        IEnumerable<FileSystemInfo> items;
        try { items = new DirectoryInfo(dir).EnumerateFileSystemInfos("*", opts); }
        catch (Exception) { return; }
        var subdirs = new List<string>();
        try
        {
            foreach (var fsi in items)
            {
                if (list.Count >= o.MaxEntries) return;
                var isDir = (fsi.Attributes & FileAttributes.Directory) != 0;
                if (isDir)
                {
                    if (excluded.Contains(fsi.Name) || (fsi.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    subdirs.Add(fsi.FullName);
                }
                list.Add(new IndexedFile(fsi.FullName, fsi.Name, TextNormalizer.Normalize(fsi.Name), isDir, fsi.LastWriteTime));
            }
        }
        catch (Exception) { /* folder vanished or access denied mid-enumeration */ }
        foreach (var s in subdirs) Walk(s, depth + 1, o, excluded, list, ct);
    }

    /// <summary>Best matches by name. <paramref name="normalizedQuery"/> must be normalized.</summary>
    public IReadOnlyList<(IndexedFile File, double Score)> Search(string normalizedQuery, int max = 10, CancellationToken ct = default)
    {
        var entries = _entries;
        if (normalizedQuery.Length < 2 || entries.Count == 0) return [];
        var results = new List<(IndexedFile, double)>();
        var allowFuzzy = normalizedQuery.Length >= 4;
        for (var i = 0; i < entries.Count; i++)
        {
            if ((i & 4095) == 0 && ct.IsCancellationRequested) break;
            var e = entries[i];
            double s;
            if (e.NormalizedName.Contains(normalizedQuery, StringComparison.Ordinal))
                s = FuzzyMatcher.Score(normalizedQuery, e.NormalizedName);
            else if (allowFuzzy && e.NormalizedName.Length > 0 && e.NormalizedName[0] == normalizedQuery[0])
                s = FuzzyMatcher.Score(normalizedQuery, e.NormalizedName);
            else continue;
            if (s <= 0) continue;
            // Recently modified files are a bit more relevant.
            var ageDays = (DateTime.Now - e.Modified).TotalDays;
            if (ageDays < 7) s += 4; else if (ageDays < 60) s += 2;
            results.Add((e, s));
        }
        return results.OrderByDescending(r => r.Item2).ThenBy(r => r.Item1.Name.Length).Take(max).ToList();
    }
}
