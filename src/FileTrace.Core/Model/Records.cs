namespace FileTrace.Core.Model;

public sealed record VolumeRecord
{
    public long Id { get; init; }
    public string VolumeKey { get; init; } = "";
    public string? GuidPath { get; init; }
    public uint SerialNumber { get; init; }
    public string Label { get; init; } = "";
    public string FileSystem { get; init; } = "";
    public string? MountPoint { get; init; }
    public DriveKind DriveKind { get; init; }
    public long TotalSize { get; init; }
    public long FreeSpace { get; init; }
    public bool IsConnected { get; init; }
    public bool TrackingEnabled { get; init; } = true;
    public TrackingMode TrackingMode { get; init; }
    public VolumeStatus Status { get; init; }
    public string? StatusDetail { get; init; }
    public ulong? JournalId { get; init; }
    public long? NextUsn { get; init; }
    public long? ResumeUsn { get; init; }
    public long? JournalFirstUsn { get; init; }
    public long? JournalMaxSize { get; init; }
    public DateTime? JournalOldestTime { get; init; }
    public bool DirsReady { get; init; }
    public DateTime FirstSeen { get; init; }
    public DateTime LastSeen { get; init; }
    public DateTime? LastEventTime { get; init; }
    public bool HistoryImported { get; init; }

    public string DisplayName
    {
        get
        {
            var letter = string.IsNullOrEmpty(MountPoint) ? null : MountPoint.TrimEnd('\\');
            var label = string.IsNullOrWhiteSpace(Label) ? null : Label;
            return (letter, label) switch
            {
                (not null, not null) => $"{label} ({letter})",
                (not null, null) => letter,
                (null, not null) => label,
                _ => VolumeKey,
            };
        }
    }

    /// <summary>Builds a displayable absolute path from a volume relative path.</summary>
    public string ToDisplayPath(string? relativePath)
    {
        relativePath ??= string.Empty;
        if (!string.IsNullOrEmpty(MountPoint))
            return PathUtil.Combine(MountPoint, relativePath);
        var label = string.IsNullOrWhiteSpace(Label) ? VolumeKey : Label;
        return $"[{label}]\\{relativePath}";
    }
}

public sealed record TrackedFile
{
    public long Id { get; init; }
    public long VolumeId { get; init; }
    public ulong? FileRef { get; init; }
    public bool IsDirectory { get; init; }
    public string Name { get; init; } = "";
    public string Extension { get; init; } = "";
    public string RelativePath { get; init; } = "";
    public long? Size { get; init; }
    public DateTime FirstSeen { get; init; }
    public DateTime LastSeen { get; init; }
    public FileState State { get; init; }
    public DateTime? DeletedAt { get; init; }
    public string? RecyclePath { get; init; }
    public string? Hash { get; init; }
    public Confidence Confidence { get; init; }
    public long? LinkedFileId { get; init; }
    public LinkKind LinkKind { get; init; }
}

public sealed record FileEventRecord
{
    public long Id { get; init; }
    public long? FileId { get; init; }
    public long? VolumeId { get; init; }
    public DateTime Time { get; init; }
    public FileEventKind Kind { get; init; }
    public string? OldPath { get; init; }
    public string? NewPath { get; init; }
    public long? Size { get; init; }
    public long Usn { get; init; }
    public EventSource Source { get; init; }
    public Confidence Confidence { get; init; }
    public string? Detail { get; init; }
    public bool IsDirectory { get; init; }
}

public sealed record NameHistoryEntry
{
    public long Id { get; init; }
    public long FileId { get; init; }
    public string Name { get; init; } = "";
    public string RelativePath { get; init; } = "";
    public DateTime From { get; init; }
    public DateTime? To { get; init; }
}

public sealed record TrackingGap
{
    public long Id { get; init; }
    public long? VolumeId { get; init; }
    public DateTime Start { get; init; }
    public DateTime End { get; init; }
    public string Reason { get; init; } = "";
    public string? Detail { get; init; }
}
