using System.Diagnostics;
using System.IO;
using System.ServiceProcess;
using System.Text.Json;
using FileTrace.Core;
using FileTrace.Core.Logging;
using FileTrace.Core.Settings;
using FileTrace.Data;
using FileTrace.Engine;
using FileTrace.Platform.Windows;
using Microsoft.Win32;

namespace FileTrace.App.Services;

public enum HostMode { Service, InProcess, ReadOnly }

public enum ServiceState { NotInstalled, Running, Stopped, Unknown }

/// <summary>
/// Decides where data lives and who tracks (Windows service vs. in-process engine), and owns the database handle.
/// </summary>
public sealed class AppEnvironment : IDisposable
{
    public AppPaths Paths { get; private set; } = null!;
    public HostMode Mode { get; private set; }
    public bool IsPortable { get; private set; }
    public bool IsElevated => WindowsPlatform.IsRunningElevated;
    public TraceDatabase Database { get; private set; } = null!;
    public TraceQueries Queries { get; private set; } = null!;
    public TrackingEngine? Engine { get; private set; }
    public FileLog Log { get; private set; } = null!;
    public string AppFolder { get; } = AppContext.BaseDirectory;
    public event Action? DatabaseChanged;

    public static bool IsServiceInstalled()
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{AppPaths.ServiceName}");
        return key is not null;
    }

    public ServiceState GetServiceState()
    {
        if (!IsServiceInstalled()) return ServiceState.NotInstalled;
        try
        {
            using var sc = new ServiceController(AppPaths.ServiceName);
            return sc.Status == ServiceControllerStatus.Running ? ServiceState.Running : ServiceState.Stopped;
        }
        catch { return ServiceState.Unknown; }
    }

    public void Initialize(string? dataDirOverride, bool noEngine)
    {
        string folder;
        if (dataDirOverride is not null)
        {
            folder = dataDirOverride;
            Mode = noEngine ? HostMode.ReadOnly : HostMode.InProcess;
        }
        else if (AppPaths.PortableDataFolder(AppFolder) is string portable)
        {
            // A portable copy always keeps its own data, even if the installed service exists on this machine.
            IsPortable = true;
            folder = portable;
            Mode = noEngine ? HostMode.ReadOnly : HostMode.InProcess;
        }
        else if (IsServiceInstalled())
        {
            folder = AppPaths.MachineDataFolder;
            Mode = HostMode.Service;
        }
        else
        {
            folder = AppPaths.UserDataFolder;
            Mode = noEngine ? HostMode.ReadOnly : HostMode.InProcess;
        }
        Paths = new AppPaths(folder);
        Directory.CreateDirectory(Paths.DataFolder);
        var settings = EngineSettings.Load(Paths.SettingsFile);
        if (!File.Exists(Paths.SettingsFile) && Mode != HostMode.Service) settings.Save(Paths.SettingsFile);
        Log = new FileLog(Paths.LogFolder, "app", Enum.TryParse<LogLevel>(settings.LogLevel, out var l) ? l : LogLevel.Information, settings.RedactPathsInLogs);
        OpenDatabase();
        if (Mode == HostMode.InProcess) StartEngine();
    }

    private void OpenDatabase()
    {
        Database = TraceDatabase.Open(Paths.DatabasePath, Log, Paths.BackupFolder);
        Queries = new TraceQueries(Database);
    }

    private void StartEngine()
    {
        Engine = new TrackingEngine(new WindowsPlatform(), Paths, Database, Log, new EngineOptions { HostKind = IsPortable ? "portable" : "app" });
        Engine.DatabaseReplaced += db =>
        {
            Database = db;
            Queries = new TraceQueries(db);
            DatabaseChanged?.Invoke();
        };
        Task.Run(() =>
        {
            try { Engine.Start(); }
            catch (Exception ex) { Log.Error("Motor başlatılamadı.", ex); }
        });
    }

    /// <summary>Re-opens the database after the service moved or restored it.</summary>
    public void ReloadDatabase()
    {
        if (Mode == HostMode.InProcess) return; // engine event handles it
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        OpenDatabase();
        DatabaseChanged?.Invoke();
    }

    public EngineSettings LoadSettings() => EngineSettings.Load(Paths.SettingsFile);

    public void SaveSettings(EngineSettings settings)
    {
        settings.Sanitize().Save(Paths.SettingsFile);
        Log.RedactPaths = settings.RedactPathsInLogs;
        Log.MinLevel = Enum.TryParse<LogLevel>(settings.LogLevel, out var l) ? l : LogLevel.Information;
        Engine?.OnSignal();
    }

    public long SendCommand(string kind, string? arg = null)
    {
        var id = EngineCommands.Send(Database, Paths, kind, arg);
        Engine?.OnSignal();
        return id;
    }

    /// <summary>Sends a command and waits for the engine's answer.</summary>
    public async Task<string?> SendCommandAsync(string kind, string? arg = null, int timeoutSeconds = 120)
    {
        var id = await Task.Run(() => SendCommand(kind, arg));
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < timeoutSeconds)
        {
            await Task.Delay(300);
            var r = await Task.Run(() => { try { return Queries.GetCommand(id); } catch { return null; } });
            if (r is { Done: true }) return r.Value.Result;
        }
        return null;
    }

    public EngineStatus? GetEngineStatus()
    {
        try
        {
            var json = Queries.GetMeta("engine.status");
            return json is null ? null : JsonSerializer.Deserialize<EngineStatus>(json);
        }
        catch { return null; }
    }

    /// <summary>Starts the Windows service (asks for elevation through UAC).</summary>
    public bool StartServiceElevated()
    {
        try
        {
            var p = Process.Start(new ProcessStartInfo("sc.exe", $"start {AppPaths.ServiceName}") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
            p?.WaitForExit(15000);
            return true;
        }
        catch { return false; }
    }

    /// <summary>Restarts the app elevated (portable mode: enables full journal tracking).</summary>
    public bool RestartElevated()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--elevated-restart") { UseShellExecute = true, Verb = "runas" });
            return true;
        }
        catch { return false; }
    }

    public void Dispose()
    {
        try { Engine?.Dispose(); } catch { }
        Log?.Dispose();
    }
}
