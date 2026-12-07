using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Core.Usn;
using FileTrace.Engine;

namespace FileTrace.Tests;

/// <summary>
/// Simulated NTFS volume with a USN change journal. Emits record sequences the way NTFS does
/// (accumulated reason flags, separate old/new name records, CLOSE records).
/// </summary>
public sealed class FakeNtfsVolume
{
    public const ulong Root = 0x0005000000000005;
    private readonly object _lock = new();
    private readonly List<UsnRecord> _records = new();
    private readonly Dictionary<ulong, (ulong Parent, string Name, bool IsDir)> _items = new();
    private ulong _nextIndex = 100;
    private long _nextUsn = 4096;
    public ulong JournalId { get; private set; } = 0x01D0_0000_0000_0001;
    public long FirstUsn { get; private set; } = 4096;
    public bool JournalActive { get; set; } = true;
    public int MaxRecords { get; set; } = int.MaxValue;
    public DateTime Now { get; set; } = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    public int RecordCount { get { lock (_lock) return _records.Count; } }

    public ulong NewRef() => (1UL << 48) | _nextIndex++;

    private void Emit(ulong frn, ulong parent, string name, bool isDir, UsnReason reason)
    {
        lock (_lock)
        {
            Now = Now.AddMilliseconds(10);
            _records.Add(new UsnRecord(frn, parent, _nextUsn, Now, reason, isDir ? FileAttributeFlags.Directory : 0x20, name));
            _nextUsn += 96;
            while (_records.Count > MaxRecords)
            {
                _records.RemoveAt(0);
                FirstUsn = _records[0].Usn;
            }
            Monitor.PulseAll(_lock);
        }
    }

    /// <summary>Creates an item without journal records (exists before tracking).</summary>
    public ulong Preexisting(ulong parent, string name, bool isDir)
    {
        var frn = NewRef();
        _items[frn] = (parent, name, isDir);
        return frn;
    }

    public ulong Create(ulong parent, string name, bool isDir = false)
    {
        var frn = NewRef();
        _items[frn] = (parent, name, isDir);
        Emit(frn, parent, name, isDir, UsnReason.FileCreate);
        if (!isDir) Emit(frn, parent, name, isDir, UsnReason.FileCreate | UsnReason.DataExtend);
        Emit(frn, parent, name, isDir, UsnReason.FileCreate | (isDir ? 0 : UsnReason.DataExtend) | UsnReason.Close);
        return frn;
    }

    public void Rename(ulong frn, ulong newParent, string newName)
    {
        var (p, n, d) = _items[frn];
        Emit(frn, p, n, d, UsnReason.RenameOldName);
        _items[frn] = (newParent, newName, d);
        Emit(frn, newParent, newName, d, UsnReason.RenameOldName | UsnReason.RenameNewName);
        Emit(frn, newParent, newName, d, UsnReason.RenameOldName | UsnReason.RenameNewName | UsnReason.Close);
    }

    public void Modify(ulong frn)
    {
        var (p, n, d) = _items[frn];
        Emit(frn, p, n, d, UsnReason.DataOverwrite);
        Emit(frn, p, n, d, UsnReason.DataOverwrite | UsnReason.Close);
    }

    public void Delete(ulong frn)
    {
        var (p, n, d) = _items[frn];
        Emit(frn, p, n, d, UsnReason.FileDelete | UsnReason.Close);
        _items.Remove(frn);
    }

    /// <summary>Temp file created and deleted within one open handle.</summary>
    public void Transient(ulong parent, string name)
    {
        var frn = NewRef();
        Emit(frn, parent, name, false, UsnReason.FileCreate);
        Emit(frn, parent, name, false, UsnReason.FileCreate | UsnReason.FileDelete | UsnReason.Close);
    }

    public void ResetJournal()
    {
        lock (_lock)
        {
            JournalId++;
            _records.Clear();
            FirstUsn = _nextUsn;
        }
    }

    public UsnJournalData? Query()
    {
        lock (_lock)
            return JournalActive ? new UsnJournalData(JournalId, FirstUsn, _nextUsn, FirstUsn, long.MaxValue, 32 << 20, 8 << 20) : null;
    }

    public UsnReadResult Read(long start, ulong journalId, bool wait, Func<bool> cancelled)
    {
        lock (_lock)
        {
            if (!JournalActive) throw new JournalNotActiveException("not active");
            if (journalId != JournalId) throw new JournalNotActiveException("journal id mismatch");
            while (true)
            {
                if (start < FirstUsn) throw new JournalEntryDeletedException("purged");
                var list = _records.Where(r => r.Usn >= start).Take(500).ToList();
                if (list.Count > 0) return new UsnReadResult(list[^1].Usn + 96, list);
                if (!wait) return new UsnReadResult(_nextUsn, list);
                Monitor.Wait(_lock, 50);
                if (cancelled()) throw new ReadCancelledException();
                if (journalId != JournalId) throw new JournalNotActiveException("journal id mismatch");
            }
        }
    }

    public IEnumerable<MftEntry> Enumerate(bool dirsOnly) =>
        _items.Where(kv => !dirsOnly || kv.Value.IsDir).Select(kv => new MftEntry(kv.Key, kv.Value.Parent, kv.Value.Name, kv.Value.IsDir)).ToList();

    public void Wake() { lock (_lock) Monitor.PulseAll(_lock); }
}

public sealed class FakeUsnHandle(FakeNtfsVolume vol) : IUsnVolume
{
    private volatile bool _cancel;
    public ulong RootRef => FakeNtfsVolume.Root;
    public UsnJournalData? Query() => vol.Query();
    public UsnJournalData Create(ulong maximumSize, ulong allocationDelta) { vol.JournalActive = true; return vol.Query()!.Value; }
    public UsnReadResult Read(long startUsn, ulong journalId, bool wait)
    {
        _cancel = false;
        return vol.Read(startUsn, journalId, wait, () => _cancel);
    }
    public IEnumerable<MftEntry> EnumerateMft(bool directoriesOnly, CancellationToken ct) => vol.Enumerate(directoriesOnly);
    public void CancelPendingRead() { _cancel = true; vol.Wake(); }
    public void Dispose() { }
}

public sealed class FakePlatform : PlatformBase
{
    public readonly Dictionary<string, (VolumeInfo Info, FakeNtfsVolume? Ntfs)> Volumes = new();
    public bool Elevated { get; set; } = true;
    public Action? VolumeChanged;
    public override bool IsElevated => Elevated;

    public override IReadOnlyList<VolumeInfo> GetVolumes() { lock (Volumes) return Volumes.Values.Select(v => v.Info).ToList(); }

    public override IDisposable? SubscribeVolumeChanges(Action onChanged)
    {
        VolumeChanged = onChanged;
        return null;
    }

    public override IUsnVolume OpenUsnVolume(VolumeInfo volume)
    {
        if (!Elevated) throw new UnauthorizedAccessException("denied");
        (VolumeInfo Info, FakeNtfsVolume? Ntfs) v;
        lock (Volumes) v = Volumes.Values.First(x => x.Info.VolumeKey == volume.VolumeKey);
        if (v.Ntfs is null) throw new UsnNotSupportedException("no journal");
        return new FakeUsnHandle(v.Ntfs);
    }

    public override FileStat? Stat(string fullPath) => null;

    public static VolumeInfo Ntfs(string mount, uint serial, string label = "Data") => new()
    {
        VolumeKey = VolumeInfo.BuildKey("NTFS", serial), SerialNumber = serial, FileSystem = "NTFS", MountPoint = mount,
        Label = label, DriveKind = DriveKind.Fixed, TotalSize = 1L << 40,
    };
}
