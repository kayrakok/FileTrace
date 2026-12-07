namespace FileTrace.Core.Usn;

/// <summary>
/// Reconstructs the directory map as it was at the start of the journal window.
/// <para>
/// The map obtained by enumerating the MFT reflects the volume "now". To replay historical journal records
/// with correct paths we need the state before the first record. For each directory reference we take the
/// (parent, name) of its earliest record in the window: that record always carries the state at that time
/// (RENAME_OLD_NAME records carry the old name). Directories created inside the window are removed.
/// </para>
/// </summary>
public sealed class HistoryReplay
{
    private readonly Dictionary<ulong, UsnRecord> _earliest = new();

    /// <summary>Feed every record of the window in journal order (pass 1).</summary>
    public void Observe(UsnRecord r)
    {
        if (!r.IsDirectory) return;
        _earliest.TryAdd(r.FileRef, r);
    }

    public int ObservedDirectories => _earliest.Count;

    /// <summary>Rewinds <paramref name="current"/> in place to the state at the beginning of the window.</summary>
    public void Rewind(DirectoryMap current)
    {
        foreach (var (frn, first) in _earliest)
        {
            if (first.Has(UsnReason.FileCreate))
                current.Remove(frn, trackDirty: false);
            else
                current.Set(frn, first.ParentRef, first.Name, trackDirty: false);
        }
    }
}
