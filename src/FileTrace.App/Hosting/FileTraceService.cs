using System.IO;
using System.ServiceProcess;
using FileTrace.Core;
using FileTrace.Core.Logging;
using FileTrace.Core.Settings;
using FileTrace.Data;
using FileTrace.Engine;
using FileTrace.Platform.Windows;

namespace FileTrace.App.Hosting;

/// <summary>
/// FileTrace background service, hosted by FileTrace.exe when it is started with <c>--service</c>. Runs as LocalSystem
/// so that the NTFS change journal can be read without elevating the user interface. Data is stored in
/// %ProgramData%\FileTrace.
/// </summary>
public sealed class FileTraceService : ServiceBase
{
    private TrackingEngine? _engine;
    private FileLog? _log;

    public FileTraceService()
    {
        ServiceName = AppPaths.ServiceName;
        CanShutdown = true;
        CanStop = true;
        AutoLog = true;
    }

    protected override void OnStart(string[] args) => StartEngine(AppPaths.MachineDataFolder);

    public void StartEngine(string dataFolder)
    {
        var paths = new AppPaths(dataFolder);
        Directory.CreateDirectory(paths.DataFolder);
        var settings = EngineSettings.Load(paths.SettingsFile);
        if (!File.Exists(paths.SettingsFile)) settings.Save(paths.SettingsFile);
        _log = new FileLog(paths.LogFolder, "service",
            Enum.TryParse<LogLevel>(settings.LogLevel, out var lvl) ? lvl : LogLevel.Information, settings.RedactPathsInLogs);
        try
        {
            var db = TraceDatabase.Open(paths.DatabasePath, _log, paths.BackupFolder);
            _engine = new TrackingEngine(new WindowsPlatform(), paths, db, _log, new EngineOptions { HostKind = "service" });
            _engine.Start();
        }
        catch (Exception ex)
        {
            _log.Error("Servis başlatılamadı.", ex);
            throw;
        }
    }

    protected override void OnStop() => StopEngine();
    protected override void OnShutdown() => StopEngine();

    public void StopEngine()
    {
        try { _engine?.Dispose(); }
        catch (Exception ex) { _log?.Error("Servis durdurulurken hata.", ex); }
        _engine = null;
        _log?.Dispose();
        _log = null;
    }
}
