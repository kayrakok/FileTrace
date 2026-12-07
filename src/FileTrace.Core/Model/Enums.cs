namespace FileTrace.Core.Model;

/// <summary>Kind of a recorded file system event.</summary>
public enum FileEventKind
{
    Created = 1,
    Deleted = 2,
    Renamed = 3,
    Moved = 4,
    RenamedAndMoved = 5,
    Modified = 6,
    Recycled = 7,
    Restored = 8,
    MovedToOtherVolume = 9,
    PossibleCopy = 10,
    ParentMoved = 11,
    VolumeConnected = 20,
    VolumeDisconnected = 21,
    TrackingGap = 22,
    TrackingStarted = 23,
}

/// <summary>Origin of an event.</summary>
public enum EventSource
{
    UsnJournal = 1,
    FileSystemWatcher = 2,
    Snapshot = 3,
    RecycleBin = 4,
    HistoryImport = 5,
    System = 6,
    Correlation = 7,
}

/// <summary>How reliable a recorded piece of information is.</summary>
public enum Confidence
{
    Low = 1,
    Medium = 2,
    High = 3,
}

/// <summary>Last known state of a tracked file.</summary>
public enum FileState
{
    Exists = 0,
    InRecycleBin = 1,
    Deleted = 2,
    Unknown = 3,
    MovedToOtherVolume = 4,
}

public enum TrackingMode
{
    None = 0,
    UsnJournal = 1,
    Watcher = 2,
}

public enum VolumeStatus
{
    Unknown = 0,
    Tracking = 1,
    Limited = 2,
    Disabled = 3,
    Disconnected = 4,
    Error = 5,
    NotSupported = 6,
    Starting = 7,
}

public enum LinkKind
{
    None = 0,
    MovedFromOtherVolume = 1,
    MovedToOtherVolume = 2,
    PossibleCopyOf = 3,
}
