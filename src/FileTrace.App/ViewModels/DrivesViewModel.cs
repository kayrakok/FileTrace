using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileTrace.App.Localization;
using FileTrace.App.Services;
using FileTrace.Core.Model;
using FileTrace.Data;
using FileTrace.Engine;

namespace FileTrace.App.ViewModels;

public sealed partial class DriveItem : ObservableObject
{
    public DriveItem(VolumeRecord v, int gapCount)
    {
        Volume = v;
        Name = v.DisplayName;
        FileSystem = v.FileSystem;
        Glyph = v.DriveKind == DriveKind.Removable ? "" : "";
        KindText = Loc.T("DriveKind." + v.DriveKind);
        Capacity = v.TotalSize > 0 ? Loc.F("Drives.Capacity", Format.Size(v.TotalSize - v.FreeSpace), Format.Size(v.TotalSize)) : "";
        UsedFraction = v.TotalSize > 0 ? (double)(v.TotalSize - v.FreeSpace) / v.TotalSize : 0;
        StatusText = Format.VolumeStatus(v.Status);
        StatusTone = Format.VolumeTone(v);
        ModeText = v.TrackingMode switch
        {
            TrackingMode.UsnJournal => Loc.T("Drives.ModeUsn"),
            TrackingMode.Watcher => Loc.T("Drives.ModeWatcher"),
            _ => Loc.T("Drives.ModeNone"),
        };
        DetailText = Format.StatusDetail(v.StatusDetail);
        JournalText = v.JournalMaxSize is long max
            ? Loc.F("Drives.Journal", Format.Size(max), v.JournalOldestTime is null ? "—" : Format.Date(v.JournalOldestTime))
            : (v.FileSystem.Equals("NTFS", StringComparison.OrdinalIgnoreCase) ? Loc.T("Drives.JournalUnknown") : Loc.T("Drives.NoJournalFs"));
        LastSeen = Format.Date(v.LastSeen);
        LastEvent = Format.Date(v.LastEventTime);
        GapText = gapCount == 0 ? Loc.T("Drives.NoGaps") : Loc.F("Drives.Gaps", gapCount);
        GapTone = gapCount == 0 ? "success" : "warning";
        _trackingEnabled = v.TrackingEnabled;
        CanCreateJournal = v.IsConnected && v.StatusDetail == "journal_inactive";
        Identity = $"{v.FileSystem} · {v.SerialNumber:X4}-{v.SerialNumber:X8}"[..];
    }

    public VolumeRecord Volume { get; }
    public string Name { get; }
    public string FileSystem { get; }
    public string Glyph { get; }
    public string KindText { get; }
    public string Capacity { get; }
    public double UsedFraction { get; }
    public string StatusText { get; }
    public string StatusTone { get; }
    public string ModeText { get; }
    public string DetailText { get; }
    public bool HasDetail => DetailText.Length > 0;
    public string JournalText { get; }
    public string LastSeen { get; }
    public string LastEvent { get; }
    public string GapText { get; }
    public string GapTone { get; }
    public bool CanCreateJournal { get; }
    public bool IsConnected => Volume.IsConnected;
    public string Identity { get; }
    [ObservableProperty] private bool _trackingEnabled;
}

public sealed partial class DrivesViewModel(AppEnvironment env, VolumeCache volumes) : PageViewModel
{
    public override string Key => "Drives";

    public ObservableCollection<DriveItem> Connected { get; } = new();
    public ObservableCollection<DriveItem> Offline { get; } = new();
    [ObservableProperty] private bool _hasOffline;
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _isEmpty;

    public override Task OnNavigatedToAsync(object? parameter) => RefreshAsync();

    public override Task RefreshAsync() => RunBusy(async () =>
    {
        var (list, gaps) = await Task.Run(() => (VolumeCache.WithLiveState(env.Queries.GetVolumes()), env.Queries.GetGaps(limit: 5000)));
        volumes.Reload();
        Connected.Clear();
        Offline.Clear();
        foreach (var v in list)
        {
            var item = new DriveItem(v, gaps.Count(g => g.VolumeId == v.Id));
            item.PropertyChanged += async (_, e) =>
            {
                if (e.PropertyName == nameof(DriveItem.TrackingEnabled)) await SetTracking(item);
            };
            (v.IsConnected ? Connected : Offline).Add(item);
        }
        HasOffline = Offline.Count > 0;
        IsEmpty = Connected.Count == 0 && Offline.Count == 0;
    });

    private async Task SetTracking(DriveItem item)
    {
        await Task.Run(() =>
        {
            using var store = new TraceStore(env.Database);
            store.SetVolumeTrackingEnabled(item.Volume.Id, item.TrackingEnabled);
        });
        var r = await env.SendCommandAsync(EngineCommands.Reconcile, timeoutSeconds: 20);
        Message = r is null && env.Mode != HostMode.ReadOnly ? Loc.T("Drives.EngineNoAnswer") : Loc.T("Drives.Saved");
        await RefreshAsync();
    }

    [RelayCommand]
    private Task Rescan(DriveItem? item) => item is null ? Task.CompletedTask : RunBusy(async () =>
    {
        if (!Dialogs.Confirm(Loc.T("Drives.RescanTitle"), Loc.T("Drives.RescanText"), Loc.T("Drives.Rescan"))) return;
        var r = await env.SendCommandAsync(EngineCommands.Rescan, item.Volume.Id.ToString());
        Message = r is "ok" ? Loc.T("Drives.RescanStarted") : Loc.F("Common.ErrorDetail", r ?? Loc.T("Drives.EngineNoAnswer"));
        await Task.Delay(500);
        await RefreshAsync();
    });

    [RelayCommand]
    private Task CreateJournal(DriveItem? item) => item is null ? Task.CompletedTask : RunBusy(async () =>
    {
        if (!Dialogs.Confirm(Loc.T("Drives.CreateJournalTitle"), Loc.T("Drives.CreateJournalText"), Loc.T("Drives.CreateJournal"))) return;
        var r = await env.SendCommandAsync(EngineCommands.CreateJournal, item.Volume.Id.ToString());
        Message = r is "ok" ? Loc.T("Drives.JournalCreated") : Loc.F("Common.ErrorDetail", r ?? Loc.T("Drives.EngineNoAnswer"));
        await RefreshAsync();
    });

    [RelayCommand]
    private void Open(DriveItem? item)
    {
        if (item?.Volume.MountPoint is string m && item.IsConnected) Shell.OpenFolder(m);
    }
}
