using System.Collections.Concurrent;
using FileTrace.Core;
using FileTrace.Core.Logging;
using FileTrace.Core.Model;
using FileTrace.Core.RecycleBin;

namespace FileTrace.Engine;

/// <summary>
/// Live tracking with FileSystemWatcher. Used for file systems without a change journal (FAT32, exFAT, ...)
/// and for NTFS when the process has no administrator rights. Cannot see changes made while not running;
/// for non-NTFS volumes a snapshot comparison fills that gap (with medium confidence).
/// </summary>
public sealed class WatcherTracker : VolumeTracker
{
    private readonly string? _limitedReason;
    private FileSystemWatcher? _fsw;
    private readonly ConcurrentQueue<Raw> _queue = new();
    private readonly AutoResetEvent _signal = new(false);
    private Thread? _thread;
    private volatile bool _stop;
    private Dictionary<string, (long Size, long MTime, bool IsDir)>? _snapshot;
    private readonly bool _useSnapshot;

    public static readonly TimeSpan MovePairWindow = TimeSpan.FromMilliseconds(1500);
    public const int MaxSnapshotEntries = 300_000;

    private enum RawKind { Created, Deleted, Changed, Renamed, Overflow }
    private readonly record struct Raw(RawKind Kind, string FullPath, string? OldFullPath, DateTime Time);

    private sealed record PendingDelete(FileChange Change, DateTime Time);

    public WatcherTracker(TrackerContext ctx, VolumeRecord volume, VolumeInfo info, string? limitedReason) : base(ctx, volume, info)
    {
        _limitedReason = limitedReason;
        _useSnapshot = !info.IsNtfs && ctx.Settings().SnapshotNonNtfsDrives;
    }

    public override TrackingMode Mode => TrackingMode.Watcher;
    public ManualResetEventSlim Ready { get; } = new(false);

    public override void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = $"Watcher {Info.MountPoint}", Priority = ThreadPriority.BelowNormal };
        _thread.Start();
    }

    public override void Stop()
    {
        _stop = true;
        _signal.Set();
        if (_thread is not null && _thread.IsAlive && Thread.CurrentThread != _thread) _thread.Join(TimeSpan.FromSeconds(10));
        _fsw?.Dispose();
        _fsw = null;
    }

    private void Run()
    {
        try
        {
            var store = Ctx.Store;
            var rec = store.GetVolume(Volume.Id)!;
            store.SetVolumeState(Volume.Id, connected: true, mode: TrackingMode.Watcher, status: VolumeStatus.Starting, detail: "indexing");

            _fsw = new FileSystemWatcher(Root)
            {
                IncludeSubdirectories = true,
                InternalBufferSize = 64 * 1024,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            _fsw.Created += (_, e) => Enqueue(new Raw(RawKind.Created, e.FullPath, null, Ctx.Clock()));
            _fsw.Deleted += (_, e) => Enqueue(new Raw(RawKind.Deleted, e.FullPath, null, Ctx.Clock()));
            _fsw.Changed += (_, e) => Enqueue(new Raw(RawKind.Changed, e.FullPath, null, Ctx.Clock()));
            _fsw.Renamed += (_, e) => Enqueue(new Raw(RawKind.Renamed, e.FullPath, e.OldFullPath, Ctx.Clock()));
            _fsw.Error += (_, e) => Enqueue(new Raw(RawKind.Overflow, Root, e.GetException()?.Message, Ctx.Clock()));
            _fsw.EnableRaisingEvents = true;

            // While not running we could not observe this volume.
            var lastSeen = rec.LastEventTime is { } le && le > rec.LastSeen ? le : rec.LastSeen;
            var wasTracked = rec.TrackingMode != TrackingMode.None || rec.LastEventTime is not null;
            if (wasTracked && Ctx.Clock() - lastSeen > TimeSpan.FromMinutes(2))
                store.AddGap(Volume.Id, lastSeen, Ctx.Clock(), "not_observed", _useSnapshot ? "snapshot_compared" : null);

            if (_useSnapshot) RunSnapshotComparison();
            else if (!wasTracked) store.AddSystemEvent(Volume.Id, FileEventKind.TrackingStarted, Ctx.Clock(), "watcher");

            store.SetVolumeState(Volume.Id, connected: true, mode: TrackingMode.Watcher,
                status: _limitedReason is null ? VolumeStatus.Tracking : VolumeStatus.Limited,
                detail: _limitedReason ?? (Info.IsNtfs ? null : "no_journal"), clearDetail: _limitedReason is null && Info.IsNtfs);
            Ready.Set();
            ProcessLoop();
            PersistSnapshot();
            RaiseExited(TrackerExit.Stopped, null);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or DirectoryNotFoundException && !Directory.Exists(Root))
        {
            RaiseExited(TrackerExit.VolumeGone, ex);
        }
        catch (Exception ex)
        {
            if (_stop) { RaiseExited(TrackerExit.Stopped, null); return; }
            Ctx.Log.Error($"{Info.MountPoint}: izleme hata ile durdu.", ex);
            RaiseExited(TrackerExit.Failed, ex);
        }
    }

    private void RunSnapshotComparison()
    {
        var before = Ctx.Maintenance.LoadSnapshot(Volume.Id);
        var after = new Dictionary<string, (long, long, bool)>(StringComparer.OrdinalIgnoreCase);
        var filter = Ctx.Settings().CreateFilter();
        foreach (var e in Ctx.Platform.EnumerateTree(Root, filter, CancellationToken.None))
        {
            if (_stop) return;
            after[e.RelativePath] = (e.Size, e.ModifiedUtc.ToFileTimeUtc(), e.IsDirectory);
            if (after.Count > MaxSnapshotEntries) break;
        }
        if (after.Count > MaxSnapshotEntries)
        {
            Ctx.Log.Warn($"{Info.MountPoint}: anlık görüntü için çok fazla öğe; karşılaştırma devre dışı.");
            return;
        }
        if (before.Count > 0)
        {
            var changes = SnapshotDiff.Compare(Volume.Id, before, after, Ctx.Clock());
            if (changes.Count > 0)
            {
                Ctx.Store.ApplyBatch(Volume.Id, changes);
                Ctx.Log.Info($"{Info.MountPoint}: çevrimdışı karşılaştırmada {changes.Count} değişiklik bulundu.");
            }
        }
        else
        {
            Ctx.Store.AddSystemEvent(Volume.Id, FileEventKind.TrackingStarted, Ctx.Clock(), "watcher");
        }
        _snapshot = after;
        PersistSnapshot();
    }

    private void PersistSnapshot()
    {
        if (_snapshot is null) return;
        try
        {
            Ctx.Maintenance.ReplaceSnapshot(Volume.Id, _snapshot.Select(kv => (kv.Key, kv.Value.Size, kv.Value.MTime, kv.Value.IsDir)));
        }
        catch (Exception ex) { Ctx.Log.Warn("Anlık görüntü kaydedilemedi.", ex); }
    }

    private void Enqueue(Raw raw)
    {
        _queue.Enqueue(raw);
        _signal.Set();
    }

    private void ProcessLoop()
    {
        var pendingDeletes = new List<PendingDelete>();
        var lastSnapshotSave = Ctx.Clock();
        var lastHeartbeat = Ctx.Clock();
        while (!_stop)
        {
            _signal.WaitOne(pendingDeletes.Count > 0 ? MovePairWindow : TimeSpan.FromMinutes(5));
            if (_stop) break;
            Thread.Sleep(Ctx.BatchDelay);
            var changes = new List<FileChange>();
            var filter = Ctx.Settings().CreateFilter();
            while (_queue.TryDequeue(out var raw))
                Handle(raw, changes, pendingDeletes, filter);

            var now = Ctx.Clock();
            foreach (var pd in pendingDeletes.Where(p => now - p.Time >= MovePairWindow).ToList())
            {
                changes.Add(pd.Change);
                pendingDeletes.Remove(pd);
            }
            if (changes.Count > 0)
            {
                Ctx.Store.ApplyBatch(Volume.Id, Enrich(changes));
                ApplyToSnapshot(changes);
            }
            if (now - lastHeartbeat > TimeSpan.FromMinutes(5))
            {
                lastHeartbeat = now;
                Ctx.Store.SetVolumeState(Volume.Id, lastSeen: now);
            }
            if (_snapshot is not null && now - lastSnapshotSave > TimeSpan.FromHours(1))
            {
                lastSnapshotSave = now;
                PersistSnapshot();
            }
        }
        // Flush unpaired deletes.
        if (pendingDeletes.Count > 0)
            Ctx.Store.ApplyBatch(Volume.Id, pendingDeletes.Select(p => p.Change).ToList());
        Ctx.Store.SetVolumeState(Volume.Id, lastSeen: Ctx.Clock());
    }

    private void Handle(Raw raw, List<FileChange> changes, List<PendingDelete> pendingDeletes, PathFilter filter)
    {
        if (raw.Kind == RawKind.Overflow)
        {
            Ctx.Store.AddGap(Volume.Id, raw.Time.AddSeconds(-1), raw.Time, "watcher_overflow", raw.OldFullPath);
            return;
        }
        var rel = PlatformBase.ToRelative(Root, raw.FullPath);
        var oldRel = raw.OldFullPath is null ? null : PlatformBase.ToRelative(Root, raw.OldFullPath);

        if (PathUtil.IsInRecycleBin(rel))
        {
            if (raw.Kind is RawKind.Created or RawKind.Renamed) HandleRecycleBinItem(raw, rel, changes, pendingDeletes, filter);
            return;
        }

        switch (raw.Kind)
        {
            case RawKind.Created:
            {
                var st = Ctx.Platform.Stat(raw.FullPath);
                var isDir = st?.IsDirectory ?? false;
                if (filter.IsExcluded(Info.MountPoint, rel, isDir)) return;
                // Delete + create with the same name shortly after → move.
                var name = PathUtil.GetName(rel);
                var match = pendingDeletes.FirstOrDefault(p => PathUtil.GetName(p.Change.OldPath!).Equals(name, StringComparison.Ordinal)
                                                               && p.Change.IsDirectory == isDir);
                if (match is not null)
                {
                    pendingDeletes.Remove(match);
                    changes.Add(new FileChange
                    {
                        VolumeId = Volume.Id, Kind = FileEventKind.Moved, OldPath = match.Change.OldPath, NewPath = rel, IsDirectory = isDir,
                        FileRef = st?.FileId ?? 0, Size = st?.Size, TimeUtc = raw.Time, Source = EventSource.FileSystemWatcher, Confidence = Confidence.Medium,
                    });
                    return;
                }
                changes.Add(new FileChange
                {
                    VolumeId = Volume.Id, Kind = FileEventKind.Created, NewPath = rel, IsDirectory = isDir, FileRef = st?.FileId ?? 0,
                    Size = isDir ? null : st?.Size, TimeUtc = raw.Time, Source = EventSource.FileSystemWatcher, Confidence = Confidence.High,
                });
                return;
            }
            case RawKind.Deleted:
            {
                var isDir = _snapshot is not null && _snapshot.TryGetValue(rel, out var s) && s.IsDir;
                if (filter.IsExcluded(Info.MountPoint, rel, isDir)) return;
                pendingDeletes.Add(new PendingDelete(new FileChange
                {
                    VolumeId = Volume.Id, Kind = FileEventKind.Deleted, OldPath = rel, IsDirectory = isDir, TimeUtc = raw.Time,
                    Source = EventSource.FileSystemWatcher, Confidence = Confidence.High,
                }, raw.Time));
                return;
            }
            case RawKind.Changed:
            {
                var st = Ctx.Platform.Stat(raw.FullPath);
                if (st is null || st.Value.IsDirectory) return;
                if (filter.IsExcluded(Info.MountPoint, rel)) return;
                changes.Add(new FileChange
                {
                    VolumeId = Volume.Id, Kind = FileEventKind.Modified, NewPath = rel, Size = st.Value.Size, FileRef = st.Value.FileId,
                    TimeUtc = raw.Time, Source = EventSource.FileSystemWatcher, Confidence = Confidence.High,
                });
                return;
            }
            case RawKind.Renamed:
            {
                var st = Ctx.Platform.Stat(raw.FullPath);
                var isDir = st?.IsDirectory ?? false;
                if (oldRel is null) return;
                if (filter.IsExcluded(Info.MountPoint, rel, isDir) && filter.IsExcluded(Info.MountPoint, oldRel, isDir)) return;
                var sameParent = PathUtil.GetParent(rel).Equals(PathUtil.GetParent(oldRel), PathUtil.Comparison);
                changes.Add(new FileChange
                {
                    VolumeId = Volume.Id, Kind = sameParent ? FileEventKind.Renamed : FileEventKind.RenamedAndMoved, OldPath = oldRel, NewPath = rel,
                    IsDirectory = isDir, FileRef = st?.FileId ?? 0, Size = isDir ? null : st?.Size, TimeUtc = raw.Time,
                    Source = EventSource.FileSystemWatcher, Confidence = Confidence.High,
                });
                return;
            }
        }
    }

    /// <summary>
    /// Explorer moves deleted items to "$Recycle.Bin\SID\$Rxxxx" and writes "$Ixxxx" with the original path.
    /// FileSystemWatcher only sees a delete + create; reading the $I file tells us what was recycled.
    /// </summary>
    private void HandleRecycleBinItem(Raw raw, string rel, List<FileChange> changes, List<PendingDelete> pendingDeletes, PathFilter filter)
    {
        var name = PathUtil.GetName(rel);
        if (!name.StartsWith("$I", StringComparison.Ordinal)) return;
        RecycleBinInfo? info = null;
        for (var attempt = 0; attempt < 5 && info is null; attempt++)
        {
            try { info = RecycleBinInfoParser.Parse(File.ReadAllBytes(raw.FullPath)); }
            catch (IOException) { Thread.Sleep(100); }
            catch (Exception) { return; }
        }
        if (info is null) return;
        var (root, origRel) = PathUtil.SplitRoot(info.OriginalPath);
        if (root is null || !root.Equals(Info.MountPoint, PathUtil.Comparison)) return;
        if (filter.IsExcluded(Info.MountPoint, origRel)) return;
        var pd = pendingDeletes.FirstOrDefault(p => p.Change.OldPath!.Equals(origRel, PathUtil.Comparison));
        if (pd is not null) pendingDeletes.Remove(pd);
        var recyclePath = PathUtil.Combine(PathUtil.GetParent(rel), "$R" + name[2..]);
        var st = Ctx.Platform.Stat(PathUtil.Combine(Root, recyclePath));
        changes.Add(new FileChange
        {
            VolumeId = Volume.Id, Kind = FileEventKind.Recycled, OldPath = origRel, NewPath = recyclePath,
            IsDirectory = st?.IsDirectory ?? pd?.Change.IsDirectory ?? false, Size = info.OriginalSize, FileRef = st?.FileId ?? 0,
            TimeUtc = info.DeletedUtc == DateTime.MinValue ? raw.Time : info.DeletedUtc, Source = EventSource.RecycleBin, Confidence = Confidence.High,
        });
    }

    private void ApplyToSnapshot(List<FileChange> changes)
    {
        if (_snapshot is null) return;
        foreach (var c in changes)
        {
            switch (c.Kind)
            {
                case FileEventKind.Created or FileEventKind.Modified when c.NewPath is not null:
                    _snapshot[c.NewPath] = (c.Size ?? 0, Ctx.Platform.Stat(PathUtil.Combine(Root, c.NewPath))?.ModifiedUtc.ToFileTimeUtc() ?? 0, c.IsDirectory);
                    break;
                case FileEventKind.Deleted or FileEventKind.Recycled when c.OldPath is not null:
                    RemoveSubtree(c.OldPath);
                    break;
                case FileEventKind.Renamed or FileEventKind.Moved or FileEventKind.RenamedAndMoved when c.OldPath is not null && c.NewPath is not null:
                    foreach (var key in _snapshot.Keys.Where(k => PathUtil.IsUnder(k, c.OldPath)).ToList())
                    {
                        var v = _snapshot[key];
                        _snapshot.Remove(key);
                        _snapshot[PathUtil.ReplacePrefix(key, c.OldPath, c.NewPath)] = v;
                    }
                    break;
            }
        }
    }

    private void RemoveSubtree(string path)
    {
        foreach (var key in _snapshot!.Keys.Where(k => PathUtil.IsUnder(k, path)).ToList()) _snapshot.Remove(key);
    }
}
