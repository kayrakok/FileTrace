using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileTrace.App.Localization;
using FileTrace.App.Services;
using FileTrace.Core.Model;
using FileTrace.Data;

namespace FileTrace.App.ViewModels;

public sealed partial class TimelineViewModel(AppEnvironment env, VolumeCache volumes, Lazy<MainViewModel> main) : PageViewModel
{
    public override string Key => "Timeline";
    private const int PageSize = 200;
    private EventQuery? _last;

    [ObservableProperty] private string _text = "";
    [ObservableProperty] private Option<int>? _kindFilter;
    [ObservableProperty] private Option<long?>? _volume;
    [ObservableProperty] private Option<int>? _datePreset;
    [ObservableProperty] private string _fromText = "";
    [ObservableProperty] private string _toText = "";
    [ObservableProperty] private long? _fileId;
    [ObservableProperty] private string _fileTitle = "";
    [ObservableProperty] private bool _canLoadMore;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private bool _autoRefresh;

    public bool HasFile => FileId is not null;
    public bool IsCustomDate => DatePreset?.Value == -1;
    partial void OnFileIdChanged(long? value) => OnPropertyChanged(nameof(HasFile));
    partial void OnDatePresetChanged(Option<int>? value) => OnPropertyChanged(nameof(IsCustomDate));

    public ObservableCollection<EventItem> Items { get; } = new();
    public ObservableCollection<Option<int>> Kinds { get; } = new();
    public ObservableCollection<Option<long?>> Volumes { get; } = new();
    public ObservableCollection<Option<int>> DatePresets { get; } = new();

    private static readonly Dictionary<int, FileEventKind[]> KindGroups = new()
    {
        [1] = [FileEventKind.Created],
        [2] = [FileEventKind.Deleted],
        [3] = [FileEventKind.Renamed, FileEventKind.RenamedAndMoved],
        [4] = [FileEventKind.Moved, FileEventKind.RenamedAndMoved, FileEventKind.ParentMoved, FileEventKind.MovedToOtherVolume],
        [5] = [FileEventKind.Modified],
        [6] = [FileEventKind.Recycled, FileEventKind.Restored],
        [7] = [FileEventKind.VolumeConnected, FileEventKind.VolumeDisconnected, FileEventKind.TrackingGap, FileEventKind.TrackingStarted],
    };

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        BuildOptions();
        if (parameter is long id)
        {
            FileId = id;
            var f = await Task.Run(() => env.Queries.GetFile(id));
            FileTitle = f?.Name ?? "";
        }
        await Load();
    }

    public override Task RefreshAsync()
    {
        BuildOptions();
        return Load();
    }

    private void BuildOptions()
    {
        var k = KindFilter?.Value ?? 0;
        var v = Volume?.Value;
        var d = DatePreset?.Value ?? 0;
        Kinds.Clear();
        for (var i = 0; i <= 7; i++) Kinds.Add(new Option<int>(i, Loc.T($"Timeline.Kind{i}")));
        KindFilter = Kinds[k];
        Volumes.Clear();
        Volumes.Add(new Option<long?>(null, Loc.T("Find.AllDrives")));
        foreach (var vol in volumes.All()) Volumes.Add(new Option<long?>(vol.Id, vol.DisplayName));
        Volume = Volumes.FirstOrDefault(o => o.Value == v) ?? Volumes[0];
        DatePresets.Clear();
        foreach (var o in ViewModels.DatePresets.Create()) DatePresets.Add(o);
        DatePreset = DatePresets.FirstOrDefault(o => o.Value == d) ?? DatePresets[0];
    }

    [RelayCommand]
    public Task Load() => RunBusy(async () =>
    {
        var (from, to) = ViewModels.DatePresets.Resolve(DatePreset?.Value ?? 0, FromText, ToText);
        _last = new EventQuery
        {
            FileId = FileId,
            VolumeId = Volume?.Value,
            Text = Text,
            Kinds = KindFilter is { Value: > 0 } kf ? KindGroups[kf.Value] : null,
            From = from,
            To = to,
            Limit = PageSize,
        };
        var list = await Task.Run(() => env.Queries.GetEvents(_last));
        Items.Clear();
        foreach (var e in list) Items.Add(new EventItem(e, volumes));
        CanLoadMore = list.Count == PageSize;
        IsEmpty = Items.Count == 0;
    });

    [RelayCommand]
    private Task LoadMore() => RunBusy(async () =>
    {
        if (_last is null) return;
        _last = _last with { Offset = Items.Count };
        var list = await Task.Run(() => env.Queries.GetEvents(_last));
        foreach (var e in list) Items.Add(new EventItem(e, volumes));
        CanLoadMore = list.Count == PageSize;
    });

    [RelayCommand]
    private Task ClearFile()
    {
        FileId = null;
        FileTitle = "";
        return Load();
    }

    [RelayCommand]
    private Task OpenFile(EventItem? item) =>
        item?.Record.FileId is long id ? main.Value.NavigateTo("Find", id) : Task.CompletedTask;

    [RelayCommand]
    private void ShowInExplorer(EventItem? item)
    {
        var p = item?.NewPath ?? item?.OldPath;
        if (p is not null) Shell.ShowInExplorer(p);
    }

    [RelayCommand]
    private void CopyPath(EventItem? item)
    {
        var p = item?.NewPath ?? item?.OldPath;
        if (p is not null) Shell.CopyText(p);
    }
}
