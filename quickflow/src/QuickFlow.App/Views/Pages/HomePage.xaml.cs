using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QuickFlow.App.Controls;
using QuickFlow.App.Infrastructure;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Currency;
using QuickFlow.Core.Localization;

namespace QuickFlow.App.Views.Pages;

public partial class HomePage : UserControl, IPage, IDisposable
{
    private readonly AppServices _services;

    public sealed record ToolTile(ToolId Tool, string Glyph, string Title, string Description);
    public sealed record Example(string Query, string Description);
    public sealed record StatusLine(string Glyph, Brush Brush, string Title, string Detail);

    public static readonly string[] ExampleQueries =
        ["250 / 5", "100 usd try", "10 km mile", "qr https://example.com", "timer 15m", "uuid", "hash hello", "json {\"a\":1}", "not yeni fikir", "app chrome", "file rapor.pdf", "today + 30"];

    public HomePage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        ToolGrid.ItemsSource = new[] { ToolId.Clipboard, ToolId.Notes, ToolId.Calculator, ToolId.Converter, ToolId.TextTools, ToolId.QrStudio, ToolId.Timer, ToolId.Files, ToolId.Settings }
            .Select(t => new ToolTile(t, Glyphs.For(t), L.T("tool." + t), L.T("tool." + t + ".desc"))).ToList();
        ExampleList.ItemsSource = ExampleQueries.Select((q, i) => new Example(q, L.T("home.ex." + i))).ToList();
        _services.SettingsChanged += OnChanged;
        _services.Currency.Updated += OnCurrency;
        Refresh();
    }

    private void OnChanged(object? s, EventArgs e) => Refresh();
    private void OnCurrency(object? s, EventArgs e) => Dispatcher.BeginInvoke(Refresh);

    public void OnNavigated(string? argument)
    {
        var welcome = argument == "welcome";
        HeroTitle.Text = welcome ? L.T("home.welcomeTitle") : L.T("home.title");
        HeroBody.Text = L.F("home.welcomeBody", HotkeyLabel);
        Refresh();
    }

    private string HotkeyLabel => _services.Hotkey?.Current?.ToString() ?? _services.Settings.Hotkey;

    private void Refresh()
    {
        HotkeyText.Text = HotkeyLabel;
        if (string.IsNullOrEmpty(HeroTitle.Text)) OnNavigatedTexts();
        var ok = _services.HotkeyStatus == HotkeyRegistration.Ok;
        HotkeyWarning.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
        HotkeyWarningText.Text = L.F("home.hotkeyProblem", _services.Settings.Hotkey);

        Brush good = (Brush)FindResource("Success"), warn = (Brush)FindResource("Warning"), muted = (Brush)FindResource("TextTertiary");
        var s = _services.Settings;
        var cur = _services.Currency.Status;
        var lines = new List<StatusLine>
        {
            ok ? new(Glyphs.Keyboard, good, L.F("home.st.hotkeyOk", HotkeyLabel), L.T("home.st.hotkeyOkSub"))
               : new(Glyphs.Warning, warn, L.T("home.st.hotkeyBad"), L.T("home.st.hotkeyBadSub")),
            s.ClipboardHistoryEnabled ? new(Glyphs.Clipboard, good, L.T("home.st.clipOn"), L.F("home.st.clipOnSub", _services.Clipboard.Count()))
                                      : new(Glyphs.Clipboard, muted, L.T("home.st.clipOff"), L.T("home.st.clipOffSub")),
            cur.Freshness switch
            {
                RateFreshness.Current => new(Glyphs.Currency, good, L.T("home.st.ratesOk"), L.F("home.st.ratesSub", cur.Snapshot!.Source, cur.Snapshot.FetchedAt.ToLocalTime().ToString("g", L.CultureFor(L.Current)))),
                RateFreshness.Stale => new(Glyphs.Currency, warn, L.T("home.st.ratesStale"), L.F("home.st.ratesSub", cur.Snapshot!.Source, cur.Snapshot.FetchedAt.ToLocalTime().ToString("g", L.CultureFor(L.Current)))),
                _ => new(Glyphs.Currency, muted, L.T("home.st.ratesNone"), s.CurrencyOnline ? L.T("currency.unavailableSub") : L.T("currency.offlineDisabled")),
            },
            new(Glyphs.Folder, _services.FileIndex.LastBuilt is not null ? good : muted,
                s.SearchFiles ? (_services.FileIndex.LastBuilt is not null ? L.F("home.st.files", _services.FileIndex.Count) : L.T("files.indexing")) : L.T("home.st.filesOff"),
                L.T("home.st.filesSub")),
        };
        StatusList.ItemsSource = lines;
    }

    private void OnNavigatedTexts()
    {
        HeroTitle.Text = L.T("home.title");
        HeroBody.Text = L.F("home.welcomeBody", HotkeyLabel);
    }

    private void OnTool(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ToolId t }) _services.ShowStudio(t, null);
    }

    private void OnOpenLauncher(object sender, RoutedEventArgs e) => _services.LauncherFactory?.Invoke().ShowLauncher();
    private void OnHotkey(object sender, RoutedEventArgs e) => _services.ShowStudio(ToolId.Settings, "hotkey");

    public void Dispose()
    {
        _services.SettingsChanged -= OnChanged;
        _services.Currency.Updated -= OnCurrency;
    }
}
