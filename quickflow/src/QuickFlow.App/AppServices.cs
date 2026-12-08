using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using QuickFlow.App.Infrastructure;
using QuickFlow.Core.Clipboard;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Currency;
using QuickFlow.Core.Files;
using QuickFlow.Core.Hotkeys;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Settings;
using QuickFlow.Core.Timers;
using QuickFlow.Data;

namespace QuickFlow.App;

/// <summary>Composition root: creates and owns every long-lived service.</summary>
public sealed class AppServices : IDisposable
{
    private readonly HttpClient _http;
    private readonly CancellationTokenSource _cts = new();
    private DispatcherTimer? _maintenance;
    private DispatcherTimer? _timerTick;

    public AppServices(AppPaths paths)
    {
        Paths = paths;
        Log.Init(paths.LogDir);
        SettingsStore = new SettingsStore(paths.SettingsPath);
        Settings = SettingsStore.Load();
        L.Current = Settings.LanguageEnum;

        Database = new Database(paths.DatabasePath);
        Clipboard = new ClipboardStore(Database);
        Notes = new NoteStore(Database);
        Usage = new UsageStore(Database) { Enabled = Settings.LearnFromUsage };
        RateCache = new RateCache(Database);

        _http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10) }) { Timeout = TimeSpan.FromSeconds(15) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"QuickFlow/{Version}");
        Currency = new CurrencyService([new FrankfurterRateSource(_http), new OpenErApiRateSource(_http)], RateCache)
        {
            OnlineEnabled = Settings.CurrencyOnline,
        };

        Timers = new TimerManager();
        FileIndex = new FileIndex();
        Apps = new AppCatalog(new WindowsAppSource());
        Engine = new CommandEngine(
            DefaultProviders.Create(new ProviderDependencies(() => Settings, Currency, Apps, FileIndex, Notes, Clipboard)),
            Usage,
            (id, ex) => Log.Error($"Provider {id}", ex));
        Executor = new ActionExecutor(this);
        Theme = new ThemeManager();
    }

    public static string Version => Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "1.0.0";

    public AppPaths Paths { get; }
    public SettingsStore SettingsStore { get; }
    public AppSettings Settings { get; private set; }
    public Database Database { get; }
    public ClipboardStore Clipboard { get; }
    public NoteStore Notes { get; }
    public UsageStore Usage { get; }
    public RateCache RateCache { get; }
    public CurrencyService Currency { get; }
    public TimerManager Timers { get; }
    public FileIndex FileIndex { get; }
    public AppCatalog Apps { get; }
    public CommandEngine Engine { get; }
    public ActionExecutor Executor { get; }
    public ThemeManager Theme { get; }
    public MessageWindow? MessageWindow { get; private set; }
    public HotkeyService? Hotkey { get; private set; }
    public ClipboardMonitor? ClipboardMonitor { get; private set; }
    public TrayIcon? Tray { get; private set; }

    public HotkeyRegistration HotkeyStatus { get; private set; } = HotkeyRegistration.Failed;

    /// <summary>Raised after settings are saved (on the UI thread).</summary>
    public event EventHandler? SettingsChanged;
    /// <summary>Notes or clipboard changed from outside the page that shows them.</summary>
    public event EventHandler? DataChanged;

    public Func<Views.LauncherWindow>? LauncherFactory { get; set; }
    public Action<ToolId, string?>? StudioOpener { get; set; }
    public Action? QuitHandler { get; set; }

    public ClipboardPolicy ClipboardPolicy => new()
    {
        Enabled = Settings.ClipboardHistoryEnabled,
        SkipSensitive = Settings.ClipboardSkipSensitive,
        SaveImages = Settings.ClipboardSaveImages,
        ExcludedApps = new HashSet<string>(Settings.ClipboardExcludedApps.Select(a => Path.GetFileNameWithoutExtension(a.Trim())).Where(a => a.Length > 0), StringComparer.OrdinalIgnoreCase),
    };

    /// <summary>UI-thread start: message window, hotkey, clipboard, tray and background work.</summary>
    public void StartUi()
    {
        Theme.Apply(Settings.Theme);
        MessageWindow = new MessageWindow();
        Hotkey = new HotkeyService(MessageWindow);
        ClipboardMonitor = new ClipboardMonitor(MessageWindow, Clipboard, () => ClipboardPolicy);
        ClipboardMonitor.ItemSaved += (_, _) => RaiseDataChanged();
        if (Settings.ClipboardHistoryEnabled) ClipboardMonitor.Start();
        Tray = new TrayIcon(this);
        Tray.Visible = Settings.ShowTrayIcon;
        ApplyHotkey();

        Timers.TimerFinished += (_, t) => Application.Current.Dispatcher.BeginInvoke(() => OnTimerFinished(t));
        Timers.Changed += (_, _) => Application.Current.Dispatcher.BeginInvoke(EnsureTimerTick);

        // Background: apps, files, rates and clipboard cleanup. Low priority so the UI stays snappy.
        StartBackgroundRefresh(initial: true);
        _maintenance = new DispatcherTimer(TimeSpan.FromMinutes(30), DispatcherPriority.Background, (_, _) => StartBackgroundRefresh(false), Application.Current.Dispatcher);
        _maintenance.Start();
        StartupRegistration.Set(Settings.StartWithWindows);
    }

    public HotkeyRegistration ApplyHotkey()
    {
        if (Hotkey is null) return HotkeyRegistration.Failed;
        HotkeyGesture.TryParse(Settings.Hotkey, out var g);
        HotkeyStatus = Hotkey.Register(g);
        return HotkeyStatus;
    }

    private void StartBackgroundRefresh(bool initial)
    {
        var ct = _cts.Token;
        _ = Task.Run(() =>
        {
            Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
            try { Apps.Refresh(ct); } catch (Exception ex) { Log.Error("App scan", ex); }
            try { RebuildFileIndex(ct); } catch (Exception ex) { Log.Error("File index", ex); }
            try { CleanupClipboard(); } catch (Exception ex) { Log.Error("Clipboard cleanup", ex); }
        }, ct);
        if (Settings.CurrencyOnline) _ = Currency.RefreshAsync(cancellationToken: ct);
        if (!initial) GC.Collect(1, GCCollectionMode.Optimized, false);
    }

    public void RebuildFileIndex(CancellationToken ct = default)
    {
        if (!Settings.SearchFiles) return;
        var roots = Settings.FileSearchRoots.Count > 0 ? Settings.FileSearchRoots : DefaultFileRoots();
        FileIndex.Rebuild(new FileIndexOptions
        {
            Roots = roots,
            MaxDepth = Settings.FileIndexMaxDepth,
            IncludeHidden = Settings.FileIndexIncludeHidden,
        }, ct);
    }

    public static List<string> DefaultFileRoots()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var list = new List<string>
        {
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(profile, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        };
        var oneDrive = Environment.GetEnvironmentVariable("OneDrive");
        if (!string.IsNullOrEmpty(oneDrive)) list.Add(oneDrive);
        return list.Where(p => !string.IsNullOrEmpty(p) && Directory.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public void CleanupClipboard()
    {
        var age = Settings.ClipboardRetentionDays > 0 ? TimeSpan.FromDays(Settings.ClipboardRetentionDays) : (TimeSpan?)null;
        var removed = Clipboard.Cleanup(age, Settings.ClipboardMaxItems);
        if (removed > 0) Log.Info($"Clipboard cleanup removed {removed} items");
    }

    /// <summary>Saves settings and applies everything that can change at runtime.</summary>
    public void SaveSettings(AppSettings updated)
    {
        updated.Normalize();
        var old = Settings;
        Settings = updated;
        SettingsStore.Save(updated);
        L.Current = updated.LanguageEnum;
        Theme.Apply(updated.Theme);
        Usage.Enabled = updated.LearnFromUsage;
        Currency.OnlineEnabled = updated.CurrencyOnline;
        if (Tray is not null) Tray.Visible = updated.ShowTrayIcon;
        if (old.Hotkey != updated.Hotkey) ApplyHotkey();
        if (old.StartWithWindows != updated.StartWithWindows) StartupRegistration.Set(updated.StartWithWindows);
        if (updated.ClipboardHistoryEnabled) ClipboardMonitor?.Start(); else ClipboardMonitor?.Stop();
        if (old.ClipboardRetentionDays != updated.ClipboardRetentionDays || old.ClipboardMaxItems != updated.ClipboardMaxItems)
            _ = Task.Run(CleanupClipboard);
        if (!old.FileSearchRoots.SequenceEqual(updated.FileSearchRoots) || old.FileIndexMaxDepth != updated.FileIndexMaxDepth
            || old.SearchFiles != updated.SearchFiles || old.FileIndexIncludeHidden != updated.FileIndexIncludeHidden)
            _ = Task.Run(() => RebuildFileIndex(_cts.Token));
        if (updated.CurrencyOnline && !old.CurrencyOnline) _ = Currency.RefreshAsync(force: true);
        Tray?.RefreshTexts();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RaiseDataChanged() => DataChanged?.Invoke(this, EventArgs.Empty);

    public void SetClipboardText(string text)
    {
        ClipboardMonitor?.IgnoreNextChange();
        for (var i = 0; i < 5; i++)
        {
            try
            {
                System.Windows.Clipboard.SetDataObject(text, true);
                return;
            }
            catch (System.Runtime.InteropServices.ExternalException) when (i < 4)
            {
                Thread.Sleep(50);
            }
        }
    }

    public void SetClipboardImage(byte[] png)
    {
        ClipboardMonitor?.IgnoreNextChange();
        using var ms = new MemoryStream(png);
        var dec = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        var frame = dec.Frames[0];
        // Include PNG too so apps that support transparency get the original bytes.
        var data = new DataObject();
        data.SetImage(frame);
        data.SetData("PNG", new MemoryStream(png));
        System.Windows.Clipboard.SetDataObject(data, true);
    }

    public void Notify(string title, string message)
    {
        if (!Settings.NotificationsEnabled) return;
        Tray?.ShowBalloon(title, message);
    }

    public void ShowStudio(ToolId tool, string? argument) => StudioOpener?.Invoke(tool, argument);
    public void Quit() => QuitHandler?.Invoke();

    private void EnsureTimerTick()
    {
        if (Timers.Timers.Any(t => t.State == TimerState.Running))
        {
            _timerTick ??= new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Normal, (_, _) =>
            {
                Timers.Tick();
                if (!Timers.Timers.Any(t => t.State == TimerState.Running)) _timerTick!.Stop();
            }, Application.Current.Dispatcher);
            if (!_timerTick.IsEnabled) _timerTick.Start();
        }
    }

    private void OnTimerFinished(CountdownTimer t)
    {
        if (Settings.TimerSound) Sounds.PlayAlarm();
        // Timer alerts are shown even when other notifications are off: the user asked for this one.
        Tray?.ShowBalloon(L.T("timer.finished"), L.F("timer.finishedBody", t.Label));
    }

    public void Dispose()
    {
        _cts.Cancel();
        _maintenance?.Stop();
        _timerTick?.Stop();
        if (Settings.ClipboardClearOnExit)
        {
            try { Clipboard.DeleteAll(keepPinned: true); } catch { }
        }
        ClipboardMonitor?.Dispose();
        Hotkey?.Dispose();
        Tray?.Dispose();
        MessageWindow?.Dispose();
        _http.Dispose();
        Database.ReleasePools();
    }
}
