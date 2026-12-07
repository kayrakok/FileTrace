using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileTrace.App.Localization;
using FileTrace.App.Services;
using FileTrace.Core.Model;

namespace FileTrace.App.ViewModels;

public sealed partial class NavItem : ObservableObject
{
    public NavItem(string key, string glyph, PageViewModel page) { Key = key; Glyph = glyph; Page = page; _title = Loc.T("Nav." + key); }
    [ObservableProperty] private string _title;
    public string Key { get; }
    public string Glyph { get; }
    public PageViewModel Page { get; }
    public string TitleKey => "Nav." + Key;
    [ObservableProperty] private bool _isSelected;
}

public sealed partial class MainViewModel : ObservableObject
{
    private readonly AppEnvironment _env;
    private readonly UiSettings _ui;
    private readonly DispatcherTimer _timer;
    private int _lastGapCount = -1;
    private HashSet<long>? _lastConnected;

    public MainViewModel(AppEnvironment env, UiSettings ui, IEnumerable<PageViewModel> pages)
    {
        _env = env;
        _ui = ui;
        var list = pages.ToDictionary(p => p.Key);
        Nav =
        [
            new NavItem("Overview", "", list["Overview"]),
            new NavItem("Find", "", list["Find"]),
            new NavItem("Timeline", "", list["Timeline"]),
            new NavItem("Folders", "", list["Folders"]),
            new NavItem("Deleted", "", list["Deleted"]),
            new NavItem("Drives", "", list["Drives"]),
            new NavItem("Settings", "", list["Settings"]),
        ];
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += async (_, _) => await RefreshStatusAsync();
        Loc.Instance.LanguageChanged += () =>
        {
            foreach (var n in Nav) n.Title = Loc.T(n.TitleKey);
            if (Nav.FirstOrDefault(n => n.IsSelected) is { } sel) CurrentTitle = sel.Title;
            _ = CurrentPage?.RefreshAsync();
            _ = RefreshStatusAsync();
        };
        env.DatabaseChanged += () => App.Current.Dispatcher.BeginInvoke(() => _ = CurrentPage?.RefreshAsync());
    }

    public ObservableCollection<NavItem> Nav { get; }
    public event Action<string, string>? Notify;

    [ObservableProperty] private PageViewModel? _currentPage;
    [ObservableProperty] private string _currentTitle = "";
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _statusTone = "muted";
    [ObservableProperty] private string _statusDetail = "";
    [ObservableProperty] private bool _bannerVisible;
    [ObservableProperty] private string _bannerText = "";
    [ObservableProperty] private string _bannerTone = "warning";
    [ObservableProperty] private string _bannerAction = "";
    [ObservableProperty] private bool _bannerHasAction;
    private Action? _bannerHandler;

    public string ModeText => _env.Mode switch
    {
        HostMode.Service => Loc.T("Mode.Host.Service"),
        HostMode.ReadOnly => Loc.T("Mode.Host.ReadOnly"),
        _ => _env.IsPortable ? Loc.T("Mode.Host.Portable") : Loc.T("Mode.Host.App"),
    };

    public void Start()
    {
        _timer.Start();
        _ = RefreshStatusAsync();
    }

    [RelayCommand]
    public async Task Navigate(object? target)
    {
        string key;
        object? parameter = null;
        if (target is NavItem n) key = n.Key;
        else if (target is ValueTuple<string, object?> t) { key = t.Item1; parameter = t.Item2; }
        else key = target?.ToString() ?? "Overview";
        var item = Nav.FirstOrDefault(i => i.Key == key) ?? Nav[0];
        foreach (var i in Nav) i.IsSelected = ReferenceEquals(i, item);
        CurrentPage?.OnNavigatedFrom();
        CurrentPage = item.Page;
        CurrentTitle = Loc.T(item.TitleKey);
        await item.Page.OnNavigatedToAsync(parameter);
    }

    public Task NavigateTo(string key, object? parameter) => Navigate((key, parameter));

    [RelayCommand]
    private void BannerClick() => _bannerHandler?.Invoke();

    public async Task RefreshStatusAsync()
    {
        try
        {
            var (volumes, gaps, svc, status) = await Task.Run(() =>
                (VolumeCache.WithLiveState(_env.Queries.GetVolumes()), _env.Queries.GetGaps(limit: 1000).Count, _env.GetServiceState(), _env.GetEngineStatus()));
            var connected = volumes.Where(v => v.IsConnected).ToList();
            var tracking = connected.Count(v => v.Status == VolumeStatus.Tracking);
            var limited = connected.Count(v => v.Status == VolumeStatus.Limited);
            var starting = connected.Any(v => v.Status == VolumeStatus.Starting);

            // Engine state
            var engineDown = _env.Mode == HostMode.Service && svc != ServiceState.Running;
            if (_env.Mode == HostMode.ReadOnly)
            {
                StatusText = Loc.T("Status.ReadOnly"); StatusTone = "muted";
            }
            else if (engineDown)
            {
                StatusText = Loc.T("Status.ServiceStopped"); StatusTone = "danger";
            }
            else if (starting)
            {
                StatusText = Loc.T("Status.Starting"); StatusTone = "accent";
            }
            else if (limited > 0)
            {
                StatusText = Loc.T("Status.Limited"); StatusTone = "warning";
            }
            else if (tracking > 0)
            {
                StatusText = Loc.T("Status.Active"); StatusTone = "success";
            }
            else
            {
                StatusText = Loc.T("Status.Idle"); StatusTone = "muted";
            }
            StatusDetail = Loc.F("Status.Detail", tracking + limited, connected.Count);
            OnPropertyChanged(nameof(ModeText));

            // Banner
            if (engineDown)
                SetBanner(Loc.T("Banner.ServiceStopped"), "danger", Loc.T("Banner.StartService"), () => { _env.StartServiceElevated(); _ = RefreshStatusAsync(); });
            else if (_env.Mode == HostMode.InProcess && !_env.IsElevated && connected.Any(v => v.IsNtfs()))
                SetBanner(Loc.T("Banner.Limited"), "warning", Loc.T("Banner.RestartAdmin"), () => { if (_env.RestartElevated()) App.Current.Shutdown(); });
            else
                BannerVisible = false;

            // Notifications: new gaps and drive changes
            if (_ui.Notifications)
            {
                if (_lastGapCount >= 0 && gaps > _lastGapCount)
                    Notify?.Invoke(Loc.T("Notify.GapTitle"), Loc.T("Notify.GapText"));
                var now = connected.Select(v => v.Id).ToHashSet();
                if (_lastConnected is not null)
                    foreach (var v in connected.Where(v => !_lastConnected.Contains(v.Id)))
                        Notify?.Invoke(Loc.T("Notify.DriveTitle"), Loc.F("Notify.DriveText", v.DisplayName, Format.Mode(v.TrackingMode)));
                _lastConnected = now;
            }
            _lastGapCount = gaps;
        }
        catch (Exception ex)
        {
            StatusText = Loc.T("Status.Error");
            StatusTone = "danger";
            StatusDetail = ex.Message;
        }
    }

    private void SetBanner(string text, string tone, string? action, Action? handler)
    {
        BannerText = text;
        BannerTone = tone;
        BannerAction = action ?? "";
        BannerHasAction = handler is not null;
        _bannerHandler = handler;
        BannerVisible = true;
    }
}

internal static class VolumeExt
{
    public static bool IsNtfs(this VolumeRecord v) => string.Equals(v.FileSystem, "NTFS", StringComparison.OrdinalIgnoreCase);
}
