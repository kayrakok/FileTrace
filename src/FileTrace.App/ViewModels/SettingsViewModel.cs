using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileTrace.App.Localization;
using FileTrace.App.Services;
using FileTrace.Core.Settings;
using FileTrace.Data;
using FileTrace.Engine;

namespace FileTrace.App.ViewModels;

public sealed partial class VolumeToggle : ObservableObject
{
    public VolumeToggle(long id, string name, string detail, bool enabled) { Id = id; Name = name; Detail = detail; _enabled = enabled; }
    public long Id { get; }
    public string Name { get; }
    public string Detail { get; }
    [ObservableProperty] private bool _enabled;
}

public sealed partial class SettingsViewModel : PageViewModel
{
    private readonly AppEnvironment _env;
    private readonly UiSettings _ui;
    private readonly VolumeCache _volumes;
    private readonly DispatcherTimer _saveTimer;
    private bool _loading;

    public SettingsViewModel(AppEnvironment env, UiSettings ui, VolumeCache volumes)
    {
        _env = env;
        _ui = ui;
        _volumes = volumes;
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveEngineSettings(); };
        PropertyChanged += OnAnyPropertyChanged;
    }

    public override string Key => "Settings";
    public string VersionText => "FileTrace " + (typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "");

    // ---------------- engine settings
    [ObservableProperty] private bool _autoTrackNewVolumes;
    [ObservableProperty] private bool _createJournalIfMissing;
    [ObservableProperty] private bool _importJournalHistory;
    [ObservableProperty] private bool _snapshotNonNtfsDrives;
    [ObservableProperty] private Option<int>? _retention;
    [ObservableProperty] private bool _hashEnabled;
    [ObservableProperty] private Option<int>? _hashMax;
    [ObservableProperty] private bool _redactPaths;
    [ObservableProperty] private Option<string>? _logLevel;
    [ObservableProperty] private string _newFolder = "";
    [ObservableProperty] private string _newExtension = "";

    // ---------------- ui settings
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private bool _runInBackground;
    [ObservableProperty] private bool _notifications;
    [ObservableProperty] private Option<string>? _theme;
    [ObservableProperty] private Option<string>? _language;

    // ---------------- info
    [ObservableProperty] private string _databasePath = "";
    [ObservableProperty] private string _databaseSize = "";
    [ObservableProperty] private string _dataFolder = "";
    [ObservableProperty] private string _modeText = "";
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private string _messageTone = "success";

    public string Version => TrackingEngine.Version;
    public bool IsServiceMode => _env.Mode == HostMode.Service;

    public ObservableCollection<string> ExcludedFolders { get; } = new();
    public ObservableCollection<string> ExcludedExtensions { get; } = new();
    public ObservableCollection<VolumeToggle> VolumeToggles { get; } = new();
    public ObservableCollection<Option<int>> RetentionOptions { get; } = new();
    public ObservableCollection<Option<int>> HashOptions { get; } = new();
    public ObservableCollection<Option<string>> LogLevels { get; } = new();
    public ObservableCollection<Option<string>> Themes { get; } = new();
    public ObservableCollection<Option<string>> Languages { get; } = new();

    private static readonly HashSet<string> EngineProps =
    [
        nameof(AutoTrackNewVolumes), nameof(CreateJournalIfMissing), nameof(ImportJournalHistory), nameof(SnapshotNonNtfsDrives),
        nameof(Retention), nameof(HashEnabled), nameof(HashMax), nameof(RedactPaths), nameof(LogLevel),
    ];

    private void OnAnyPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_loading || e.PropertyName is null) return;
        if (EngineProps.Contains(e.PropertyName)) { _saveTimer.Stop(); _saveTimer.Start(); }
        switch (e.PropertyName)
        {
            case nameof(StartWithWindows):
                try
                {
                    Autostart.Set(StartWithWindows);
                    _ui.AutostartChosen = true;
                    _ui.Save();
                    Ok(Loc.T("Settings.Saved"));
                }
                catch (Exception ex) { Fail(ex); }
                break;
            case nameof(RunInBackground):
                _ui.RunInBackground = RunInBackground; _ui.Save(); Ok(Loc.T("Settings.Saved"));
                break;
            case nameof(Notifications):
                _ui.Notifications = Notifications; _ui.Save(); Ok(Loc.T("Settings.Saved"));
                break;
            case nameof(Theme) when Theme is not null:
                _ui.Theme = Theme.Value; _ui.Save(); App.ApplyTheme(Theme.Value);
                break;
            case nameof(Language) when Language is not null && Language.Value != Loc.Instance.Language:
                _ui.Language = Language.Value; _ui.Save();
                Loc.Instance.SetLanguage(Language.Value);
                break;
        }
    }

    public override Task OnNavigatedToAsync(object? parameter) => RefreshAsync();

    public override Task RefreshAsync() => RunBusy(async () =>
    {
        _loading = true;
        try
        {
            var s = await Task.Run(_env.LoadSettings);
            BuildOptions(s);
            AutoTrackNewVolumes = s.AutoTrackNewVolumes;
            CreateJournalIfMissing = s.CreateJournalIfMissing;
            ImportJournalHistory = s.ImportJournalHistory;
            SnapshotNonNtfsDrives = s.SnapshotNonNtfsDrives;
            HashEnabled = s.HashEnabled;
            RedactPaths = s.RedactPathsInLogs;
            ExcludedFolders.Clear();
            foreach (var f in s.ExcludedFolders) ExcludedFolders.Add(f);
            ExcludedExtensions.Clear();
            foreach (var x in s.ExcludedExtensions) ExcludedExtensions.Add(x);
            StartWithWindows = Autostart.IsEnabled;
            RunInBackground = _ui.RunInBackground;
            Notifications = _ui.Notifications;

            VolumeToggles.Clear();
            foreach (var v in _volumes.All())
            {
                var t = new VolumeToggle(v.Id, v.DisplayName, $"{v.FileSystem} · {(v.IsConnected ? Loc.T("Common.Connected") : Loc.T("Common.Disconnected"))}", v.TrackingEnabled);
                t.PropertyChanged += async (_, e) => { if (e.PropertyName == nameof(VolumeToggle.Enabled)) await SetVolumeTracking(t); };
                VolumeToggles.Add(t);
            }
            RefreshInfo();
        }
        finally { _loading = false; }
    });

    private void BuildOptions(EngineSettings s)
    {
        RetentionOptions.Clear();
        foreach (var d in new[] { 30, 90, 180, 365, 730, 1825, 0 })
            RetentionOptions.Add(new Option<int>(d, d == 0 ? Loc.T("Settings.Unlimited") : Loc.F("Settings.Days", d)));
        Retention = RetentionOptions.FirstOrDefault(o => o.Value == s.RetentionDays) ?? AddCustom(RetentionOptions, s.RetentionDays, Loc.F("Settings.Days", s.RetentionDays));
        HashOptions.Clear();
        foreach (var mb in new[] { 16, 64, 256, 1024 }) HashOptions.Add(new Option<int>(mb, $"{mb} MB"));
        HashMax = HashOptions.FirstOrDefault(o => o.Value == s.HashMaxSizeMb) ?? AddCustom(HashOptions, s.HashMaxSizeMb, $"{s.HashMaxSizeMb} MB");
        LogLevels.Clear();
        foreach (var l in new[] { "Error", "Warning", "Information", "Debug" }) LogLevels.Add(new Option<string>(l, Loc.T("LogLevel." + l)));
        LogLevel = LogLevels.First(o => o.Value == s.LogLevel);
        Themes.Clear();
        Themes.Add(new Option<string>("Dark", Loc.T("Theme.Dark")));
        Themes.Add(new Option<string>("Light", Loc.T("Theme.Light")));
        Theme = Themes.FirstOrDefault(t => t.Value == _ui.Theme) ?? Themes[0];
        Languages.Clear();
        foreach (var (code, name) in Strings.Languages) Languages.Add(new Option<string>(code, name));
        Language = Languages.First(l => l.Value == Loc.Instance.Language);
    }

    private static Option<int> AddCustom(ObservableCollection<Option<int>> list, int value, string text)
    {
        var o = new Option<int>(value, text);
        list.Add(o);
        return o;
    }

    private void RefreshInfo()
    {
        DatabasePath = _env.Database.FilePath;
        DatabaseSize = Format.Size(_env.Database.GetSizeOnDisk());
        DataFolder = _env.Paths.DataFolder;
        ModeText = _env.Mode switch
        {
            HostMode.Service => Loc.T("Mode.Host.Service"),
            HostMode.ReadOnly => Loc.T("Mode.Host.ReadOnly"),
            _ => _env.IsPortable ? Loc.T("Mode.Host.Portable") : Loc.T("Mode.Host.App"),
        };
    }

    private void SaveEngineSettings()
    {
        try
        {
            var s = _env.LoadSettings();
            s.AutoTrackNewVolumes = AutoTrackNewVolumes;
            s.CreateJournalIfMissing = CreateJournalIfMissing;
            s.ImportJournalHistory = ImportJournalHistory;
            s.SnapshotNonNtfsDrives = SnapshotNonNtfsDrives;
            s.RetentionDays = Retention?.Value ?? s.RetentionDays;
            s.HashEnabled = HashEnabled;
            s.HashMaxSizeMb = HashMax?.Value ?? s.HashMaxSizeMb;
            s.RedactPathsInLogs = RedactPaths;
            s.LogLevel = LogLevel?.Value ?? s.LogLevel;
            s.ExcludedFolders = ExcludedFolders.ToList();
            s.ExcludedExtensions = ExcludedExtensions.ToList();
            _env.SaveSettings(s);
            Ok(Loc.T("Settings.Saved"));
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void Ok(string m) { Message = m; MessageTone = "success"; }
    private void Fail(Exception ex) { Message = Loc.F("Common.ErrorDetail", ex.Message); MessageTone = "danger"; }

    private async Task SetVolumeTracking(VolumeToggle t)
    {
        await Task.Run(() =>
        {
            using var store = new TraceStore(_env.Database);
            store.SetVolumeTrackingEnabled(t.Id, t.Enabled);
        });
        _env.SendCommand(EngineCommands.Reconcile);
        Ok(Loc.T("Settings.Saved"));
    }

    // ---------------- exclusions

    [RelayCommand]
    private void AddFolder()
    {
        var f = NewFolder.Trim();
        if (f.Length == 0) f = Shell.PickFolder(Loc.T("Settings.PickExcluded")) ?? "";
        if (f.Length == 0 || ExcludedFolders.Contains(f, StringComparer.OrdinalIgnoreCase)) return;
        ExcludedFolders.Add(f);
        NewFolder = "";
        SaveEngineSettings();
    }

    [RelayCommand]
    private void RemoveFolder(string? f)
    {
        if (f is null) return;
        ExcludedFolders.Remove(f);
        SaveEngineSettings();
    }

    [RelayCommand]
    private void AddExtension()
    {
        var e = NewExtension.Trim().TrimStart('*').TrimStart('.');
        if (NewExtension.Trim().EndsWith('*')) e = NewExtension.Trim();
        if (e.Length == 0 || ExcludedExtensions.Contains(e, StringComparer.OrdinalIgnoreCase)) return;
        ExcludedExtensions.Add(e);
        NewExtension = "";
        SaveEngineSettings();
    }

    [RelayCommand]
    private void RemoveExtension(string? e)
    {
        if (e is null) return;
        ExcludedExtensions.Remove(e);
        SaveEngineSettings();
    }

    [RelayCommand]
    private void RestoreDefaultExclusions()
    {
        if (!Dialogs.Confirm(Loc.T("Settings.DefaultsTitle"), Loc.T("Settings.DefaultsText"), Loc.T("Settings.RestoreDefaults"))) return;
        ExcludedFolders.Clear();
        foreach (var f in EngineSettings.DefaultExcludedFolders()) ExcludedFolders.Add(f);
        ExcludedExtensions.Clear();
        foreach (var e in EngineSettings.DefaultExcludedExtensions()) ExcludedExtensions.Add(e);
        SaveEngineSettings();
    }

    // ---------------- database

    [RelayCommand]
    private Task MoveDatabase() => RunBusy(async () =>
    {
        var folder = Shell.PickFolder(Loc.T("Settings.PickDbFolder"));
        if (folder is null) return;
        var target = Path.Combine(folder, "filetrace.db");
        if (!Dialogs.Confirm(Loc.T("Settings.MoveDbTitle"), Loc.F("Settings.MoveDbText", target), Loc.T("Settings.MoveDb"))) return;
        var r = await _env.SendCommandAsync(EngineCommands.MoveDatabase, target, timeoutSeconds: 600);
        if (r == "ok") { _env.ReloadDatabase(); Ok(Loc.T("Settings.DbMoved")); }
        else throw new InvalidOperationException(r ?? Loc.T("Drives.EngineNoAnswer"));
        RefreshInfo();
    });

    [RelayCommand]
    private Task Backup() => RunBusy(async () =>
    {
        var file = Shell.SaveFile(Loc.T("Settings.BackupTitle"), $"filetrace-yedek-{DateTime.Now:yyyyMMdd-HHmm}.db", "FileTrace DB (*.db)|*.db");
        if (file is null) return;
        await Task.Run(() => _env.Database.BackupTo(file));
        Ok(Loc.F("Settings.BackupDone", file));
    });

    [RelayCommand]
    private Task Restore() => RunBusy(async () =>
    {
        var file = Shell.OpenFile(Loc.T("Settings.RestoreTitle"), "FileTrace DB (*.db)|*.db", _env.Paths.BackupFolder);
        if (file is null) return;
        await Task.Run(() => TraceDatabase.ValidateDatabaseFile(file));
        if (!Dialogs.Confirm(Loc.T("Settings.RestoreTitle"), Loc.T("Settings.RestoreText"), Loc.T("Settings.Restore"), danger: true)) return;
        var r = await _env.SendCommandAsync(EngineCommands.RestoreDatabase, file, timeoutSeconds: 600);
        if (r == "ok") { _env.ReloadDatabase(); Ok(Loc.T("Settings.RestoreDone")); }
        else throw new InvalidOperationException(r ?? Loc.T("Drives.EngineNoAnswer"));
        RefreshInfo();
    });

    [RelayCommand]
    private Task Optimize() => RunBusy(async () =>
    {
        await Task.Run(() => _env.Database.Optimize(vacuum: true));
        RefreshInfo();
        Ok(Loc.T("Settings.Optimized"));
    });

    [RelayCommand]
    private Task CheckIntegrity() => RunBusy(async () =>
    {
        var r = await Task.Run(_env.Database.IntegrityCheck);
        if (r == "ok") Ok(Loc.T("Settings.IntegrityOk"));
        else { Message = Loc.F("Settings.IntegrityBad", r); MessageTone = "danger"; }
    });

    [RelayCommand]
    private void OpenDataFolder() => Shell.OpenFolder(_env.Paths.DataFolder);

    [RelayCommand]
    private void OpenLogs() => Shell.OpenFolder(_env.Paths.LogFolder);

    // ---------------- privacy

    [RelayCommand]
    private Task DeleteFolderHistory() => RunBusy(async () =>
    {
        var folder = Shell.PickFolder(Loc.T("Settings.PickPrivacyFolder"));
        if (folder is null) return;
        var (root, rel) = Core.PathUtil.SplitRoot(folder);
        var vol = _volumes.All().FirstOrDefault(v => string.Equals(v.MountPoint, root, StringComparison.OrdinalIgnoreCase))
                  ?? throw new InvalidOperationException(Loc.F("Folders.UnknownDrive", root));
        if (!Dialogs.Confirm(Loc.T("Settings.DeleteFolderTitle"), Loc.F("Settings.DeleteFolderText", folder), Loc.T("Common.Delete"), danger: true)) return;
        var n = await Task.Run(() => new TraceMaintenance(_env.Database).DeleteHistoryUnder(vol.Id, rel));
        Ok(Loc.F("Settings.DeletedFolderHistory", n));
    });

    [RelayCommand]
    private Task DeleteAllHistory() => RunBusy(async () =>
    {
        if (!Dialogs.Confirm(Loc.T("Settings.DeleteAllTitle"), Loc.T("Settings.DeleteAllText"), Loc.T("Settings.DeleteAll"), danger: true)) return;
        await Task.Run(() => new TraceMaintenance(_env.Database).DeleteAllHistory());
        RefreshInfo();
        Ok(Loc.T("Settings.AllDeleted"));
    });

    // ---------------- import / export

    [RelayCommand]
    private Task ExportCsv() => RunBusy(async () =>
    {
        var file = Shell.SaveFile(Loc.T("Settings.ExportTitle"), $"filetrace-olaylar-{DateTime.Now:yyyyMMdd}.csv", "CSV (*.csv)|*.csv");
        if (file is null) return;
        var n = await Task.Run(() => new TraceMaintenance(_env.Database).ExportEventsCsv(file));
        Ok(Loc.F("Settings.Exported", n, file));
    });

    [RelayCommand]
    private Task ExportJson() => RunBusy(async () =>
    {
        var file = Shell.SaveFile(Loc.T("Settings.ExportTitle"), $"filetrace-dosyalar-{DateTime.Now:yyyyMMdd}.json", "JSON (*.json)|*.json");
        if (file is null) return;
        var n = await Task.Run(() => new TraceMaintenance(_env.Database).ExportFilesJson(file));
        Ok(Loc.F("Settings.Exported", n, file));
    });

    [RelayCommand]
    private void ExportSettings()
    {
        var file = Shell.SaveFile(Loc.T("Settings.ExportSettingsTitle"), "filetrace-ayarlar.json", "JSON (*.json)|*.json");
        if (file is null) return;
        try { _env.LoadSettings().Save(file); Ok(Loc.F("Settings.SettingsExported", file)); }
        catch (Exception ex) { Fail(ex); }
    }

    [RelayCommand]
    private async Task ImportSettings()
    {
        var file = Shell.OpenFile(Loc.T("Settings.ImportSettingsTitle"), "JSON (*.json)|*.json");
        if (file is null) return;
        try
        {
            var s = JsonSerializer.Deserialize<EngineSettings>(await File.ReadAllTextAsync(file), EngineSettings.JsonOptions)
                    ?? throw new InvalidDataException(Loc.T("Settings.InvalidSettings"));
            _env.SaveSettings(s);
            await RefreshAsync();
            Ok(Loc.T("Settings.SettingsImported"));
        }
        catch (JsonException) { Fail(new InvalidDataException(Loc.T("Settings.InvalidSettings"))); }
        catch (Exception ex) { Fail(ex); }
    }

    [RelayCommand]
    private void OpenLicense() => Shell.OpenUrl(Path.Combine(_env.AppFolder, "LICENSE.txt"));
}
