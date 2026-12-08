using System.Security.Cryptography;
using System.Text;

namespace QuickFlow.Core.Clipboard;

public enum ClipKind { Text = 0, Link = 1, Image = 2, Files = 3 }

public sealed class ClipItem
{
    public long Id { get; set; }
    public ClipKind Kind { get; set; }
    /// <summary>Text, link, or newline-separated file paths. For images a short description.</summary>
    public string Text { get; set; } = "";
    public byte[]? ImagePng { get; set; }
    public byte[]? ThumbnailPng { get; set; }
    public int ImageWidth { get; set; }
    public int ImageHeight { get; set; }
    public string Hash { get; set; } = "";
    public string? SourceApp { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastUsedAt { get; set; }
    public bool Pinned { get; set; }
    public int UseCount { get; set; }

    public static string ComputeHash(ClipKind kind, string text, byte[]? image)
    {
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        h.AppendData(BitConverter.GetBytes((int)kind));
        h.AppendData(Encoding.UTF8.GetBytes(text));
        if (image is not null) h.AppendData(image);
        return Convert.ToHexStringLower(h.GetHashAndReset());
    }

    public static ClipKind ClassifyText(string text)
    {
        var t = text.Trim();
        return Commands.UrlSafety.TryGetSafeUrl(t, out _) && !t.Contains(' ') && (t.Contains("://") || t.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            ? ClipKind.Link
            : ClipKind.Text;
    }
}

public sealed class ClipboardPolicy
{
    public bool Enabled { get; set; } = true;
    public bool SkipSensitive { get; set; } = true;
    public bool SaveImages { get; set; } = true;
    public int MaxImageBytes { get; set; } = 8 * 1024 * 1024;
    public int MaxTextLength { get; set; } = 1_000_000;
    /// <summary>Process names (without .exe), case-insensitive.</summary>
    public HashSet<string> ExcludedApps { get; set; } = new(DefaultExcludedApps, StringComparer.OrdinalIgnoreCase);

    public static readonly string[] DefaultExcludedApps =
    [
        "KeePass", "KeePassXC", "1Password", "Bitwarden", "LastPass", "Dashlane", "Enpass", "RoboForm", "NordPass",
        "KeeWeb", "Keeper", "ProtonPass", "CredentialUIBroker", "LogonUI", "consent",
    ];
}

public enum ClipDecision { Save, Disabled, ExcludedApp, Sensitive, MarkedPrivateBySource, TooLarge, Empty }

public static class ClipboardGate
{
    /// <summary>Decides whether a new clipboard entry may be stored in history.</summary>
    public static ClipDecision Evaluate(ClipboardPolicy policy, ClipKind kind, string? text, int imageBytes, string? sourceApp, bool sourceMarkedPrivate)
    {
        if (!policy.Enabled) return ClipDecision.Disabled;
        if (sourceMarkedPrivate) return ClipDecision.MarkedPrivateBySource;
        if (sourceApp is not null && policy.ExcludedApps.Contains(Path.GetFileNameWithoutExtension(sourceApp))) return ClipDecision.ExcludedApp;
        switch (kind)
        {
            case ClipKind.Image:
                if (!policy.SaveImages) return ClipDecision.Disabled;
                if (imageBytes <= 0) return ClipDecision.Empty;
                if (imageBytes > policy.MaxImageBytes) return ClipDecision.TooLarge;
                return ClipDecision.Save;
            default:
                if (string.IsNullOrWhiteSpace(text)) return ClipDecision.Empty;
                if (text.Length > policy.MaxTextLength) return ClipDecision.TooLarge;
                if (policy.SkipSensitive && kind != ClipKind.Files && SensitiveContentDetector.Detect(text) != SensitiveKind.None)
                    return ClipDecision.Sensitive;
                return ClipDecision.Save;
        }
    }
}

public interface IClipboardStore
{
    /// <summary>Adds or, when the same content exists, moves it to the top. Returns the item id.</summary>
    long Upsert(ClipItem item);
    IReadOnlyList<ClipItem> Query(string? search, ClipKind? kind, bool pinnedOnly, int limit, int offset = 0, bool includeImages = false);
    ClipItem? Get(long id, bool includeImage = true);
    void SetPinned(long id, bool pinned);
    void Delete(long id);
    int DeleteAll(bool keepPinned);
    void MarkUsed(long id);
    /// <summary>Applies retention: removes unpinned items older than <paramref name="maxAge"/> and beyond <paramref name="maxItems"/>.</summary>
    int Cleanup(TimeSpan? maxAge, int maxItems);
    int Count();
}
