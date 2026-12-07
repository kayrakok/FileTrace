namespace FileTrace.Core;

/// <summary>Helpers for Windows style, volume relative paths. Pure string logic (platform independent).</summary>
public static class PathUtil
{
    public const char Separator = '\\';
    public static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;
    public const StringComparison Comparison = StringComparison.OrdinalIgnoreCase;

    public static string GetName(string path)
    {
        if (string.IsNullOrEmpty(path)) return string.Empty;
        var trimmed = path.TrimEnd(Separator);
        var idx = trimmed.LastIndexOf(Separator);
        return idx < 0 ? trimmed : trimmed[(idx + 1)..];
    }

    public static string GetParent(string path)
    {
        if (string.IsNullOrEmpty(path)) return string.Empty;
        var trimmed = path.TrimEnd(Separator);
        var idx = trimmed.LastIndexOf(Separator);
        return idx < 0 ? string.Empty : trimmed[..idx];
    }

    /// <summary>Extension in lower case without the dot ("" for none).</summary>
    public static string GetExtension(string nameOrPath)
    {
        var name = GetName(nameOrPath);
        var idx = name.LastIndexOf('.');
        if (idx <= 0 || idx == name.Length - 1) return string.Empty;
        return name[(idx + 1)..].ToLowerInvariant();
    }

    public static string Combine(string a, string b)
    {
        if (string.IsNullOrEmpty(a)) return b ?? string.Empty;
        if (string.IsNullOrEmpty(b)) return a;
        return a.TrimEnd(Separator) + Separator + b.TrimStart(Separator);
    }

    public static string Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        var p = path.Trim().Replace('/', Separator);
        while (p.Contains("\\\\", StringComparison.Ordinal) && !p.StartsWith("\\\\", StringComparison.Ordinal))
            p = p.Replace("\\\\", "\\", StringComparison.Ordinal);
        return p.TrimEnd(Separator);
    }

    /// <summary>
    /// Splits an absolute display path ("D:\a\b") into drive root and volume relative part.
    /// Paths without a drive are returned unchanged as relative.
    /// </summary>
    public static (string? Root, string Relative) SplitRoot(string? path)
    {
        var p = Normalize(path);
        if (p.Length >= 2 && char.IsLetter(p[0]) && p[1] == ':')
        {
            var root = char.ToUpperInvariant(p[0]) + ":\\";
            var rel = p.Length > 2 ? p[2..].TrimStart(Separator) : string.Empty;
            return (root, rel);
        }
        return (null, p.TrimStart(Separator));
    }

    /// <summary>True when <paramref name="path"/> equals <paramref name="folder"/> or lies below it.</summary>
    public static bool IsUnder(string path, string folder)
    {
        if (string.IsNullOrEmpty(folder)) return true;
        if (path.Length < folder.Length) return false;
        if (!path.StartsWith(folder, Comparison)) return false;
        return path.Length == folder.Length || path[folder.Length] == Separator;
    }

    /// <summary>Replaces the <paramref name="oldPrefix"/> folder of <paramref name="path"/> by <paramref name="newPrefix"/>.</summary>
    public static string ReplacePrefix(string path, string oldPrefix, string newPrefix)
    {
        if (!IsUnder(path, oldPrefix)) return path;
        var rest = path[oldPrefix.Length..];
        if (string.IsNullOrEmpty(newPrefix)) return rest.TrimStart(Separator);
        return newPrefix + rest;
    }

    /// <summary>Upper bound for an ordinal-ignore-case prefix range query (folder + "\" .. folder + "]").</summary>
    public static (string Lower, string Upper) PrefixRange(string folder)
    {
        if (string.IsNullOrEmpty(folder)) return (string.Empty, "\uffff");
        return (folder + Separator, folder + ']');
    }

    public const string RecycleBinFolder = "$Recycle.Bin";

    public static bool IsInRecycleBin(string? relativePath) =>
        !string.IsNullOrEmpty(relativePath) &&
        (relativePath.StartsWith(RecycleBinFolder + Separator, Comparison) ||
         relativePath.Equals(RecycleBinFolder, Comparison));

    /// <summary>For "$Recycle.Bin\S-1-..\$RABC123.txt" returns "$Recycle.Bin\S-1-..\$IABC123.txt".</summary>
    public static string? RecycleInfoPathFor(string recycledPath)
    {
        var name = GetName(recycledPath);
        if (name.Length < 2 || !name.StartsWith("$R", StringComparison.Ordinal)) return null;
        return Combine(GetParent(recycledPath), "$I" + name[2..]);
    }

    public static string FormatSize(long? bytes)
    {
        if (bytes is null) return "—";
        double b = bytes.Value;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var i = 0;
        while (b >= 1024 && i < units.Length - 1) { b /= 1024; i++; }
        return i == 0 ? $"{bytes} {units[0]}" : $"{b:0.##} {units[i]}";
    }
}
