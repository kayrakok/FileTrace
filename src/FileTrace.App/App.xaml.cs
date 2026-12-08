using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FileTrace.App.Localization;
using FileTrace.Core.Logging;
using FileTrace.App.Services;
using FileTrace.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace FileTrace.App;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private EventWaitHandle? _activateEvent;
    private TrayIcon? _tray;
    private ServiceProvider? _services;
    private bool _exiting;
    private string? _screenshotFolder;

    public static new App Current => (App)Application.Current;
    public AppEnvironment Env { get; private set; } = null!;
    public UiSettings Ui { get; private set; } = null!;
    public MainWindow? Window { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        string? Arg(string name) { var i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        // Installer helpers: run as the signed-in user, change the per-user autostart entry and exit.
        if (args.Contains("--enable-autostart") || args.Contains("--disable-autostart"))
        {
            try
            {
                Autostart.Set(args.Contains("--enable-autostart"));
                var ui = UiSettings.Load();
                ui.AutostartChosen = true;
                ui.Save();
            }
            catch { }
            Shutdown();
            return;
        }
        // FileTrace.exe is also its own setup and uninstaller (see Installer).
        if (Installer.IsSetupCommand(args) || Installer.ShouldOfferSetup(args, AppContext.BaseDirectory, Installer.IsRunningInstalled))
        {
            var setupUi = UiSettings.Load();
            Loc.Instance.SetLanguage(setupUi.Language);
            ApplyTheme(setupUi.Theme);
            Shutdown(Installer.Run(args));
            return;
        }
        var screenshots = Arg("--screenshots");
        var background = args.Contains("--background");

        if (screenshots is null)
        {
            _singleInstance = new Mutex(true, @"Local\FileTrace.App.Instance", out var first);
            if (!first && !args.Contains("--elevated-restart"))
            {
                try { EventWaitHandle.OpenExisting(@"Local\FileTrace.App.Activate").Set(); } catch { }
                Shutdown();
                return;
            }
            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\FileTrace.App.Activate");
            var t = new Thread(() =>
            {
                while (_activateEvent.WaitOne())
                    Dispatcher.BeginInvoke(ShowMainWindow);
            }) { IsBackground = true };
            t.Start();
        }

        DispatcherUnhandledException += OnUnhandled;
        Ui = UiSettings.Load();
        if (screenshots is not null)
        {
            _screenshotFolder = screenshots;
            Ui.ReadOnly = true;
            Ui.RunInBackground = false;
            Directory.CreateDirectory(screenshots);
            BindingErrors.Start(Path.Combine(screenshots, "binding-errors.txt"));
        }
        if (Arg("--lang") is string lang) Ui.Language = lang;
        if (Arg("--theme") is string theme) Ui.Theme = theme;
        Loc.Instance.SetLanguage(Ui.Language);
        ApplyTheme(Ui.Theme);

        Env = new AppEnvironment();
        try
        {
            Env.Initialize(Arg("--data-dir"), args.Contains("--no-engine"));
        }
        catch (Exception ex)
        {
            if (_screenshotFolder is not null) File.WriteAllText(Path.Combine(_screenshotFolder, "error.txt"), ex.ToString());
            else Dialogs.Error("FileTrace", Loc.F("Startup.Failed", ex.Message));
            Shutdown(2);
            return;
        }

        var sc = new ServiceCollection();
        sc.AddSingleton(Env);
        sc.AddSingleton(Ui);
        sc.AddSingleton<VolumeCache>();
        sc.AddSingleton<MainViewModel>();
        sc.AddSingleton(sp => new Lazy<MainViewModel>(sp.GetRequiredService<MainViewModel>));
        sc.AddSingleton<PageViewModel, OverviewViewModel>();
        sc.AddSingleton<PageViewModel, FindViewModel>();
        sc.AddSingleton<PageViewModel, TimelineViewModel>();
        sc.AddSingleton<PageViewModel, FoldersViewModel>();
        sc.AddSingleton<PageViewModel, DeletedViewModel>();
        sc.AddSingleton<PageViewModel, DrivesViewModel>();
        sc.AddSingleton<PageViewModel, SettingsViewModel>();
        _services = sc.BuildServiceProvider();

        var vm = _services.GetRequiredService<MainViewModel>();
        Window = new MainWindow(vm, Ui);
        MainWindow = Window;
        await vm.Navigate("Overview");
        vm.Start();

        if (screenshots is not null)
        {
            await CaptureScreenshots(vm, screenshots);
            return;
        }

        // Start with Windows in the background (tray only, no window) unless the user turned it off.
        if (!Env.IsPortable)
        {
            try { Autostart.EnsureOnStartup(Ui); } catch (Exception ex) { Env.Log?.Error("Autostart.", ex); }
        }

        _tray = new TrayIcon(ShowMainWindow, () => { ShowMainWindow(); _ = vm.Navigate("Find"); }, ExitApplication);
        vm.Notify += (title, text) => _tray?.ShowBalloon(title, text);
        if (!background) ShowMainWindow();
        if (!Ui.FirstRunCompleted)
        {
            Ui.FirstRunCompleted = true;
            Ui.Save();
        }
    }

    public void ShowMainWindow()
    {
        if (Window is null) return;
        if (!Window.IsVisible) Window.Show();
        if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal;
        Window.Activate();
    }

    /// <summary>Called when the main window is closed by the user.</summary>
    public bool ShouldHideInsteadOfClose() => !_exiting && Ui.RunInBackground && _tray is not null;

    public void ExitApplication()
    {
        if (_exiting) return;
        _exiting = true;
        Window?.Close();
        Shutdown();
    }

    /// <summary>The user closed the window for good (not hidden to the tray): end the app after the close completes.</summary>
    public void OnMainWindowClosing()
    {
        if (_exiting) return;
        _exiting = true;
        Dispatcher.BeginInvoke(() => Shutdown());
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        Env?.Dispose();
        _services?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Env?.Log?.Error("Beklenmeyen hata.", e.Exception);
        e.Handled = true;
        if (_screenshotFolder is not null)
        {
            // Never block an unattended run with a dialog.
            File.AppendAllText(Path.Combine(_screenshotFolder, "error.txt"), e.Exception + Environment.NewLine);
            Shutdown(1);
            return;
        }
        Dialogs.Error("FileTrace", Loc.F("Common.Unexpected", e.Exception.Message));
    }

    public static void ApplyTheme(string theme)
    {
        var dicts = Current.Resources.MergedDictionaries;
        var source = new Uri(theme == "Light" ? "Themes/Light.xaml" : "Themes/Dark.xaml", UriKind.Relative);
        dicts[0] = new ResourceDictionary { Source = source };
        WindowTheming.IsDark = theme != "Light";
        foreach (Window w in Current.Windows) WindowTheming.Apply(w);
    }

    /// <summary>Renders every page to PNG files (used by CI to verify the UI on a real Windows machine).</summary>
    private async Task CaptureScreenshots(MainViewModel vm, string folder)
    {
        Directory.CreateDirectory(folder);
        var exit = 0;
        try
        {
            Window!.Width = 1360;
            Window.Height = 860;
            Window.WindowStartupLocation = WindowStartupLocation.Manual;
            Window.Left = 0;
            Window.Top = 0;
            Window.Show();
            foreach (var key in new[] { "Overview", "Find", "Timeline", "Folders", "Deleted", "Drives", "Settings" })
            {
                object? param = key switch { "Find" => Environment.GetEnvironmentVariable("FILETRACE_SCREENSHOT_QUERY") ?? "rapor", "Folders" => Environment.GetEnvironmentVariable("FILETRACE_SCREENSHOT_FOLDER"), _ => null };
                await vm.NavigateTo(key, param);
                await Task.Delay(1500);
                Window.UpdateLayout();
                var content = (FrameworkElement)Window.Content;
                var dpi = VisualTreeHelper.GetDpi(Window);
                var bmp = new RenderTargetBitmap((int)(content.ActualWidth * dpi.DpiScaleX), (int)(content.ActualHeight * dpi.DpiScaleY), dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
                bmp.Render(content);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                await using var fs = File.Create(Path.Combine(folder, $"{Ui.Theme.ToLowerInvariant()}-{Loc.Instance.Language}-{key}.png"));
                enc.Save(fs);
                if (vm.CurrentPage?.Error is string err) { Console.Error.WriteLine($"{key}: {err}"); exit = 3; }
            }
        }
        catch (Exception ex)
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "error.txt"), ex.ToString());
            exit = 1;
        }
        BindingErrors.Stop();
        _exiting = true;
        Shutdown(exit);
    }
}
