using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileTrace.App.Localization;
using FileTrace.App.Services;
using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Data;

namespace FileTrace.App.ViewModels;

public sealed partial class FindViewModel(AppEnvironment env, VolumeCache volumes, Lazy<MainViewModel> main) : PageViewModel
{
    public override string Key => "Find";
    private const int PageSize = 100;
    private SearchQuery? _lastQuery;

    [ObservableProperty] private string _nameText = "";
    [ObservableProperty] private string _folderText = "";
    [ObservableProperty] private string _extension = "";
    [ObservableProperty] private string _minSizeMb = "";
    [ObservableProperty] private string _maxSizeMb = "";
    [ObservableProperty] private string _fromText = "";
    [ObservableProperty] private string _toText = "";
    [ObservableProperty] private Option<int>? _datePreset;
    [ObservableProperty] private Option<long?>? _volume;
    [ObservableProperty] private Option<StateFilter>? _state;
    [ObservableProperty] private bool _includeFolders = true;
    [ObservableProperty] private bool _showFilters;
    [ObservableProperty] private bool _hasSearched;
    [ObservableProperty] private string _resultSummary = "";
    [ObservableProperty] private bool _canLoadMore;
    [ObservableProperty] private FileItem? _selected;
    [ObservableProperty] private FileDetail? _detail;

    public bool IsCustomDate => DatePreset?.Value == -1;
    partial void OnDatePresetChanged(Option<int>? value) => OnPropertyChanged(nameof(IsCustomDate));

    public ObservableCollection<FileItem> Results { get; } = new();
    public ObservableCollection<Option<int>> DatePresets { get; } = new();
    public ObservableCollection<Option<long?>> Volumes { get; } = new();
    public ObservableCollection<Option<StateFilter>> States { get; } = new();

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        BuildOptions();
        if (parameter is string text && !string.IsNullOrWhiteSpace(text))
        {
            NameText = text;
            await Search();
        }
        else if (parameter is long fileId)
        {
            await ShowFile(fileId);
        }
    }

    public override Task RefreshAsync()
    {
        BuildOptions();
        return HasSearched ? Search() : Task.CompletedTask;
    }

    private void BuildOptions()
    {
        var dp = DatePreset?.Value ?? 0;
        var vol = Volume?.Value;
        var st = State?.Value ?? StateFilter.All;
        DatePresets.Clear();
        foreach (var o in ViewModels.DatePresets.Create()) DatePresets.Add(o);
        DatePreset = DatePresets.FirstOrDefault(o => o.Value == dp) ?? DatePresets[0];
        Volumes.Clear();
        Volumes.Add(new Option<long?>(null, Loc.T("Find.AllDrives")));
        foreach (var v in volumes.All()) Volumes.Add(new Option<long?>(v.Id, v.DisplayName));
        Volume = Volumes.FirstOrDefault(o => o.Value == vol) ?? Volumes[0];
        States.Clear();
        foreach (var s in Enum.GetValues<StateFilter>()) States.Add(new Option<StateFilter>(s, Loc.T("StateFilter." + s)));
        State = States.First(o => o.Value == st);
    }

    [RelayCommand]
    private void ToggleFilters() => ShowFilters = !ShowFilters;

    [RelayCommand]
    private void ClearFilters()
    {
        FolderText = Extension = MinSizeMb = MaxSizeMb = FromText = ToText = "";
        DatePreset = DatePresets.FirstOrDefault();
        Volume = Volumes.FirstOrDefault();
        State = States.FirstOrDefault();
        IncludeFolders = true;
    }

    [RelayCommand]
    public Task Search() => RunBusy(async () =>
    {
        var (from, to) = ViewModels.DatePresets.Resolve(DatePreset?.Value ?? 0, FromText, ToText);
        _lastQuery = new SearchQuery
        {
            NameText = NameText,
            FolderText = FolderText,
            Extension = Extension,
            MinSize = ParseMb(MinSizeMb),
            MaxSize = ParseMb(MaxSizeMb),
            From = from,
            To = to,
            VolumeId = Volume?.Value,
            State = State?.Value ?? StateFilter.All,
            IncludeDirectories = IncludeFolders,
            Limit = PageSize,
        };
        var page = await Task.Run(() => env.Queries.Search(_lastQuery));
        Results.Clear();
        foreach (var f in page.Items) Results.Add(new FileItem(f, volumes));
        HasSearched = true;
        CanLoadMore = page.Items.Count == PageSize;
        ResultSummary = page.TotalCount == 0 ? Loc.T("Find.NoResults")
            : page.TotalCapped ? Loc.F("Find.ResultsCapped", Format.Number(page.TotalCount))
            : Loc.F("Find.Results", Format.Number(page.TotalCount));
        Selected = Results.FirstOrDefault();
    });

    private static long? ParseMb(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (double.TryParse(s.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var mb) && mb >= 0)
            return (long)(mb * 1024 * 1024);
        throw new FormatException(Loc.F("Find.InvalidSize", s));
    }

    [RelayCommand]
    private Task LoadMore() => RunBusy(async () =>
    {
        if (_lastQuery is null) return;
        _lastQuery = _lastQuery with { Offset = Results.Count };
        var page = await Task.Run(() => env.Queries.Search(_lastQuery));
        foreach (var f in page.Items) Results.Add(new FileItem(f, volumes));
        CanLoadMore = page.Items.Count == PageSize;
    });

    partial void OnSelectedChanged(FileItem? value)
    {
        if (value is null) { Detail = null; return; }
        _ = LoadDetail(value.File.Id);
    }

    private async Task ShowFile(long fileId)
    {
        var f = await Task.Run(() => env.Queries.GetFile(fileId));
        if (f is null) return;
        Results.Clear();
        var item = new FileItem(f, volumes);
        Results.Add(item);
        HasSearched = true;
        CanLoadMore = false;
        ResultSummary = Loc.F("Find.Results", 1);
        Selected = item;
    }

    private async Task LoadDetail(long id)
    {
        try
        {
            var d = await Task.Run(() => FileDetail.Load(env, volumes, id));
            if (Selected?.File.Id == id) Detail = d;
        }
        catch (Exception ex) { Error = ex.Message; }
    }

    [RelayCommand]
    private void OpenLocation()
    {
        if (Detail is null) return;
        if (!Shell.ShowInExplorer(Detail.CurrentPath)) Error = Loc.T("Find.CannotOpen");
    }

    [RelayCommand]
    private void CopyPath()
    {
        if (Detail is not null) Shell.CopyText(Detail.CurrentPath);
    }

    [RelayCommand]
    private Task OpenTimeline() => Detail is null ? Task.CompletedTask : main.Value.NavigateTo("Timeline", Detail.File.Id);

    [RelayCommand]
    private Task OpenLinked() => Detail?.LinkedFileId is long id ? ShowFile(id) : Task.CompletedTask;

    [RelayCommand]
    private Task OpenDeleted() => main.Value.NavigateTo("Deleted", "recycle");
}

/// <summary>Everything shown in the detail panel of a search result.</summary>
public sealed class FileDetail
{
    public required TrackedFile File { get; init; }
    public required string Name { get; init; }
    public required string CurrentPath { get; init; }
    public required string StateText { get; init; }
    public required string StateTone { get; init; }
    public required string ConfidenceText { get; init; }
    public required string ConfidenceTone { get; init; }
    public required bool ExistsNow { get; init; }
    public required string ExistsText { get; init; }
    public required string ExistsTone { get; init; }
    public required string Honesty { get; init; }
    public required string FirstSeen { get; init; }
    public required string LastSeen { get; init; }
    public required string Size { get; init; }
    public required string Drive { get; init; }
    public required List<LocationEntry> Locations { get; init; }
    public required List<string> OldNames { get; init; }
    public required List<EventItem> Events { get; init; }
    public required string? GapWarning { get; init; }
    public required string? LinkText { get; init; }
    public long? LinkedFileId { get; init; }
    public bool HasLink => LinkText is not null;
    public bool HasGapWarning => GapWarning is not null;
    public bool HasOldNames => OldNames.Count > 0;
    public string OldNamesText => string.Join(" · ", OldNames);
    public bool InRecycleBin => File.State == FileState.InRecycleBin;
    public string? Hash => File.Hash;
    public bool HasHash => File.Hash is not null;

    public sealed record LocationEntry(string Path, string Period, bool IsCurrent);

    public static FileDetail Load(AppEnvironment env, VolumeCache volumes, long id)
    {
        var q = env.Queries;
        var f = q.GetFile(id) ?? throw new InvalidOperationException(Loc.T("Find.NotFound"));
        var vol = volumes.Get(f.VolumeId);
        var path = volumes.Display(f.VolumeId, f.RelativePath);
        var history = q.GetNameHistory(id);
        var events = q.GetEvents(new EventQuery { FileId = id, Limit = 200 });
        var gaps = q.GetGapsBetween(f.VolumeId, f.FirstSeen, f.State == FileState.Exists ? DateTime.UtcNow : f.LastSeen);

        // Existence is verified on disk right now; the database only knows the last observed state.
        var exists = vol is { IsConnected: true } && (f.IsDirectory ? Directory.Exists(path) : System.IO.File.Exists(path));
        string existsText, existsTone, honesty;
        if (exists)
        {
            existsText = Loc.T("Detail.ExistsNow"); existsTone = "success"; honesty = "";
        }
        else if (vol is { IsConnected: false })
        {
            existsText = Loc.T("Detail.DriveOffline"); existsTone = "muted";
            honesty = Loc.F("Detail.HonestyOffline", vol.DisplayName);
        }
        else
        {
            existsText = Loc.T("Detail.NotThere"); existsTone = f.State == FileState.Exists ? "warning" : "danger";
            honesty = f.State switch
            {
                FileState.InRecycleBin => Loc.T("Detail.HonestyRecycle"),
                FileState.Deleted => Loc.F("Detail.HonestyDeleted", Format.Date(f.DeletedAt)),
                FileState.MovedToOtherVolume => Loc.T("Detail.HonestyOtherVolume"),
                _ => Loc.T("Detail.HonestyUnknown"),
            };
        }

        string? linkText = null;
        if (f.LinkedFileId is long linked)
        {
            var other = q.GetFile(linked);
            if (other is not null)
            {
                var otherPath = volumes.Display(other.VolumeId, other.RelativePath);
                linkText = f.LinkKind switch
                {
                    LinkKind.MovedToOtherVolume => Loc.F("Detail.LinkMovedTo", otherPath),
                    LinkKind.MovedFromOtherVolume => Loc.F("Detail.LinkMovedFrom", otherPath),
                    LinkKind.PossibleCopyOf => Loc.F("Detail.LinkCopy", otherPath),
                    _ => null,
                };
            }
        }

        var names = history.Select(h => h.Name).Distinct(StringComparer.Ordinal).Where(n => n != f.Name).ToList();
        return new FileDetail
        {
            File = f,
            Name = f.Name,
            CurrentPath = path,
            StateText = Format.State(f.State),
            StateTone = Format.StateTone(f.State),
            ConfidenceText = Format.Confidence(f.Confidence),
            ConfidenceTone = Format.ConfidenceTone(f.Confidence),
            ExistsNow = exists,
            ExistsText = existsText,
            ExistsTone = existsTone,
            Honesty = honesty,
            FirstSeen = Format.Date(f.FirstSeen),
            LastSeen = Format.Date(f.LastSeen),
            Size = f.IsDirectory ? Loc.T("Common.Folder") : Format.Size(f.Size),
            Drive = vol?.DisplayName ?? "",
            Locations = history.AsEnumerable().Reverse().Select(h => new LocationEntry(
                volumes.Display(f.VolumeId, h.RelativePath),
                h.To is null ? Loc.F("Detail.Since", Format.Date(h.From)) : $"{Format.Date(h.From)} → {Format.Date(h.To)}",
                h.To is null)).ToList(),
            OldNames = names,
            Events = events.Select(e => new EventItem(e, volumes)).ToList(),
            GapWarning = gaps.Count > 0 ? Loc.F("Detail.GapWarning", gaps.Count) : null,
            LinkText = linkText,
            LinkedFileId = f.LinkedFileId,
        };
    }
}
