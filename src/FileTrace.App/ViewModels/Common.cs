using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FileTrace.App.Localization;
using FileTrace.App.Services;
using FileTrace.Core;
using FileTrace.Core.Model;

namespace FileTrace.App.ViewModels;

public abstract partial class PageViewModel : ObservableObject
{
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string? _error;

    public abstract string Key { get; }
    public virtual Task OnNavigatedToAsync(object? parameter) => Task.CompletedTask;
    public virtual Task RefreshAsync() => Task.CompletedTask;
    public virtual void OnNavigatedFrom() { }

    protected async Task RunBusy(Func<Task> action)
    {
        IsBusy = true;
        Error = null;
        try { await action(); }
        catch (Exception ex) { Error = Loc.F("Common.ErrorDetail", ex.Message); }
        finally { IsBusy = false; }
    }
}

/// <summary>Caches volume records for path display.</summary>
public sealed class VolumeCache(AppEnvironment env)
{
    private Dictionary<long, VolumeRecord> _volumes = new();
    private DateTime _loaded = DateTime.MinValue;

    public VolumeRecord? Get(long? id)
    {
        if (id is null) return null;
        if (!_volumes.ContainsKey(id.Value) || DateTime.UtcNow - _loaded > TimeSpan.FromSeconds(10)) Reload();
        return _volumes.GetValueOrDefault(id.Value);
    }

    public IReadOnlyList<VolumeRecord> All()
    {
        Reload();
        return _volumes.Values.OrderBy(v => v.MountPoint ?? "~").ToList();
    }

    /// <summary>
    /// Corrects the stored connection state with what Windows reports right now. The database only knows what the
    /// engine last saw; when the engine is not running a drive can be attached (or removed) without it noticing.
    /// </summary>
    public static List<VolumeRecord> WithLiveState(IEnumerable<VolumeRecord> stored)
    {
        Dictionary<string, VolumeInfo> live;
        try { live = new FileTrace.Platform.Windows.WindowsPlatform().GetVolumes().ToDictionary(v => v.VolumeKey, StringComparer.OrdinalIgnoreCase); }
        catch { return stored.ToList(); }
        return stored.Select(v =>
        {
            if (live.TryGetValue(v.VolumeKey, out var info))
                return v.IsConnected
                    ? v with { MountPoint = info.MountPoint ?? v.MountPoint }
                    : v with { IsConnected = true, MountPoint = info.MountPoint ?? v.MountPoint, Status = VolumeStatus.Unknown, StatusDetail = "engine_offline" };
            return v.IsConnected ? v with { IsConnected = false, Status = VolumeStatus.Disconnected, StatusDetail = null } : v;
        }).ToList();
    }

    public void Reload()
    {
        try
        {
            _volumes = WithLiveState(env.Queries.GetVolumes()).ToDictionary(v => v.Id);
            _loaded = DateTime.UtcNow;
        }
        catch { }
    }

    public string Display(long? volumeId, string? relPath)
    {
        if (relPath is null) return "";
        var v = Get(volumeId);
        return v is null ? relPath : v.ToDisplayPath(relPath);
    }
}

public sealed class EventItem
{
    public EventItem(FileEventRecord e, VolumeCache volumes)
    {
        Record = e;
        Time = Format.Date(e.Time);
        Relative = Format.Relative(e.Time);
        Title = Format.EventKind(e.Kind);
        Description = Format.Describe(e);
        Glyph = Format.Glyph(e.Kind);
        Tone = Format.Tone(e.Kind);
        var v = volumes.Get(e.VolumeId);
        VolumeName = v?.DisplayName ?? "";
        long? targetVolume = null;
        if (e.Kind == FileEventKind.MovedToOtherVolume && e.Detail?.StartsWith("target-volume:") == true &&
            long.TryParse(e.Detail.Split(';')[0]["target-volume:".Length..], out var tv)) targetVolume = tv;
        OldPath = e.OldPath is null ? null : volumes.Display(e.VolumeId, e.OldPath);
        NewPath = e.NewPath is null ? null : volumes.Display(targetVolume ?? e.VolumeId, e.NewPath);
        if (e.Kind == FileEventKind.Recycled) NewPath = Loc.T("Common.RecycleBin");
        SourceText = Format.Source(e.Source);
        ConfidenceText = Format.Confidence(e.Confidence);
        ConfidenceTone = Format.ConfidenceTone(e.Confidence);
        IsFileEvent = e.FileId is not null;
    }

    public FileEventRecord Record { get; }
    public string Time { get; }
    public string Relative { get; }
    public string Title { get; }
    public string Description { get; }
    public string Glyph { get; }
    public string Tone { get; }
    public string VolumeName { get; }
    public string? OldPath { get; }
    public string? NewPath { get; }
    public bool HasOldPath => !string.IsNullOrEmpty(OldPath);
    public bool HasNewPath => !string.IsNullOrEmpty(NewPath);
    public bool HasBothPaths => HasOldPath && HasNewPath;
    public string SourceText { get; }
    public string ConfidenceText { get; }
    public string ConfidenceTone { get; }
    public bool IsFileEvent { get; }
}

public sealed class FileItem
{
    public FileItem(TrackedFile f, VolumeCache volumes)
    {
        File = f;
        Name = f.Name;
        Location = volumes.Display(f.VolumeId, PathUtil.GetParent(f.RelativePath));
        FullPath = volumes.Display(f.VolumeId, f.RelativePath);
        StateText = Format.State(f.State);
        StateTone = Format.StateTone(f.State);
        LastSeen = Format.Date(f.LastSeen);
        Size = f.IsDirectory ? Loc.T("Common.Folder") : Format.Size(f.Size);
        Glyph = Format.FileGlyph(f.IsDirectory, f.Extension);
        ConfidenceText = Format.Confidence(f.Confidence);
        ConfidenceTone = Format.ConfidenceTone(f.Confidence);
        DeletedAt = Format.Date(f.DeletedAt);
        DriveName = volumes.Get(f.VolumeId)?.DisplayName ?? "";
    }

    public TrackedFile File { get; }
    public string Name { get; }
    public string Location { get; }
    public string FullPath { get; }
    public string StateText { get; }
    public string StateTone { get; }
    public string LastSeen { get; }
    public string DeletedAt { get; }
    public string Size { get; }
    public string Glyph { get; }
    public string ConfidenceText { get; }
    public string ConfidenceTone { get; }
    public string DriveName { get; }
}

public sealed record Option<T>(T Value, string Text)
{
    public override string ToString() => Text;
}

public static class DatePresets
{
    public static ObservableCollection<Option<int>> Create() =>
    [
        new(0, Loc.T("Date.Any")),
        new(1, Loc.T("Date.Last24h")),
        new(7, Loc.T("Date.Last7d")),
        new(30, Loc.T("Date.Last30d")),
        new(365, Loc.T("Date.LastYear")),
        new(-1, Loc.T("Date.Custom")),
    ];

    public static (DateTime? From, DateTime? To) Resolve(int preset, string? fromText, string? toText)
    {
        if (preset > 0) return (DateTime.UtcNow.AddDays(-preset), null);
        if (preset == -1)
        {
            DateTime? Parse(string? s, bool end)
            {
                if (string.IsNullOrWhiteSpace(s)) return null;
                if (DateTime.TryParse(s, Loc.Instance.Culture, System.Globalization.DateTimeStyles.AssumeLocal, out var d))
                    return (end && d.TimeOfDay == TimeSpan.Zero ? d.AddDays(1).AddTicks(-1) : d).ToUniversalTime();
                throw new FormatException(Loc.F("Date.Invalid", s));
            }
            return (Parse(fromText, false), Parse(toText, true));
        }
        return (null, null);
    }
}
