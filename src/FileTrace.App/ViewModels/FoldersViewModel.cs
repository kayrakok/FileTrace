using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileTrace.App.Localization;
using FileTrace.App.Services;
using FileTrace.Core;
using FileTrace.Data;

namespace FileTrace.App.ViewModels;

public sealed partial class FoldersViewModel(AppEnvironment env, VolumeCache volumes, Lazy<MainViewModel> main) : PageViewModel
{
    public override string Key => "Folders";
    private const int PageSize = 200;
    private EventQuery? _last;

    [ObservableProperty] private string _folderPath = "";
    [ObservableProperty] private bool _includeSubfolders = true;
    [ObservableProperty] private bool _hasResult;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private bool _canLoadMore;
    [ObservableProperty] private string _folderState = "";
    [ObservableProperty] private string _folderStateTone = "muted";
    [ObservableProperty] private string _summary = "";

    public ObservableCollection<EventItem> Items { get; } = new();
    public ObservableCollection<FileDetail.LocationEntry> FolderLocations { get; } = new();
    public bool HasFolderLocations => FolderLocations.Count > 0;

    public override Task OnNavigatedToAsync(object? parameter)
    {
        if (parameter is string p && p.Length > 0)
        {
            FolderPath = p;
            return Show();
        }
        return HasResult ? Show() : Task.CompletedTask;
    }

    public override Task RefreshAsync() => HasResult ? Show() : Task.CompletedTask;

    [RelayCommand]
    private void Browse()
    {
        var picked = Shell.PickFolder(Loc.T("Folders.PickTitle"), Directory.Exists(FolderPath) ? FolderPath : null);
        if (picked is not null)
        {
            FolderPath = picked;
            _ = Show();
        }
    }

    [RelayCommand]
    public Task Show() => RunBusy(async () =>
    {
        var (root, rel) = PathUtil.SplitRoot(FolderPath);
        if (root is null) throw new InvalidOperationException(Loc.T("Folders.NeedDrive"));
        var vol = volumes.All().FirstOrDefault(v => string.Equals(v.MountPoint, root, StringComparison.OrdinalIgnoreCase))
                  ?? throw new InvalidOperationException(Loc.F("Folders.UnknownDrive", root));
        var (events, records) = await Task.Run(() =>
        {
            _last = new EventQuery { VolumeId = vol.Id, Folder = rel, IncludeSubfolders = IncludeSubfolders, Limit = PageSize };
            return (env.Queries.GetEvents(_last), rel.Length == 0 ? [] : env.Queries.FindByHistoricalPath(vol.Id, rel, directoriesOnly: true));
        });
        Items.Clear();
        foreach (var e in events) Items.Add(new EventItem(e, volumes));
        CanLoadMore = events.Count == PageSize;
        IsEmpty = Items.Count == 0;
        HasResult = true;

        FolderLocations.Clear();
        var exists = Directory.Exists(FolderPath);
        var record = records.FirstOrDefault();
        if (record is not null)
        {
            var history = await Task.Run(() => env.Queries.GetNameHistory(record.Id));
            foreach (var h in history.AsEnumerable().Reverse())
                FolderLocations.Add(new FileDetail.LocationEntry(volumes.Display(record.VolumeId, h.RelativePath),
                    h.To is null ? Loc.F("Detail.Since", Format.Date(h.From)) : $"{Format.Date(h.From)} → {Format.Date(h.To)}", h.To is null));
        }
        OnPropertyChanged(nameof(HasFolderLocations));
        if (exists) { FolderState = Loc.T("Folders.Exists"); FolderStateTone = "success"; }
        else if (record is not null && !string.Equals(record.RelativePath, rel, StringComparison.OrdinalIgnoreCase))
        {
            FolderState = Loc.F("Folders.MovedTo", volumes.Display(record.VolumeId, record.RelativePath));
            FolderStateTone = "accent";
        }
        else { FolderState = Loc.T("Folders.Missing"); FolderStateTone = "warning"; }
        Summary = Loc.F("Folders.Summary", Items.Count + (CanLoadMore ? "+" : ""));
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
    private Task OpenFile(EventItem? item) =>
        item?.Record.FileId is long id ? main.Value.NavigateTo("Find", id) : Task.CompletedTask;

    [RelayCommand]
    private void OpenInExplorer()
    {
        if (Directory.Exists(FolderPath)) Shell.OpenFolder(FolderPath);
    }
}
