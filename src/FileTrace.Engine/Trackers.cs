using FileTrace.Core;
using FileTrace.Core.Logging;
using FileTrace.Core.Model;
using FileTrace.Core.Settings;
using FileTrace.Data;

namespace FileTrace.Engine;

/// <summary>Shared context for trackers.</summary>
public sealed class TrackerContext
{
    public required IPlatform Platform { get; init; }
    public required TraceStore Store { get; init; }
    public required TraceMaintenance Maintenance { get; init; }
    public required ILog Log { get; init; }
    public required Func<EngineSettings> Settings { get; init; }
    public required Action<long, string, string?> HashRequest { get; init; } // volumeId, fullPath, relPath
    public Func<DateTime> Clock { get; init; } = () => DateTime.UtcNow;
    public TimeSpan BatchDelay { get; init; } = TimeSpan.FromMilliseconds(400);
}

public enum TrackerExit { Stopped, Unauthorized, NotSupported, VolumeGone, Failed }

public abstract class VolumeTracker : IDisposable
{
    protected VolumeTracker(TrackerContext ctx, VolumeRecord volume, VolumeInfo info)
    {
        Ctx = ctx;
        Volume = volume;
        Info = info;
    }

    protected TrackerContext Ctx { get; }
    public VolumeRecord Volume { get; }
    public VolumeInfo Info { get; }
    public abstract TrackingMode Mode { get; }
    public string Root => Info.MountPoint!;

    /// <summary>Raised from the tracker thread when it stops on its own (error, unauthorized, volume gone).</summary>
    public event Action<VolumeTracker, TrackerExit, Exception?>? Exited;

    protected void RaiseExited(TrackerExit exit, Exception? ex) => Exited?.Invoke(this, exit, ex);

    public abstract void Start();
    public abstract void Stop();
    public void Dispose() => Stop();

    /// <summary>Adds sizes (and file ids) to changes by inspecting the item on disk when it still exists.</summary>
    protected List<FileChange> Enrich(List<FileChange> changes)
    {
        for (var i = 0; i < changes.Count; i++)
        {
            var c = changes[i];
            if (c.IsDirectory || c.Size is not null || c.NewPath is null) continue;
            if (c.Kind is not (FileEventKind.Created or FileEventKind.Modified or FileEventKind.Renamed or FileEventKind.Moved
                or FileEventKind.RenamedAndMoved or FileEventKind.Restored)) continue;
            var st = Ctx.Platform.Stat(PathUtil.Combine(Root, c.NewPath));
            if (st is { IsDirectory: false } s)
            {
                changes[i] = c with { Size = s.Size, FileRef = c.FileRef != 0 ? c.FileRef : s.FileId };
                if (Ctx.Settings().HashEnabled && c.Kind is FileEventKind.Created or FileEventKind.Modified &&
                    s.Size <= Ctx.Settings().HashMaxSizeMb * 1024L * 1024L)
                    Ctx.HashRequest(Volume.Id, PathUtil.Combine(Root, c.NewPath), c.NewPath);
            }
        }
        return changes;
    }
}
