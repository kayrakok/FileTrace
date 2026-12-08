using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using QuickFlow.App.Views.Pages;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Settings;

namespace QuickFlow.App.Views;

/// <summary>Page contract: pages receive an optional argument (e.g. text from the launcher).</summary>
public interface IPage
{
    void OnNavigated(string? argument);
}

public partial class MainWindow : Window
{
    private readonly AppServices _services;
    private readonly Dictionary<ToolId, FrameworkElement> _pages = [];
    private ToolId _current = (ToolId)(-1);
    private bool _navigating;

    public MainWindow(AppServices services)
    {
        _services = services;
        InitializeComponent();
        SourceInitialized += (_, _) => _services.Theme.ApplyToWindow(this);
        StateChanged += (_, _) =>
        {
            MaxButton.SetValue(Controls.Ui.GlyphProperty, WindowState == WindowState.Maximized ? Controls.Glyphs.Restore : Controls.Glyphs.Maximize);
            // Keep the content inside the screen when maximized with a custom chrome.
            Frame.Margin = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0);
        };
        UpdateHotkeyText();
        _services.SettingsChanged += OnSettingsChanged;
        L.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) =>
        {
            _services.SettingsChanged -= OnSettingsChanged;
            L.LanguageChanged -= OnLanguageChanged;
            foreach (var p in _pages.Values.OfType<IDisposable>()) p.Dispose();
        };
    }

    public ToolId CurrentTool => _current;
    public FrameworkElement? CurrentPage => _pages.GetValueOrDefault(_current);

    private void OnSettingsChanged(object? s, EventArgs e) => UpdateHotkeyText();

    private void OnLanguageChanged(object? s, EventArgs e)
    {
        // Pages build some texts in code; rebuild them (settings page keeps its state in the services).
        var current = _current;
        foreach (var p in _pages.Values.OfType<IDisposable>()) p.Dispose();
        _pages.Clear();
        _current = (ToolId)(-1);
        Navigate(current, null);
    }

    private void UpdateHotkeyText() => HotkeyRun.Text = "  " + (_services.Hotkey?.Current?.ToString() ?? _services.Settings.Hotkey);

    public void Navigate(ToolId tool, string? argument)
    {
        if (!_pages.TryGetValue(tool, out var page))
        {
            page = tool switch
            {
                ToolId.Clipboard => new ClipboardPage(_services),
                ToolId.TextTools => new TextToolsPage(_services),
                ToolId.QrStudio => new QrPage(_services),
                ToolId.Notes => new NotesPage(_services),
                ToolId.Timer => new TimerPage(_services),
                ToolId.Files => new FilesPage(_services),
                ToolId.Converter => new ConverterPage(_services),
                ToolId.Calculator => new CalculatorPage(_services),
                ToolId.Settings => new SettingsPage(_services),
                _ => new HomePage(_services),
            };
            _pages[tool] = page;
        }
        if (_current != tool)
        {
            _current = tool;
            PageHost.Content = page;
            if (_services.Settings.Animations != AnimationLevel.Off)
                page.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(_services.Settings.Animations == AnimationLevel.Full ? 160 : 80)));
        }
        _navigating = true;
        foreach (var rb in NavPanel.Children.OfType<RadioButton>().Append(NavSettings))
            if (rb.Tag as string == tool.ToString()) rb.IsChecked = true;
        _navigating = false;
        (page as IPage)?.OnNavigated(argument);
    }

    private void OnNav(object sender, RoutedEventArgs e)
    {
        if (_navigating) return;
        if (sender is RadioButton { Tag: string tag } && Enum.TryParse<ToolId>(tag, out var tool)) Navigate(tool, null);
    }

    private void OnOpenLauncher(object sender, RoutedEventArgs e) => _services.LauncherFactory?.Invoke().ShowLauncher();
    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximize(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
