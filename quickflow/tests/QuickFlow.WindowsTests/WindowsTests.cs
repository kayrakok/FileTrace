using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using QuickFlow.App;
using QuickFlow.App.Infrastructure;
using QuickFlow.App.Views.Pages;
using QuickFlow.Core.Clipboard;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Hotkeys;
using QuickFlow.Data;

namespace QuickFlow.WindowsTests;

public class HotkeyTests
{
    // An unusual combination that no other app on a test machine uses.
    private static readonly HotkeyGesture Probe = new(HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift, "F11");

    [Fact]
    public void RegistersAndReleases() => Sta.Run(() =>
    {
        using var window = new MessageWindow();
        using var hotkeys = new HotkeyService(window);
        Assert.Equal(HotkeyRegistration.Ok, hotkeys.Register(Probe));
        Assert.Equal(Probe, hotkeys.Current);
        Assert.True(hotkeys.IsAvailable(Probe)); // our own registration counts as available
        hotkeys.Unregister();
        Assert.Null(hotkeys.Current);
    });

    [Fact]
    public void DetectsConflictAndKeepsPreviousHotkey() => Sta.Run(() =>
    {
        using var w1 = new MessageWindow();
        using var w2 = new MessageWindow();
        using var owner = new HotkeyService(w1);
        using var other = new HotkeyService(w2);
        var fallback = new HotkeyGesture(HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Shift, "F10");
        Assert.Equal(HotkeyRegistration.Ok, owner.Register(Probe));
        Assert.Equal(HotkeyRegistration.Ok, other.Register(fallback));
        Assert.False(other.IsAvailable(Probe));
        Assert.Equal(HotkeyRegistration.InUse, other.Register(Probe));
        Assert.Equal(fallback, other.Current); // previous hotkey restored
    });

    [Fact]
    public void InvalidGestureIsRejected() => Sta.Run(() =>
    {
        using var window = new MessageWindow();
        using var hotkeys = new HotkeyService(window);
        Assert.Equal(HotkeyRegistration.Invalid, hotkeys.Register(new HotkeyGesture(HotkeyModifiers.None, "A")));
    });

    [Theory]
    [InlineData(Key.Space, "Space")]
    [InlineData(Key.Q, "Q")]
    [InlineData(Key.D5, "D5")]
    [InlineData(Key.F12, "F12")]
    [InlineData(Key.OemPeriod, "OemPeriod")]
    [InlineData(Key.LeftShift, null)]
    [InlineData(Key.CapsLock, null)]
    public void RecorderKeyNames(Key key, string? expected)
    {
        Assert.Equal(expected, SettingsPage.KeyName(key));
        if (expected is not null) Assert.True(new HotkeyGesture(HotkeyModifiers.Alt, expected).IsValid);
    }
}

public class ClipboardMonitorTests
{
    private static (TempDir Dir, ClipboardStore Store) NewStore()
    {
        var dir = new TempDir();
        return (dir, new ClipboardStore(new Database(System.IO.Path.Combine(dir.Path, "t.db"))));
    }

    [Fact]
    public void CapturesTextAndSkipsSensitiveAndPrivate() => Sta.Run(async () =>
    {
        var (dir, store) = NewStore();
        using var _ = dir;
        using var window = new MessageWindow();
        using var monitor = new ClipboardMonitor(window, store, () => new ClipboardPolicy());
        monitor.Start();

        var marker = "QuickFlow test " + Guid.NewGuid().ToString("N")[..8];
        Assert.Equal(SensitiveKind.None, SensitiveContentDetector.Detect(marker));
        Clipboard.SetDataObject(marker, true);
        Assert.True(await Sta.Until(() => store.Query(marker, null, false, 5).Count == 1), "plain text was not captured");

        Clipboard.SetDataObject("4111 1111 1111 1111", true);
        await Sta.Pump(700);
        Assert.Empty(store.Query("4111", null, false, 5));
        Assert.Equal(ClipDecision.Sensitive, monitor.LastDecision);

        var secret = "QuickFlow private " + Guid.NewGuid().ToString("N")[..8];
        var data = new DataObject();
        data.SetText(secret);
        data.SetData("ExcludeClipboardContentFromMonitorProcessing", new System.IO.MemoryStream([1, 0, 0, 0]));
        Clipboard.SetDataObject(data, true);
        await Sta.Pump(700);
        Assert.Empty(store.Query(secret, null, false, 5));
        Assert.Equal(ClipDecision.MarkedPrivateBySource, monitor.LastDecision);
    });

    [Fact]
    public void DisabledPolicyStoresNothing() => Sta.Run(async () =>
    {
        var (dir, store) = NewStore();
        using var _ = dir;
        using var window = new MessageWindow();
        using var monitor = new ClipboardMonitor(window, store, () => new ClipboardPolicy { Enabled = false });
        monitor.Start();
        var marker = "QuickFlow off " + Guid.NewGuid().ToString("N")[..8];
        Clipboard.SetDataObject(marker, true);
        await Sta.Pump(700);
        Assert.Equal(0, store.Count());
    });

    [Fact]
    public void IgnoresOwnWritesWhenAsked() => Sta.Run(async () =>
    {
        var (dir, store) = NewStore();
        using var _ = dir;
        using var window = new MessageWindow();
        using var monitor = new ClipboardMonitor(window, store, () => new ClipboardPolicy());
        monitor.Start();
        monitor.IgnoreNextChange();
        Clipboard.SetDataObject("QuickFlow own " + Guid.NewGuid().ToString("N")[..8], true);
        await Sta.Pump(500);
        Assert.Equal(0, store.Count());
    });
}

public class SingleInstanceTests
{
    [Fact]
    public async Task SecondInstanceForwardsCommand()
    {
        var suffix = "-test-" + Guid.NewGuid().ToString("N")[..8];
        using var first = new SingleInstance(suffix);
        Assert.True(first.IsFirst);
        var received = new TaskCompletionSource<string>();
        first.CommandReceived += c => received.TrySetResult(c);
        first.StartListening();
        await Task.Delay(200, TestContext.Current.CancellationToken);

        // A second instance in the same session sees the mutex.
        var t = new Thread(() =>
        {
            using var second = new SingleInstance(suffix);
            Assert.False(second.IsFirst);
        });
        t.Start();
        t.Join();

        Assert.True(SingleInstance.SendToRunning("settings", suffix));
        var cmd = await received.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal("settings", cmd);
    }

    [Fact]
    public void UnknownCommandsAreIgnoredBySender()
    {
        // No listener for this suffix: sending fails quickly instead of hanging.
        Assert.False(SingleInstance.SendToRunning("show", "-nobody-" + Guid.NewGuid().ToString("N")));
    }
}

public class ActionAllowlistTests
{
    [Theory]
    [InlineData("file:///C:/Windows/System32/cmd.exe")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ms-settings:")]
    [InlineData("\\\\server\\share\\x.exe")]
    public void UnsafeUrlsAreRefused(string url) => Sta.Run(() =>
    {
        using var dir = new TempDir();
        using var services = new AppServices(new AppPaths(dir.Path, false));
        Assert.Equal(ExecutionResult.Failed, services.Executor.Execute(new OpenUrlAction(url)));
    });

    [Fact]
    public void InvalidPackagedAppIdIsRefused() => Sta.Run(() =>
    {
        using var dir = new TempDir();
        using var services = new AppServices(new AppPaths(dir.Path, false));
        Assert.Equal(ExecutionResult.Failed, services.Executor.Execute(new LaunchAppAction("x", "calc.exe & whoami", true)));
    });

    [Fact]
    public void MissingFileIsReportedNotStarted() => Sta.Run(() =>
    {
        using var dir = new TempDir();
        using var services = new AppServices(new AppPaths(dir.Path, false));
        Assert.Equal(ExecutionResult.Failed, services.Executor.Execute(new OpenPathAction(System.IO.Path.Combine(dir.Path, "nope.txt"))));
    });
}

public class StartupAndPathsTests
{
    [Fact]
    public void StartupRegistrationRoundTripRestoresOriginal()
    {
        const string key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        using var k = Registry.CurrentUser.CreateSubKey(key);
        var original = k.GetValue("QuickFlow") as string;
        try
        {
            StartupRegistration.Set(true);
            Assert.True(StartupRegistration.IsEnabled());
            Assert.Contains("--minimized", (string)k.GetValue("QuickFlow")!);
            StartupRegistration.Set(false);
            Assert.False(StartupRegistration.IsEnabled());
        }
        finally
        {
            if (original is null) { if (k.GetValue("QuickFlow") is not null) k.DeleteValue("QuickFlow"); }
            else k.SetValue("QuickFlow", original);
        }
    }

    [Fact]
    public void DataDirOverrideWins()
    {
        using var dir = new TempDir();
        var p = AppPaths.Resolve(dir.Path);
        Assert.Equal(dir.Path, p.DataDir);
        Assert.False(p.IsPortable);
        Assert.EndsWith("quickflow.db", p.DatabasePath);
    }

    [Fact]
    public void StartupArguments()
    {
        var o = App.App.ParseArgs(["--minimized", "--data-dir", @"D:\qf", "--settings"]);
        Assert.True(o.Minimized);
        Assert.Equal(@"D:\qf", o.DataDir);
        Assert.Equal("settings", o.Command);
        Assert.Null(App.App.ParseArgs(["--data-dir"]).DataDir); // missing value is ignored
        Assert.Equal("dir", App.App.ParseArgs(["--smoke-test", "dir"]).SmokeTestDir);
    }

    [Fact]
    public void ServicesStartAndDisposeCleanly()
    {
        using var dir = new TempDir();
        var services = new AppServices(new AppPaths(dir.Path, false));
        Assert.True(System.IO.File.Exists(services.Paths.DatabasePath));
        services.Notes.Create("x");
        services.Dispose();
        // Restarting on the same folder keeps the data.
        using var again = new AppServices(new AppPaths(dir.Path, false));
        Assert.Single(again.Notes.Search("x", null));
    }
}

public class UiHelpersTests
{
    [Theory]
    [InlineData("1.234,56", "1234.56")]
    [InlineData("1,234.56", "1234.56")]
    [InlineData("12,5", "12.5")]
    [InlineData("12.5", "12.5")]
    [InlineData(" 100 ", "100")]
    public void CurrencyAmountParsing(string input, string expected) => Assert.Equal(expected, ConverterPage.NormalizeDecimal(input));

    [Fact]
    public void ColorDictionaryDetection()
    {
        Assert.True(ThemeManager.IsColorSource(new Uri("/QuickFlow;component/Themes/Colors.Light.xaml", UriKind.Relative)));
        Assert.True(ThemeManager.IsColorSource(new Uri("Themes/Colors.Dark.xaml", UriKind.Relative)));
        Assert.False(ThemeManager.IsColorSource(new Uri("/QuickFlow;component/Themes/Controls.xaml", UriKind.Relative)));
        Assert.False(ThemeManager.IsColorSource(null));
        Assert.False(ThemeManager.IsColorDictionary(new ResourceDictionary()));
    }

    [Theory]
    [InlineData("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", true)]
    [InlineData("calc.exe & whoami", false)]
    [InlineData("..\\..\\x", false)]
    public void PackagedAppIds(string id, bool valid) => Assert.Equal(valid, WindowsAppSource.IsValidAumid(id));
}
