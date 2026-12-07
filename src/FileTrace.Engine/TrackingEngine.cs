using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using FileTrace.Core;
using FileTrace.Core.Logging;
using FileTrace.Core.Model;
using FileTrace.Core.Settings;
using FileTrace.Data;

namespace FileTrace.Engine;

public sealed class EngineOptions
{
    /// <summary>"service" or "app" — reported to the UI.</summary>
    public string HostKind { get; init; } = "app";
    /// <summary>Restricts tracking to matching volumes (tests).</summary>
    public Func<VolumeInfo, bool>? VolumeFilter { get; init; }
    public TimeSpan BatchDelay { get; init; } = TimeSpan.FromMilliseconds(400);
    public bool EnableMaintenance { get; init; } = true;
    public bool WatchDataFolder { get; init; } = true;
    /// <summary>
    /// How often the volume list is compared with the last one. Device notifications cover drives arriving and
    /// leaving, but not a drive letter changed while the drive stays connected. Zero turns the check off.
    /// </summary>
    public TimeSpan VolumePollInterval { get; init; } = TimeSpan.FromSeconds(15);
}

public sealed record EngineStatus(string Host, string Version, int ProcessId, bool Elevated, DateTime StartedUtc, DateTime HeartbeatUtc);

/// <summary>
/// Coordinates tracking of all volumes: discovers volumes, starts the best tracker for each (USN journal,
/// watcher fallback), reacts to drive arrival/removal, processes UI commands, applies settings and maintenance.
/// </summary>
public sealed class TrackingEngine : IDisposable
{
    private readonly IPlatform _platform;
    private readonly AppPaths _paths;
    private readonly ILog _log;
    private readonly EngineOptions _options;
    private readonly Lock _lock = new();
    private readonly Dictionary<long, VolumeTracker> _trackers = new();
    private readonly Dictionary<long, IDisposable> _removalRegistrations = new();
    private readonly HashSet<long> _ejecting = new();
    private Timer? _volumePoll;
    private string? _volumeSignature;
    private TraceDatabase _db;
    private TraceStore _store;
    private TraceMaintenance _maintenance;
    private HashWorker? _hash;
    private volatile EngineSettings _settings;
    private IDisposable? _volumeSubscription;
    private FileSystemWatcher? _dataWatcher;
    private Timer? _maintenanceTimer;
    private Timer? _reconcileDebounce;
    private Timer? _signalDebounce;
    private bool _started;
    private readonly DateTime _startedUtc = DateTime.UtcNow;

    public TrackingEngine(IPlatform platform, AppPaths paths, TraceDatabase db, ILog log, EngineOptions? options = null)
    {
        _platform = platform;
        _paths = paths;
        _db = db;
        _log = log;
        _options = options ?? new EngineOptions();
        _store = new TraceStore(db);
        _maintenance = new TraceMaintenance(db);
        _settings = EngineSettings.Load(paths.SettingsFile);
    }

    public EngineSettings Settings => _settings;
    public TraceStore Store => _store;
    public TraceDatabase Database => _db;
    public static string Version => typeof(TrackingEngine).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0] ?? "1.0.0";

    /// <summary>Raised after the database was moved or restored (UI must reopen its queries).</summary>
    public event Action<TraceDatabase>? DatabaseReplaced;

    public IReadOnlyDictionary<long, VolumeTracker> Trackers
    {
        get { lock (_lock) return new Dictionary<long, VolumeTracker>(_trackers); }
    }

    public void Start()
    {
        lock (_lock)
        {
            if (_started) return;
            _started = true;
        }
        _log.Info($"FileTrace motoru başlatılıyor ({_options.HostKind}, sürüm {Version}, yönetici: {_platform.IsElevated}).");
        if (_db.RecoveryNote is not null)
            _store.AddGap(null, DateTime.UtcNow, DateTime.UtcNow, "database_recovered", _db.RecoveryNote);
        _hash = new HashWorker(_store, _log);
        _store.MarkAllVolumesDisconnected();
        WriteStatus();
        Reconcile();
        _volumeSubscription = _platform.SubscribeVolumeChanges(RequestReconcile);
        if (_options.VolumePollInterval > TimeSpan.Zero)
            _volumePoll = new Timer(_ => PollVolumes(), null, _options.VolumePollInterval, _options.VolumePollInterval);
        if (_options.WatchDataFolder) WatchDataFolder();
        if (_options.EnableMaintenance)
            _maintenanceTimer = new Timer(_ => MaintenanceTick(), null, TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(30));
        ProcessCommands();
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (!_started) return;
            _started = false;
        }
        _log.Info("FileTrace motoru durduruluyor.");
        _volumeSubscription?.Dispose();
        _volumePoll?.Dispose();
        _dataWatcher?.Dispose();
        _maintenanceTimer?.Dispose();
        _reconcileDebounce?.Dispose();
        _signalDebounce?.Dispose();
        StopAllTrackers(markDisconnected: true);
        _hash?.Dispose();
        try { _store.SetMeta("engine.stopped", DateTime.UtcNow.ToString("O")); } catch { }
    }

    public void Dispose()
    {
        Stop();
        _store.Dispose();
    }

    // ------------------------------------------------------------------ volumes

    public void RequestReconcile()
    {
        _reconcileDebounce?.Dispose();
        _reconcileDebounce = new Timer(_ => { try { Reconcile(); } catch (Exception ex) { _log.Error("Sürücü eşitleme hatası.", ex); } }, null, 1500, Timeout.Infinite);
    }

    /// <summary>Matches the platform's volumes with the database and starts/stops trackers.</summary>
    public void Reconcile()
    {
        lock (_lock)
        {
            if (!_started) return;
            var now = DateTime.UtcNow;
            var settings = _settings;
            var present = PresentVolumes();
            _volumeSignature = Signature(present);
            var known = new TraceQueries(_db).GetVolumes().ToDictionary(v => v.VolumeKey);
            var presentIds = new HashSet<long>();

            foreach (var info in present)
            {
                var isNew = !known.TryGetValue(info.VolumeKey, out var before);
                var rec = _store.UpsertVolume(info, now);
                presentIds.Add(rec.Id);
                if (isNew)
                {
                    if (!settings.AutoTrackNewVolumes)
                    {
                        _store.SetVolumeTrackingEnabled(rec.Id, false);
                        rec = rec with { TrackingEnabled = false };
                    }
                    _log.Info($"Yeni sürücü algılandı: {info.MountPoint} ({info.FileSystem}).");
                }
                if (isNew || before is { IsConnected: false })
                    _store.AddSystemEvent(rec.Id, FileEventKind.VolumeConnected, now, info.MountPoint);

                if (_trackers.TryGetValue(rec.Id, out var existing))
                {
                    var mountChanged = !string.Equals(existing.Info.MountPoint, info.MountPoint, StringComparison.OrdinalIgnoreCase);
                    if (!rec.TrackingEnabled || mountChanged)
                    {
                        StopTracker(rec.Id);
                    }
                    else continue;
                }
                if (_ejecting.Contains(rec.Id)) continue;
                if (!rec.TrackingEnabled)
                {
                    _store.SetVolumeState(rec.Id, connected: true, mode: TrackingMode.None, status: VolumeStatus.Disabled, clearDetail: true, lastSeen: now);
                    continue;
                }
                StartTracker(rec, info);
            }

            foreach (var id in _trackers.Keys.Where(id => !presentIds.Contains(id)).ToList())
            {
                StopTracker(id);
                MarkDisconnected(id, now);
            }
            foreach (var v in known.Values.Where(v => v.IsConnected && !presentIds.Contains(v.Id)))
                MarkDisconnected(v.Id, now);
        }
    }

    private List<VolumeInfo> PresentVolumes() => _platform.GetVolumes()
        .Where(v => v.DriveKind is DriveKind.Fixed or DriveKind.Removable && !string.IsNullOrEmpty(v.MountPoint))
        .Where(v => _options.VolumeFilter?.Invoke(v) ?? true)
        .ToList();

    private static string Signature(IEnumerable<VolumeInfo> volumes) =>
        string.Join("|", volumes.Select(v => v.VolumeKey + "=" + v.MountPoint?.ToUpperInvariant()).Order(StringComparer.Ordinal));

    /// <summary>Reconciles when a drive appeared, disappeared or got another letter since the last reconcile.</summary>
    private void PollVolumes()
    {
        try
        {
            if (!_started) return;
            var sig = Signature(PresentVolumes());
            if (sig == _volumeSignature) return;
            _log.Debug("Sürücü listesi değişti; yeniden eşitleniyor.");
            Reconcile();
        }
        catch (Exception ex) { _log.Warn("Sürücü listesi kontrol edilemedi.", ex); }
    }

    private void MarkDisconnected(long id, DateTime now)
    {
        _store.SetVolumeState(id, connected: false, status: VolumeStatus.Disconnected, clearDetail: true);
        _store.AddSystemEvent(id, FileEventKind.VolumeDisconnected, now);
        _ejecting.Remove(id);
        if (_removalRegistrations.Remove(id, out var reg)) reg.Dispose();
    }

    private TrackerContext CreateContext() => new()
    {
        Platform = _platform,
        Store = _store,
        Maintenance = _maintenance,
        Log = _log,
        Settings = () => _settings,
        HashRequest = (vol, full, rel) => _hash?.Enqueue(vol, full, rel),
        BatchDelay = _options.BatchDelay,
    };

    private void StartTracker(VolumeRecord rec, VolumeInfo info, bool forceWatcher = false, string? limitedReason = null)
    {
        VolumeTracker tracker = info.IsNtfs && !forceWatcher
            ? new UsnTracker(CreateContext(), rec, info)
            : new WatcherTracker(CreateContext(), rec, info, limitedReason);
        tracker.Exited += OnTrackerExited;
        _trackers[rec.Id] = tracker;
        if (!_removalRegistrations.ContainsKey(rec.Id))
        {
            var reg = _platform.RegisterRemovalNotification(info,
                onQueryRemove: () => OnQueryRemove(rec.Id),
                onRemoveFailed: () => OnRemoveFailed(rec.Id),
                onRemoved: RequestReconcile);
            if (reg is not null) _removalRegistrations[rec.Id] = reg;
        }
        _log.Info($"{info.MountPoint}: takip başlatılıyor ({tracker.Mode}).");
        tracker.Start();
    }

    private void OnTrackerExited(VolumeTracker tracker, TrackerExit exit, Exception? ex)
    {
        // Runs on the tracker thread: switch to a thread pool thread to avoid joining ourselves.
        ThreadPool.QueueUserWorkItem(_ =>
        {
            lock (_lock)
            {
                if (!_started) return;
                if (!_trackers.TryGetValue(tracker.Volume.Id, out var current) || !ReferenceEquals(current, tracker)) return;
                _trackers.Remove(tracker.Volume.Id);
                var rec = _store.GetVolume(tracker.Volume.Id);
                if (rec is null) return;
                switch (exit)
                {
                    case TrackerExit.Unauthorized:
                        StartTracker(rec, tracker.Info, forceWatcher: true, limitedReason: "admin_required");
                        break;
                    case TrackerExit.NotSupported:
                        StartTracker(rec, tracker.Info, forceWatcher: true,
                            limitedReason: ex?.Message == "journal_inactive" ? "journal_inactive" : "usn_not_supported");
                        break;
                    case TrackerExit.VolumeGone:
                        RequestReconcile();
                        break;
                    case TrackerExit.Failed:
                        _store.SetVolumeState(rec.Id, status: VolumeStatus.Error, detail: ex?.Message);
                        // Retry later with full re-initialisation; record the interruption as a gap.
                        var failedAt = DateTime.UtcNow;
                        new Timer(_ =>
                        {
                            lock (_lock)
                            {
                                if (!_started || _trackers.ContainsKey(rec.Id)) return;
                                var fresh = _store.GetVolume(rec.Id);
                                if (fresh is { IsConnected: true, TrackingEnabled: true })
                                {
                                    if (tracker.Mode == TrackingMode.Watcher)
                                        _store.AddGap(rec.Id, failedAt, DateTime.UtcNow, "tracker_error", ex?.Message);
                                    StartTracker(fresh, tracker.Info, tracker.Mode == TrackingMode.Watcher);
                                }
                            }
                        }, null, TimeSpan.FromMinutes(1), Timeout.InfiniteTimeSpan);
                        break;
                }
            }
        });
    }

    private void OnQueryRemove(long id)
    {
        // Must release every handle synchronously, otherwise Windows reports the drive as "in use".
        lock (_lock)
        {
            _ejecting.Add(id);
            StopTracker(id);
            _store.SetVolumeState(id, status: VolumeStatus.Disconnected, detail: "ejecting", lastSeen: DateTime.UtcNow);
            _log.Info("Sürücü çıkarılıyor; takip güvenli şekilde durduruldu.");
        }
    }

    private void OnRemoveFailed(long id)
    {
        lock (_lock) _ejecting.Remove(id);
        RequestReconcile();
    }

    private void StopTracker(long id)
    {
        if (!_trackers.Remove(id, out var t)) return;
        t.Exited -= OnTrackerExited;
        t.Stop();
    }

    private void StopAllTrackers(bool markDisconnected)
    {
        lock (_lock)
        {
            foreach (var id in _trackers.Keys.ToList())
            {
                StopTracker(id);
                if (markDisconnected) _store.SetVolumeState(id, connected: false, lastSeen: DateTime.UtcNow);
            }
            foreach (var r in _removalRegistrations.Values) r.Dispose();
            _removalRegistrations.Clear();
        }
    }

    // ------------------------------------------------------------------ settings, commands

    private void WatchDataFolder()
    {
        try
        {
            _dataWatcher = new FileSystemWatcher(_paths.DataFolder)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            };
            FileSystemEventHandler h = (_, e) =>
            {
                var name = Path.GetFileName(e.FullPath);
                if (name.Equals(Path.GetFileName(_paths.SettingsFile), StringComparison.OrdinalIgnoreCase) ||
                    name.Equals(Path.GetFileName(_paths.SignalFile), StringComparison.OrdinalIgnoreCase))
                    OnSignal();
            };
            _dataWatcher.Changed += h;
            _dataWatcher.Created += h;
            _dataWatcher.Renamed += (sender, e) => h(sender!, e);
            _dataWatcher.EnableRaisingEvents = true;
        }
        catch (Exception ex)
        {
            _log.Warn("Veri klasörü izlenemiyor; ayar değişiklikleri yeniden başlatmada uygulanacak.", ex);
        }
    }

    /// <summary>Called when settings.json or the signal file changed (debounced).</summary>
    public void OnSignal()
    {
        _signalDebounce?.Dispose();
        _signalDebounce = new Timer(_ =>
        {
            try
            {
                ReloadSettings();
                ProcessCommands();
            }
            catch (Exception ex) { _log.Error("Komut işlenemedi.", ex); }
        }, null, 300, Timeout.Infinite);
    }

    public void ReloadSettings()
    {
        var fresh = EngineSettings.Load(_paths.SettingsFile);
        var old = _settings;
        if (JsonSerializer.Serialize(fresh, EngineSettings.JsonOptions) == JsonSerializer.Serialize(old, EngineSettings.JsonOptions)) return;
        _settings = fresh;
        if (_log is FileLog fl)
        {
            fl.RedactPaths = fresh.RedactPathsInLogs;
            fl.MinLevel = Enum.TryParse<LogLevel>(fresh.LogLevel, out var lvl) ? lvl : LogLevel.Information;
        }
        _log.Info("Ayarlar yeniden yüklendi.");
        if (old.AutoTrackNewVolumes != fresh.AutoTrackNewVolumes || old.SnapshotNonNtfsDrives != fresh.SnapshotNonNtfsDrives)
            Reconcile();
    }

    public void ProcessCommands()
    {
        foreach (var (id, kind, arg) in _store.TakePendingCommands())
        {
            string result;
            try
            {
                result = Execute(kind, arg);
            }
            catch (Exception ex)
            {
                _log.Error($"Komut başarısız: {kind}", ex);
                result = "error:" + ex.Message;
            }
            try { _store.CompleteCommand(id, result); } catch (Exception ex) { _log.Warn("Komut sonucu yazılamadı.", ex); }
        }
    }

    private string Execute(string kind, string? arg)
    {
        switch (kind)
        {
            case EngineCommands.Reconcile:
                Reconcile();
                return "ok";
            case EngineCommands.Rescan:
            {
                var id = long.Parse(arg!);
                lock (_lock) StopTracker(id);
                _store.ResetJournalCursor(id);
                Reconcile();
                return "ok";
            }
            case EngineCommands.CreateJournal:
            {
                var id = long.Parse(arg!);
                var info = _platform.GetVolumes().FirstOrDefault(v => v.VolumeKey == _store.GetVolume(id)?.VolumeKey)
                           ?? throw new InvalidOperationException("Sürücü bağlı değil.");
                using (var vol = _platform.OpenUsnVolume(info))
                    vol.Create(32UL * 1024 * 1024, 8UL * 1024 * 1024);
                lock (_lock) StopTracker(id);
                Reconcile();
                return "ok";
            }
            case EngineCommands.Retention:
                return "ok:" + _maintenance.ApplyRetention(_settings.RetentionDays);
            case EngineCommands.Backup:
                return "ok:" + _db.Backup(_paths.BackupFolder);
            case EngineCommands.Optimize:
                _db.Optimize(vacuum: true);
                return "ok";
            case EngineCommands.DeleteAll:
                _maintenance.DeleteAllHistory();
                return "ok";
            case EngineCommands.MoveDatabase:
                ReplaceDatabase(() => _db.MoveTo(arg!, _paths.BackupFolder), newLocation: arg);
                return "ok";
            case EngineCommands.RestoreDatabase:
                ReplaceDatabase(() => { _db.RestoreFrom(arg!); return TraceDatabase.Open(_db.FilePath, _log, _paths.BackupFolder); }, newLocation: null);
                return "ok";
            default:
                return "error:unknown_command";
        }
    }

    private void ReplaceDatabase(Func<TraceDatabase> replace, string? newLocation)
    {
        lock (_lock)
        {
            StopAllTrackers(markDisconnected: false);
            _hash?.Dispose();
            _store.Dispose();
            try
            {
                _db = replace();
                if (newLocation is not null)
                {
                    if (string.Equals(Path.GetFullPath(newLocation), Path.GetFullPath(_paths.DefaultDatabasePath), StringComparison.OrdinalIgnoreCase))
                        File.Delete(_paths.DatabaseLocatorFile);
                    else
                        File.WriteAllText(_paths.DatabaseLocatorFile, Path.GetFullPath(newLocation));
                }
            }
            finally
            {
                _store = new TraceStore(_db);
                _maintenance = new TraceMaintenance(_db);
                _hash = new HashWorker(_store, _log);
            }
        }
        DatabaseReplaced?.Invoke(_db);
        _store.MarkAllVolumesDisconnected();
        WriteStatus();
        Reconcile();
    }

    // ------------------------------------------------------------------ maintenance

    private void WriteStatus()
    {
        var status = new EngineStatus(_options.HostKind, Version, Environment.ProcessId, _platform.IsElevated, _startedUtc, DateTime.UtcNow);
        _store.SetMeta("engine.status", JsonSerializer.Serialize(status));
    }

    public void MaintenanceTick()
    {
        try
        {
            WriteStatus();
            var now = DateTime.UtcNow;
            if (DateTime.TryParse(_store.GetMeta("maintenance.retention"), null, System.Globalization.DateTimeStyles.RoundtripKind, out var lastRetention) is false
                || now - lastRetention > TimeSpan.FromDays(1))
            {
                var n = _maintenance.ApplyRetention(_settings.RetentionDays);
                _store.SetMeta("maintenance.retention", now.ToString("O"));
                if (n > 0) _log.Info($"Saklama süresi uygulandı: {n} kayıt silindi.");
            }
            if (DateTime.TryParse(_store.GetMeta("maintenance.backup"), null, System.Globalization.DateTimeStyles.RoundtripKind, out var lastBackup) is false
                || now - lastBackup > TimeSpan.FromDays(7))
            {
                _db.Backup(_paths.BackupFolder);
                _store.SetMeta("maintenance.backup", now.ToString("O"));
                _db.Optimize(vacuum: false);
            }
        }
        catch (Exception ex)
        {
            _log.Warn("Bakım görevi başarısız.", ex);
        }
    }

    /// <summary>Blocks until every started tracker finished initialisation (tests and diagnostics).</summary>
    public bool WaitUntilReady(TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            var all = true;
            foreach (var t in Trackers.Values)
            {
                var ready = t switch { UsnTracker u => u.Ready, WatcherTracker w => w.Ready, _ => null };
                if (ready is not null && !ready.IsSet) { all = false; break; }
            }
            if (all) return true;
            Thread.Sleep(25);
        }
        return false;
    }
}

public static class EngineCommands
{
    public const string Reconcile = "reconcile";
    public const string Rescan = "rescan";
    public const string CreateJournal = "create-journal";
    public const string Retention = "retention";
    public const string Backup = "backup";
    public const string Optimize = "optimize";
    public const string DeleteAll = "delete-all";
    public const string MoveDatabase = "move-db";
    public const string RestoreDatabase = "restore-db";

    /// <summary>Queues a command for the engine (service or in-process) and wakes it up through the signal file.</summary>
    public static long Send(TraceDatabase db, AppPaths paths, string kind, string? arg = null)
    {
        long id;
        using (var store = new TraceStore(db)) id = store.EnqueueCommand(kind, arg);
        try { File.WriteAllText(paths.SignalFile, DateTime.UtcNow.ToString("O")); } catch { }
        return id;
    }
}
