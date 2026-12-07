using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileTrace.App.Localization;
using FileTrace.App.Services;
using FileTrace.Platform.Windows;

namespace FileTrace.App.ViewModels;

public sealed partial class DeletedViewModel(AppEnvironment env, VolumeCache volumes, Lazy<MainViewModel> main) : PageViewModel
{
    public override string Key => "Deleted";
    private const int PageSize = 200;

    [ObservableProperty] private bool _showRecycleBin = true;
    [ObservableProperty] private string _filter = "";
    [ObservableProperty] private bool _canLoadMore;
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private RecycleItem? _selectedRecycle;

    public ObservableCollection<RecycleItem> RecycleItems { get; } = new();
    public ObservableCollection<FileItem> History { get; } = new();

    public sealed class RecycleItem(RecycleBinItem item)
    {
        public RecycleBinItem Item { get; } = item;
        public string Name { get; } = System.IO.Path.GetFileName(item.Info.OriginalPath.TrimEnd('\\'));
        public string OriginalPath { get; } = item.Info.OriginalPath;
        public string Deleted { get; } = Format.Date(item.Info.DeletedUtc);
        public string Size { get; } = item.IsDirectory ? Loc.T("Common.Folder") : Format.Size(item.Info.OriginalSize);
        public string Glyph { get; } = Format.FileGlyph(item.IsDirectory, Core.PathUtil.GetExtension(item.Info.OriginalPath));
        public bool Recoverable { get; } = item.DataExists;
        public string StatusText { get; } = item.DataExists ? Loc.T("Deleted.Recoverable") : Loc.T("Deleted.ContentMissing");
        public string StatusTone { get; } = item.DataExists ? "success" : "danger";
    }

    partial void OnShowRecycleBinChanged(bool value) => _ = RefreshAsync();

    public override Task OnNavigatedToAsync(object? parameter)
    {
        if (parameter is "recycle") ShowRecycleBin = true;
        return RefreshAsync();
    }

    public override Task RefreshAsync() => RunBusy(async () =>
    {
        Message = "";
        if (ShowRecycleBin)
        {
            var items = await Task.Run(RecycleBinScanner.Scan);
            RecycleItems.Clear();
            foreach (var i in items.Where(i => Matches(i.Info.OriginalPath))) RecycleItems.Add(new RecycleItem(i));
            IsEmpty = RecycleItems.Count == 0;
            CanLoadMore = false;
        }
        else
        {
            var list = await Task.Run(() => env.Queries.GetDeletedFiles(0, PageSize, Filter));
            History.Clear();
            foreach (var f in list) History.Add(new FileItem(f, volumes));
            IsEmpty = History.Count == 0;
            CanLoadMore = list.Count == PageSize;
        }
    });

    private bool Matches(string path) => string.IsNullOrWhiteSpace(Filter) || path.Contains(Filter.Trim(), StringComparison.OrdinalIgnoreCase);

    [RelayCommand]
    private Task LoadMore() => RunBusy(async () =>
    {
        var list = await Task.Run(() => env.Queries.GetDeletedFiles(History.Count, PageSize, Filter));
        foreach (var f in list) History.Add(new FileItem(f, volumes));
        CanLoadMore = list.Count == PageSize;
    });

    [RelayCommand]
    private Task Apply() => RefreshAsync();

    [RelayCommand]
    private void Recover(RecycleItem? item)
    {
        item ??= SelectedRecycle;
        if (item is null) return;
        if (!item.Recoverable) { Message = Loc.T("Deleted.ContentMissing"); return; }
        var target = Shell.PickFolder(Loc.T("Deleted.PickTarget"));
        if (target is null) return;
        if (!Dialogs.Confirm(Loc.T("Deleted.ConfirmTitle"), Loc.F("Deleted.ConfirmText", item.Name, target), Loc.T("Deleted.RecoverCopy"))) return;
        try
        {
            var created = RecycleBinScanner.RecoverCopy(item.Item, target);
            Message = Loc.F("Deleted.Recovered", created);
            Shell.ShowInExplorer(created);
        }
        catch (Exception ex)
        {
            Error = Loc.F("Common.ErrorDetail", ex.Message);
        }
    }

    [RelayCommand]
    private void OpenRecycleBin() => Shell.OpenRecycleBin();

    [RelayCommand]
    private Task OpenHistory(FileItem? item) => item is null ? Task.CompletedTask : main.Value.NavigateTo("Find", item.File.Id);

    [RelayCommand]
    private Task FindOriginal(RecycleItem? item) => item is null ? Task.CompletedTask : main.Value.NavigateTo("Find", item.Name);
}
