namespace FileTrace.Core.Model;

/// <summary>
/// A normalized file-system change produced by a tracking source (USN journal, watcher, snapshot diff).
/// Paths are volume relative (no drive letter, no leading backslash), e.g. "Users\a\Desktop\x.txt".
/// </summary>
public sealed record FileChange
{
    public long VolumeId { get; init; }
    /// <summary>NTFS file reference number (includes sequence number). 0 when unknown.</summary>
    public ulong FileRef { get; init; }
    public ulong ParentRef { get; init; }
    public bool IsDirectory { get; init; }
    public FileEventKind Kind { get; init; }
    public DateTime TimeUtc { get; init; }
    public string? OldPath { get; init; }
    public string? NewPath { get; init; }
    public long? Size { get; init; }
    public long Usn { get; init; }
    public EventSource Source { get; init; }
    public Confidence Confidence { get; init; } = Confidence.High;
    public string? Detail { get; init; }

    /// <summary>The path that best identifies the item after this change.</summary>
    public string? CurrentPath => NewPath ?? OldPath;

    public string Name => PathUtil.GetName(CurrentPath ?? string.Empty);
}
