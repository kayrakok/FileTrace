namespace FileTrace.Core;

/// <summary>
/// Decides whether a path is excluded from tracking. Folders are given as absolute paths ("C:\Windows")
/// or as relative fragments without drive ("AppData\Local\Temp") which match anywhere in the path.
/// </summary>
public sealed class PathFilter
{
    private readonly List<(string? Root, string Folder)> _absolute = new();
    private readonly List<string> _fragments = new();
    private readonly HashSet<string> _extensions = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _namePrefixes = new();

    public static PathFilter Empty { get; } = new([], []);

    public PathFilter(IEnumerable<string> excludedFolders, IEnumerable<string> excludedExtensions)
    {
        foreach (var raw in excludedFolders)
        {
            var expanded = Environment.ExpandEnvironmentVariables(raw ?? string.Empty);
            var (root, rel) = PathUtil.SplitRoot(expanded);
            if (root is null)
            {
                if (!string.IsNullOrEmpty(rel)) _fragments.Add(PathUtil.Separator + rel + PathUtil.Separator);
            }
            else
            {
                _absolute.Add((root, rel));
            }
        }
        foreach (var raw in excludedExtensions)
        {
            var e = (raw ?? string.Empty).Trim();
            if (e.Length == 0) continue;
            if (e.EndsWith('*'))
            {
                _namePrefixes.Add(e.TrimEnd('*'));
                continue;
            }
            e = e.TrimStart('*').TrimStart('.');
            if (e.Length > 0) _extensions.Add(e);
        }
    }

    /// <param name="mountPoint">Mount point of the volume ("C:\") or null.</param>
    /// <param name="relativePath">Volume relative path.</param>
    public bool IsExcluded(string? mountPoint, string? relativePath, bool isDirectory = false)
    {
        if (string.IsNullOrEmpty(relativePath)) return false;
        if (!isDirectory)
        {
            var name = PathUtil.GetName(relativePath);
            var ext = PathUtil.GetExtension(name);
            if (ext.Length > 0 && _extensions.Contains(ext)) return true;
            foreach (var prefix in _namePrefixes)
                if (name.StartsWith(prefix, PathUtil.Comparison)) return true;
        }
        if (mountPoint is not null)
        {
            foreach (var (root, folder) in _absolute)
            {
                if (!string.Equals(root, mountPoint, PathUtil.Comparison)) continue;
                if (folder.Length == 0 || PathUtil.IsUnder(relativePath, folder)) return true;
            }
        }
        if (_fragments.Count > 0)
        {
            var probe = PathUtil.Separator + relativePath + PathUtil.Separator;
            foreach (var f in _fragments)
                if (probe.Contains(f, PathUtil.Comparison)) return true;
        }
        return false;
    }
}
