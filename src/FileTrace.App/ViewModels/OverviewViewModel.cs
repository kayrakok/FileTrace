using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileTrace.App.Localization;
using FileTrace.App.Services;
using FileTrace.Data;

namespace FileTrace.App.ViewModels;

public sealed partial class OverviewViewModel(AppEnvironment env, VolumeCache volumes, Lazy<MainViewModel> main) : PageViewModel
{
    public override string Key => "Overview";

    [ObservableProperty] private string _trackedVolumes = "—";
    [ObservableProperty] private string _trackedVolumesDetail = "";
    [ObservableProperty] private string _trackedFiles = "—";
    [ObservableProperty] private string _events24h = "—";
    [ObservableProperty] private string _deleted30d = "—";
    [ObservableProperty] private string _gapText = "";
    [ObservableProperty] private bool _hasGaps;
    [ObservableProperty] private bool _isFirstRun;
    [ObservableProperty] private bool _hasRecent;
    [ObservableProperty] private string _quickSearch = "";

    public ObservableCollection<EventItem> Recent { get; } = new();
    public ObservableCollection<DriveSummary> Drives { get; } = new();

    public sealed record DriveSummary(string Name, string Detail, string StatusText, string Tone, string Glyph);

    public override Task OnNavigatedToAsync(object? parameter) => RefreshAsync();

    public override Task RefreshAsync() => RunBusy(async () =>
    {
        var (stats, recent, gaps) = await Task.Run(() =>
        {
            var q = env.Queries;
            return (q.GetOverview(), q.GetEvents(new EventQuery { Limit = 30, Kinds = Enum.GetValues<Core.Model.FileEventKind>().Where(k => (int)k < 20).ToList() }), q.GetGaps(limit: 5));
        });
        volumes.Reload();
        var all = volumes.All();
        TrackedVolumes = $"{all.Count(v => v.TrackingEnabled)}";
        TrackedVolumesDetail = Loc.F("Overview.VolumesDetail", all.Count(v => v.IsConnected));
        TrackedFiles = Format.Number(stats.TrackedFiles);
        Events24h = Format.Number(stats.EventsLast24h);
        Deleted30d = Format.Number(stats.DeletedLast30d);
        IsFirstRun = stats.Events == 0 || stats.TrackedFiles == 0;
        Recent.Clear();
        foreach (var e in recent) Recent.Add(new EventItem(e, volumes));
        HasRecent = Recent.Count > 0;
        HasGaps = stats.Gaps > 0;
        GapText = gaps.Count > 0
            ? Loc.F("Overview.GapText", stats.Gaps, Format.Date(gaps[0].Start), Format.Date(gaps[0].End), Format.GapReason(gaps[0].Reason))
            : "";
        Drives.Clear();
        foreach (var v in volumes.All().Where(v => v.IsConnected))
            Drives.Add(new DriveSummary(v.DisplayName, $"{v.FileSystem} · {Format.Mode(v.TrackingMode)}", Format.VolumeStatus(v.Status), Format.VolumeTone(v),
                v.DriveKind == Core.Model.DriveKind.Removable ? "" : ""));
    });

    [RelayCommand]
    private Task Search() => main.Value.NavigateTo("Find", QuickSearch);

    [RelayCommand]
    private Task Go(string key) => main.Value.NavigateTo(key, null);

    [RelayCommand]
    private Task OpenEvent(EventItem? item) =>
        item?.Record.FileId is long id ? main.Value.NavigateTo("Find", id) : Task.CompletedTask;
}
