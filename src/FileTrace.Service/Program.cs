using System.ServiceProcess;
using FileTrace.Core;
using FileTrace.Core.Logging;
using FileTrace.Core.Settings;
using FileTrace.Data;
using FileTrace.Engine;
using FileTrace.Platform.Windows;

namespace FileTrace.Service;

/// <summary>
/// FileTrace background service. Runs as LocalSystem so that the NTFS change journal can be read without
/// elevating the user interface. Data is stored in %ProgramData%\FileTrace.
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

    public static int Main(string[] args)
    {
        try
        {
            if (args.Contains("--install"))
            {
                var i = Array.IndexOf(args, "--description");
                return ServiceInstaller.Install(i >= 0 && i + 1 < args.Length ? args[i + 1] : "FileTrace");
            }
            if (args.Contains("--uninstall")) return ServiceInstaller.Uninstall();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        if (args.Contains("--console"))
        {
            // Diagnostic mode: run the engine in the foreground (requires administrator rights for USN access).
            var folderArg = Array.IndexOf(args, "--data");
            var folder = folderArg >= 0 && folderArg + 1 < args.Length ? args[folderArg + 1] : AppPaths.MachineDataFolder;
            var svc = new FileTraceService();
            svc.StartEngine(folder);
            Console.WriteLine($"FileTrace motoru çalışıyor (veri: {folder}). Durdurmak için Enter'a basın.");
            Console.ReadLine();
            svc.StopEngine();
            return 0;
        }
        Run(new FileTraceService());
        return 0;
    }
}
