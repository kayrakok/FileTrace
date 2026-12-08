using System.IO;
using System.Windows;
using System.Windows.Threading;
using QuickFlow.App.Infrastructure;
using QuickFlow.App.Views;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Localization;

namespace QuickFlow.App;

public partial class App : Application
{
    private SingleInstance? _instance;
    private AppServices? _services;
    private LauncherWindow? _launcher;
    private MainWindow? _studio;

    public const string PendingRestoreFolder = "restore-pending";
    private bool _restart;
    private StartupOptions? _options;

    public static AppServices Services => ((App)Current)._services!;

    public sealed record StartupOptions(string? DataDir, bool Minimized, string? Command, string? SmokeTestDir);

    public static StartupOptions ParseArgs(string[] args)
    {
        string? dataDir = null, command = null, smoke = null;
        var minimized = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--data-dir" when i + 1 < args.Length: dataDir = args[++i]; break;
                case "--minimized": minimized = true; break;
                case "--show": command = "show"; break;
                case "--settings": command = "settings"; break;
                case "--studio": command = "studio"; break;
                case "--quit": command = "quit"; break;
                case "--smoke-test" when i + 1 < args.Length: smoke = args[++i]; break;
            }
        }
        return new StartupOptions(dataDir, minimized, command, smoke);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var opts = _options = ParseArgs(e.Args);

        // A smoke test runs isolated from a real installation (own mutex and data folder).
        _instance = new SingleInstance(opts.SmokeTestDir is null ? null : "-smoke-" + Environment.ProcessId);
        if (!_instance.IsFirst)
        {
            SingleInstance.SendToRunning(opts.Command ?? "show");
            _instance.Dispose();
            _instance = null;
            Shutdown(0);
            return;
        }
        if (opts.Command == "quit")
        {
            Shutdown(0);
            return;
        }

        DispatcherUnhandledException += OnUiException;
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log.Error("Unhandled", ex.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, ex) => { Log.Error("Unobserved task", ex.Exception); ex.SetObserved(); };

        try
        {
            var dataDir = opts.SmokeTestDir is not null ? Path.Combine(opts.SmokeTestDir, "data") : opts.DataDir;
            var paths = AppPaths.Resolve(dataDir);
            ApplyPendingRestore(paths);
            _services = new AppServices(paths);
            Log.Info($"QuickFlow {AppServices.Version} starting (data: {_services.Paths.DataDir}, portable: {_services.Paths.IsPortable})");
            _services.LauncherFactory = () => _launcher!;
            _services.StudioOpener = ShowStudio;
            _services.QuitHandler = Quit;
            _services.StartUi();

            _launcher = new LauncherWindow(_services);
            _launcher.Prepare();
            _services.Hotkey!.Pressed += (_, _) => _launcher.Toggle();

            _instance.CommandReceived += cmd => Dispatcher.BeginInvoke(() =>
            {
                switch (cmd)
                {
                    case "show": _launcher.ShowLauncher(); break;
                    case "settings": ShowStudio(ToolId.Settings, null); break;
                    case "studio": ShowStudio(ToolId.Home, null); break;
                    case "quit": Quit(); break;
                }
            });
            _instance.StartListening();

            if (opts.SmokeTestDir is not null)
            {
                _ = SmokeTest.RunAsync(_services, _launcher, ShowStudio, () => _studio, opts.SmokeTestDir);
                return;
            }

            if (_services.HotkeyStatus != HotkeyRegistration.Ok)
            {
                _services.Notify(L.T("hotkey.conflictTitle"), L.F("hotkey.conflictBody", _services.Settings.Hotkey));
                ShowStudio(ToolId.Settings, "hotkey");
            }
            else if (!_services.Settings.FirstRunCompleted)
            {
                var s = _services.Settings.Clone();
                s.FirstRunCompleted = true;
                _services.SaveSettings(s);
                ShowStudio(ToolId.Home, "welcome");
            }
            else if (opts.Command == "settings") ShowStudio(ToolId.Settings, null);
            else if (opts.Command == "studio") ShowStudio(ToolId.Home, null);
            else if (!opts.Minimized) _launcher.ShowLauncher();
        }
        catch (Exception ex)
        {
            Log.Error("Startup failed", ex);
            MessageBox.Show(L.T("error.startup") + "\n\n" + ex.Message, "QuickFlow", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    /// <summary>A restore chosen in Settings is applied here, before the database is opened.</summary>
    private static void ApplyPendingRestore(AppPaths paths)
    {
        var pending = Path.Combine(paths.DataDir, PendingRestoreFolder);
        if (!Directory.Exists(pending)) return;
        try
        {
            Data.BackupService.ApplyStaged(pending, paths.DatabasePath, paths.SettingsPath);
            Log.Init(paths.LogDir);
            Log.Info("Backup restored");
        }
        catch (Exception ex)
        {
            Log.Init(paths.LogDir);
            Log.Error("Restore failed", ex);
        }
        finally
        {
            try { if (Directory.Exists(pending)) Directory.Delete(pending, true); } catch { }
        }
    }

    /// <summary>Quits and starts a new instance (after a restore or a data folder change).</summary>
    public void Restart()
    {
        _restart = true;
        Quit();
    }

    private System.Diagnostics.ProcessStartInfo RestartStartInfo()
    {
        var psi = new System.Diagnostics.ProcessStartInfo(AppPaths.ExePath) { UseShellExecute = false };
        psi.ArgumentList.Add("--studio");
        if (_options?.DataDir is { } dir)
        {
            psi.ArgumentList.Add("--data-dir");
            psi.ArgumentList.Add(dir);
        }
        return psi;
    }

    public void ShowStudio(ToolId tool, string? argument)
    {
        if (_services is null) return;
        _launcher?.HideLauncher();
        if (_studio is null)
        {
            _studio = new MainWindow(_services);
            _studio.Closed += (_, _) => _studio = null;
        }
        _studio.Navigate(tool, argument);
        if (!_studio.IsVisible) _studio.Show();
        if (_studio.WindowState == WindowState.Minimized) _studio.WindowState = WindowState.Normal;
        _studio.Activate();
        Native.ForceForeground(new System.Windows.Interop.WindowInteropHelper(_studio).Handle);
    }

    private void OnUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("UI exception", e.Exception);
        e.Handled = true;
        try
        {
            ConfirmDialog.Info(null, L.T("error.title"), L.T("error.unexpected") + "\n\n" + e.Exception.Message);
        }
        catch { }
    }

    public void Quit() => Quit(0);

    public void Quit(int exitCode)
    {
        try
        {
            _launcher?.Close();
            _studio?.Close();
            _services?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Error("Shutdown", ex);
        }
        Log.Info("QuickFlow stopped");
        _instance?.Dispose();
        _instance = null;
        if (_restart)
        {
            try
            {
                System.Diagnostics.Process.Start(RestartStartInfo());
            }
            catch (Exception ex)
            {
                Log.Error("Restart", ex);
            }
        }
        Shutdown(exitCode);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
