namespace QuickFlow.Core.Files;

/// <summary>Validation used before any file operation, to stop path traversal and reserved names.</summary>
public static class PathSafety
{
    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    // Windows rules, applied on every OS so behaviour (and tests) are the same everywhere.
    private static readonly char[] InvalidNameChars =
        ['<', '>', ':', '"', '/', '\\', '|', '?', '*', .. Enumerable.Range(0, 32).Select(i => (char)i)];

    public const int MaxNameLength = 255;

    /// <summary>Returns null when <paramref name="name"/> is a safe single file name; otherwise an error key.</summary>
    public static string? ValidateFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "file.error.emptyName";
        if (name.Length > MaxNameLength) return "file.error.nameTooLong";
        if (name.IndexOfAny(InvalidNameChars) >= 0) return "file.error.invalidChars";
        if (name is "." or ".." || name.EndsWith('.') || name.EndsWith(' ')) return "file.error.invalidName";
        var stem = name.Split('.')[0].TrimEnd();
        if (ReservedNames.Contains(stem)) return "file.error.reservedName";
        return null;
    }

    /// <summary>True when <paramref name="path"/>, after normalization, is inside <paramref name="directory"/>.</summary>
    public static bool IsInside(string directory, string path)
    {
        var dir = Path.GetFullPath(directory);
        var full = Path.GetFullPath(path);
        if (!dir.EndsWith(Path.DirectorySeparatorChar)) dir += Path.DirectorySeparatorChar;
        var cmp = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return full.StartsWith(dir, cmp);
    }

    /// <summary>Combines a directory and a validated file name and checks the result stays in the directory.</summary>
    public static string CombineSafe(string directory, string fileName)
    {
        var err = ValidateFileName(fileName);
        if (err is not null) throw new ArgumentException(err, nameof(fileName));
        var combined = Path.GetFullPath(Path.Combine(directory, fileName));
        if (!IsInside(directory, combined)) throw new ArgumentException("file.error.outside", nameof(fileName));
        return combined;
    }

    /// <summary>Accepts typed paths like "C:\x", "%USERPROFILE%\x" or "~\x" and returns a full path, or null.</summary>
    public static string? TryNormalizeUserPath(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().Trim('"');
        if (t.StartsWith('~')) t = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + t[1..];
        t = Environment.ExpandEnvironmentVariables(t);
        var looksLikePath = (t.Length >= 3 && char.IsAsciiLetter(t[0]) && t[1] == ':' && (t[2] == '\\' || t[2] == '/'))
                            || t.StartsWith(@"\\", StringComparison.Ordinal)
                            || (!OperatingSystem.IsWindows() && t.StartsWith('/'));
        if (!looksLikePath) return null;
        try { return Path.GetFullPath(t); }
        catch (Exception) { return null; }
    }
}
