namespace FileTrace.Core.Usn;

/// <summary>Managed representation of a USN_RECORD_V2 / V3 entry.</summary>
public readonly record struct UsnRecord(
    ulong FileRef,
    ulong ParentRef,
    long Usn,
    DateTime TimeUtc,
    UsnReason Reason,
    uint Attributes,
    string Name,
    ushort MajorVersion = 2)
{
    public bool IsDirectory => (Attributes & FileAttributeFlags.Directory) != 0;
    public bool Has(UsnReason flag) => (Reason & flag) != 0;
}

/// <summary>USN_JOURNAL_DATA.</summary>
public readonly record struct UsnJournalData(
    ulong JournalId,
    long FirstUsn,
    long NextUsn,
    long LowestValidUsn,
    long MaxUsn,
    ulong MaximumSize,
    ulong AllocationDelta);

/// <summary>Result of an FSCTL_READ_USN_JOURNAL call.</summary>
public sealed record UsnReadResult(long NextUsn, IReadOnlyList<UsnRecord> Records);

/// <summary>An MFT entry returned by FSCTL_ENUM_USN_DATA.</summary>
public readonly record struct MftEntry(ulong FileRef, ulong ParentRef, string Name, bool IsDirectory);
