namespace FileTrace.Core.Model;

/// <summary>Describes a mounted volume as reported by the platform.</summary>
public sealed record VolumeInfo
{
    /// <summary>Stable identity derived from file system + serial number.</summary>
    public required string VolumeKey { get; init; }
    public string? GuidPath { get; init; }
    public uint SerialNumber { get; init; }
    public string Label { get; init; } = string.Empty;
    public string FileSystem { get; init; } = string.Empty;
    /// <summary>Mount point such as "C:\". May be null for volumes without a drive letter.</summary>
    public string? MountPoint { get; init; }
    public DriveKind DriveKind { get; init; }
    public long TotalSize { get; init; }
    public long FreeSpace { get; init; }

    public bool IsNtfs => string.Equals(FileSystem, "NTFS", StringComparison.OrdinalIgnoreCase);

    public static string BuildKey(string fileSystem, uint serial) =>
        $"{(string.IsNullOrEmpty(fileSystem) ? "UNKNOWN" : fileSystem.ToUpperInvariant())}-{serial:X8}";
}

public enum DriveKind
{
    Unknown = 0,
    Fixed = 1,
    Removable = 2,
    Network = 3,
    CdRom = 4,
    Ram = 5,
}
