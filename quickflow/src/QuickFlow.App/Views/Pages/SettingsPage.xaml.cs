using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using QuickFlow.App.Controls;
using QuickFlow.App.Infrastructure;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Currency;
using QuickFlow.Core.Hotkeys;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Settings;
using QuickFlow.Data;

namespace QuickFlow.App.Views.Pages;

/// <summary>
/// Settings are built in code from small row helpers so every option looks and behaves the same.
/// Each change is saved and applied immediately.
/// </summary>
public partial class SettingsPage : UserControl, IPage, IDisposable
{
    private readonly AppServices _services;
    private readonly Dictionary<string, FrameworkElement> _anchors = [];
    private TextBox? _hotkeyBox;
    private TextBlock? _hotkeyStatus;
    private WrapPanel? _alternatives;
    private HotkeyGesture? _recorded;
    private TextBlock? _indexStatus;
    private TextBlock? _rateStatus;

    public SettingsPage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        Build();
        _services.FileIndex.Rebuilt += OnIndexRebuilt;
        _services.Currency.Updated += OnRatesUpdated;
    }

    private AppSettings S => _services.Settings;

    /// <summary>Applies a change to a copy of the settings and saves it.</summary>
    private void Change(Action<AppSettings> edit)
    {
        var copy = S.Clone();
        edit(copy);
        _services.SaveSettings(copy);
    }

    public void OnNavigated(string? argument)
    {
        if (argument is not null && _anchors.TryGetValue(argument, out var target))
            Dispatcher.BeginInvoke(() =>
            {
                target.BringIntoView(new Rect(0, 0, 1, Scroller.ViewportHeight));
                if (argument == "hotkey") _hotkeyBox?.Focus();
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        UpdateHotkeyStatus();
    }

    // ------------------------------------------------------------------ building blocks

    private StackPanel Section(string id, string glyph, string titleKey)
    {
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, _anchors.Count == 0 ? 0 : 30, 0, 10) };
        header.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 16, Foreground = (Brush)FindResource("Accent"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
        header.Children.Add(new TextBlock { Text = L.T(titleKey), Style = (Style)FindResource("T.Section"), Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center });
        Sections.Children.Add(header);
        var body = new StackPanel();
        Sections.Children.Add(new Border { Style = (Style)FindResource("Card"), Child = body, Padding = new Thickness(20, 8, 20, 8) });
        _anchors[id] = header;
        var nav = new Button { Style = (Style)FindResource("Btn.Ghost"), Content = L.T(titleKey), HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 7, 10, 7) };
        Ui.SetGlyph(nav, glyph);
        nav.Click += (_, _) => header.BringIntoView(new Rect(0, 0, 1, Scroller.ViewportHeight));
        SectionNav.Children.Add(nav);
        return body;
    }

    private Grid Row(Panel parent, string titleKey, string? descKey, UIElement control, bool separator = true)
    {
        if (separator && parent.Children.Count > 0)
            parent.Children.Add(new Border { Height = 1, Background = (Brush)FindResource("BorderBrush"), Margin = new Thickness(0, 2, 0, 2) });
        var g = new Grid { Style = (Style)FindResource("SettingRow") };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
        text.Children.Add(new TextBlock { Text = L.T(titleKey), Foreground = (Brush)FindResource("Text"), FontSize = 14, TextWrapping = TextWrapping.Wrap });
        if (descKey is not null) text.Children.Add(new TextBlock { Text = L.T(descKey), Style = (Style)FindResource("T.Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        g.Children.Add(text);
        if (control is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        g.Children.Add(control);
        parent.Children.Add(g);
        return g;
    }

    private void Toggle(Panel parent, string titleKey, string? descKey, bool value, Action<AppSettings, bool> set)
    {
        var cb = new CheckBox { Style = (Style)FindResource("Toggle"), IsChecked = value };
        AutomationName(cb, titleKey);
        cb.Checked += (_, _) => Change(s => set(s, true));
        cb.Unchecked += (_, _) => Change(s => set(s, false));
        Row(parent, titleKey, descKey, cb);
    }

    private ComboBox Choice<T>(Panel parent, string titleKey, string? descKey, IEnumerable<(T Value, string Label)> options, T current, Action<AppSettings, T> set, double width = 200)
    {
        var items = options.Select(o => new ComboBoxItem { Content = o.Label, Tag = o.Value }).ToList();
        var combo = new ComboBox { Width = width, ItemsSource = items };
        combo.SelectedItem = items.FirstOrDefault(i => Equals(i.Tag, current)) ?? items.FirstOrDefault();
        AutomationName(combo, titleKey);
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedItem is ComboBoxItem { Tag: T v } && !Equals(v, current))
            {
                current = v;
                Change(s => set(s, v));
            }
        };
        Row(parent, titleKey, descKey, combo);
        return combo;
    }

    private static void AutomationName(DependencyObject o, string key) => System.Windows.Automation.AutomationProperties.SetName(o, L.T(key));

    private Button Btn(string key, string? glyph, RoutedEventHandler click, string? style = null)
    {
        var b = new Button { Content = L.T(key) };
        if (style is not null) b.Style = (Style)FindResource(style);
        if (glyph is not null) Ui.SetGlyph(b, glyph);
        b.Click += click;
        return b;
    }

    private Window? Owner => Window.GetWindow(this);

    // ------------------------------------------------------------------ sections

    private void Build()
    {
        BuildGeneral();
        BuildHotkey();
        BuildSearch();
        BuildFavorites();
        BuildCommands();
        BuildClipboard();
        BuildCurrency();
        BuildData();
        BuildAbout();
    }

    private void BuildGeneral()
    {
        var p = Section("general", Glyphs.Settings, "set.general");
        Choice(p, "set.language", "set.languageDesc", [("tr", "Türkçe"), ("en", "English")], S.Language, (s, v) => s.Language = v);
        Choice(p, "set.theme", null, [(ThemeMode.System, L.T("set.themeSystem")), (ThemeMode.Dark, L.T("set.themeDark")), (ThemeMode.Light, L.T("set.themeLight"))], S.Theme, (s, v) => s.Theme = v);
        Choice(p, "set.animations", "set.animationsDesc", [(AnimationLevel.Full, L.T("set.animFull")), (AnimationLevel.Reduced, L.T("set.animReduced")), (AnimationLevel.Off, L.T("set.animOff"))], S.Animations, (s, v) => s.Animations = v);
        Toggle(p, "set.startup", "set.startupDesc", S.StartWithWindows, (s, v) => s.StartWithWindows = v);
        Toggle(p, "set.tray", "set.trayDesc", S.ShowTrayIcon, (s, v) => s.ShowTrayIcon = v);
        Toggle(p, "set.hideOnBlur", "set.hideOnBlurDesc", S.HideOnFocusLost, (s, v) => s.HideOnFocusLost = v);
        Toggle(p, "set.rememberQuery", "set.rememberQueryDesc", S.RememberLastQuery, (s, v) => s.RememberLastQuery = v);
        Toggle(p, "set.notifications", "set.notificationsDesc", S.NotificationsEnabled, (s, v) => s.NotificationsEnabled = v);
        Toggle(p, "set.timerSound", null, S.TimerSound, (s, v) => s.TimerSound = v);
    }

    private void BuildHotkey()
    {
        var p = Section("hotkey", Glyphs.Keyboard, "set.hotkey");
        _hotkeyBox = new TextBox { Width = 200, IsReadOnly = true, IsReadOnlyCaretVisible = false, Text = S.Hotkey, TextAlignment = TextAlignment.Center, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand };
        Ui.SetPlaceholder(_hotkeyBox, L.T("set.hotkeyPress"));
        AutomationName(_hotkeyBox, "set.hotkeyRecord");
        _hotkeyBox.GotKeyboardFocus += (_, _) =>
        {
            // Release our own hotkey while recording, otherwise pressing it would open the launcher.
            _services.Hotkey?.Unregister();
            _recorded = null;
            _hotkeyBox.Text = "";
        };
        _hotkeyBox.LostKeyboardFocus += (_, _) =>
        {
            if (_recorded is null)
            {
                _services.ApplyHotkey();
                _hotkeyBox.Text = S.Hotkey;
            }
            UpdateHotkeyStatus();
        };
        _hotkeyBox.PreviewKeyDown += OnHotkeyKey;
        var controls = new StackPanel { Orientation = Orientation.Horizontal };
        controls.Children.Add(_hotkeyBox);
        controls.Children.Add(Btn("set.reset", null, (_, _) => SetHotkey(HotkeyGesture.Default), "Btn.Ghost"));
        Row(p, "set.hotkeyRecord", "set.hotkeyRecordDesc", controls);
        _hotkeyStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 4), FontSize = 13 };
        p.Children.Add(_hotkeyStatus);
        p.Children.Add(new TextBlock { Text = L.T("set.hotkeyAlternatives"), Style = (Style)FindResource("T.Caption"), Margin = new Thickness(0, 8, 0, 6) });
        _alternatives = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        p.Children.Add(_alternatives);
        UpdateHotkeyStatus();
    }

    private void OnHotkeyKey(object sender, KeyEventArgs e)
    {
        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            _recorded = null;
            Keyboard.ClearFocus();
            Focus();
            return;
        }
        if (key is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            _hotkeyBox!.Text = ModText(Keyboard.Modifiers, Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) + "…";
            return;
        }
        var name = KeyName(key);
        if (name is null) return;
        var mods = HotkeyModifiers.None;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= HotkeyModifiers.Control;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= HotkeyModifiers.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= HotkeyModifiers.Shift;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) mods |= HotkeyModifiers.Win;
        var g = new HotkeyGesture(mods, name);
        _hotkeyBox!.Text = g.ToString();
        if (!g.IsValid)
        {
            ShowHotkeyMessage(L.T("set.hotkeyNeedsModifier"), "Warning");
            return;
        }
        _recorded = g;
        SetHotkey(g);
        Keyboard.ClearFocus();
        Focus();
    }

    private static string ModText(ModifierKeys m, bool win) =>
        (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + (win ? "Win+" : "");

    /// <summary>WPF key → name understood by <see cref="HotkeyGesture"/>.</summary>
    internal static string? KeyName(Key k) => k switch
    {
        >= Key.A and <= Key.Z => k.ToString(),
        >= Key.D0 and <= Key.D9 => k.ToString(),
        >= Key.F1 and <= Key.F24 => k.ToString(),
        Key.Space => "Space",
        Key.Enter => "Enter",
        Key.Tab => "Tab",
        Key.Insert => "Insert",
        Key.Delete => "Delete",
        Key.Home => "Home",
        Key.End => "End",
        Key.PageUp => "PageUp",
        Key.PageDown => "PageDown",
        Key.Up => "Up",
        Key.Down => "Down",
        Key.Left => "Left",
        Key.Right => "Right",
        Key.OemPeriod => "OemPeriod",
        Key.OemComma => "OemComma",
        Key.OemMinus => "OemMinus",
        Key.OemPlus => "OemPlus",
        Key.Oem3 => "Oem3",
        Key.Oem5 => "Oem5",
        Key.Pause => "Pause",
        Key.Scroll => "Scroll",
        _ => null,
    };

    private void SetHotkey(HotkeyGesture g)
    {
        var text = g.ToString();
        if (text == S.Hotkey) _services.ApplyHotkey(); // re-register (it may have been released while recording)
        else Change(s => s.Hotkey = text);
        if (_hotkeyBox is not null) _hotkeyBox.Text = text;
        UpdateHotkeyStatus();
    }

    private void UpdateHotkeyStatus()
    {
        if (_hotkeyStatus is null || _alternatives is null) return;
        switch (_services.HotkeyStatus)
        {
            case HotkeyRegistration.Ok:
                ShowHotkeyMessage(L.F("set.hotkeyOk", _services.Hotkey?.Current?.ToString() ?? S.Hotkey), "Success");
                break;
            case HotkeyRegistration.InUse:
                ShowHotkeyMessage(L.F("set.hotkeyInUse", S.Hotkey) + (_services.Hotkey?.Current is { } cur ? " " + L.F("set.hotkeyKept", cur) : ""), "Danger");
                break;
            default:
                ShowHotkeyMessage(L.F("set.hotkeyFailed", S.Hotkey), "Danger");
                break;
        }
        _alternatives.Children.Clear();
        var available = _services.Hotkey?.AvailableAlternatives() ?? [];
        foreach (var alt in available.Where(a => a.ToString() != S.Hotkey))
        {
            var b = new Button { Style = (Style)FindResource("Chip"), Content = alt.ToString() };
            b.Click += (_, _) => SetHotkey(alt);
            _alternatives.Children.Add(b);
        }
        if (_alternatives.Children.Count == 0)
            _alternatives.Children.Add(new TextBlock { Text = L.T("set.hotkeyNoAlternatives"), Style = (Style)FindResource("T.Caption") });
    }

    private void ShowHotkeyMessage(string text, string brush)
    {
        _hotkeyStatus!.Text = text;
        _hotkeyStatus.Foreground = (Brush)FindResource(brush);
    }

    private void BuildSearch()
    {
        var p = Section("search", Glyphs.Search, "set.search");
        Toggle(p, "set.searchApps", null, S.SearchApps, (s, v) => s.SearchApps = v);
        Toggle(p, "set.searchWindows", null, S.SearchOpenWindows, (s, v) => s.SearchOpenWindows = v);
        Toggle(p, "set.searchFiles", "set.searchFilesDesc", S.SearchFiles, (s, v) => s.SearchFiles = v);
        Toggle(p, "set.webFallback", null, S.ShowWebSearchFallback, (s, v) => s.ShowWebSearchFallback = v);
        Choice(p, "set.webEngine", null, Enum.GetValues<WebSearchEngine>().Select(e => (e, e.ToString())), S.WebSearchEngine, (s, v) => s.WebSearchEngine = v);
        Choice(p, "set.maxResults", null, new[] { 5, 8, 10, 12, 15, 20 }.Select(n => (n, n.ToString())), S.MaxResults, (s, v) => s.MaxResults = v, 100);
        Toggle(p, "set.learn", "set.learnDesc", S.LearnFromUsage, (s, v) => s.LearnFromUsage = v);
        Toggle(p, "set.degrees", "set.degreesDesc", S.CalculatorAngleDegrees, (s, v) => s.CalculatorAngleDegrees = v);

        // File search roots
        p.Children.Add(new Border { Height = 1, Background = (Brush)FindResource("BorderBrush"), Margin = new Thickness(0, 2, 0, 2) });
        p.Children.Add(new TextBlock { Text = L.T("set.roots"), Foreground = (Brush)FindResource("Text"), FontSize = 14, Margin = new Thickness(0, 10, 0, 2) });
        p.Children.Add(new TextBlock { Text = L.T("set.rootsDesc"), Style = (Style)FindResource("T.Caption"), TextWrapping = TextWrapping.Wrap });
        var roots = new ObservableCollection<string>(S.FileSearchRoots.Count > 0 ? S.FileSearchRoots : AppServices.DefaultFileRoots());
        var list = new ListBox { Style = (Style)FindResource("CleanList"), ItemsSource = roots, MaxHeight = 180, Margin = new Thickness(0, 8, 0, 8) };
        p.Children.Add(list);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        void SaveRoots() => Change(s => s.FileSearchRoots = [.. roots]);
        buttons.Children.Add(Btn("set.addFolder", Glyphs.Add, (_, _) =>
        {
            var dlg = new OpenFolderDialog();
            if (dlg.ShowDialog(Owner) == true && !roots.Contains(dlg.FolderName, StringComparer.OrdinalIgnoreCase))
            {
                roots.Add(dlg.FolderName);
                SaveRoots();
            }
        }));
        var remove = Btn("set.remove", Glyphs.Delete, (_, _) =>
        {
            if (list.SelectedItem is string sel) { roots.Remove(sel); SaveRoots(); }
        }, "Btn.Ghost");
        remove.Margin = new Thickness(8, 0, 0, 0);
        buttons.Children.Add(remove);
        var reset = Btn("set.resetDefaults", null, (_, _) =>
        {
            roots.Clear();
            foreach (var r in AppServices.DefaultFileRoots()) roots.Add(r);
            Change(s => s.FileSearchRoots = []);
        }, "Btn.Ghost");
        reset.Margin = new Thickness(8, 0, 0, 0);
        buttons.Children.Add(reset);
        p.Children.Add(buttons);
        Choice(p, "set.depth", null, new[] { 2, 4, 6, 8, 12 }.Select(n => (n, n.ToString())), S.FileIndexMaxDepth, (s, v) => s.FileIndexMaxDepth = v, 100);
        Toggle(p, "set.hidden", null, S.FileIndexIncludeHidden, (s, v) => s.FileIndexIncludeHidden = v);
        var rebuild = new StackPanel { Orientation = Orientation.Horizontal };
        _indexStatus = new TextBlock { Style = (Style)FindResource("T.Caption"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        rebuild.Children.Add(_indexStatus);
        rebuild.Children.Add(Btn("set.rebuild", Glyphs.Refresh, (_, _) =>
        {
            _indexStatus.Text = L.T("files.indexing");
            _ = Task.Run(() => _services.RebuildFileIndex());
            _ = Task.Run(() => _services.Apps.Refresh(CancellationToken.None));
        }));
        Row(p, "set.index", null, rebuild);
        UpdateIndexStatus();
    }

    private void OnIndexRebuilt(object? s, EventArgs e) => Dispatcher.BeginInvoke(UpdateIndexStatus);

    private void UpdateIndexStatus()
    {
        if (_indexStatus is null) return;
        var idx = _services.FileIndex;
        _indexStatus.Text = idx.IsBuilding ? L.T("files.indexing")
            : idx.LastBuilt is { } t ? L.F("set.indexStatus", idx.Count.ToString("N0", L.CultureFor(L.Current)), t.ToLocalTime().ToString("t", L.CultureFor(L.Current)))
            : L.T("set.indexNever");
    }

    private void BuildFavorites()
    {
        var p = Section("favorites", Glyphs.Star, "set.favorites");
        p.Children.Add(new TextBlock { Text = L.T("set.favoritesDesc"), Style = (Style)FindResource("T.Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) });
        var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        foreach (var tool in Enum.GetValues<ToolId>().Where(t => t != ToolId.Home))
        {
            var cb = new CheckBox { Content = L.T("tool." + tool), IsChecked = S.FavoriteTools.Contains(tool), Margin = new Thickness(0, 4, 20, 4), MinWidth = 150 };
            cb.Checked += (_, _) => Change(s => { if (!s.FavoriteTools.Contains(tool)) s.FavoriteTools.Add(tool); });
            cb.Unchecked += (_, _) => Change(s => s.FavoriteTools.Remove(tool));
            wrap.Children.Add(cb);
        }
        p.Children.Add(wrap);
    }

    private void BuildCommands()
    {
        var p = Section("commands", Glyphs.Command, "set.commands");
        p.Children.Add(new TextBlock { Text = L.T("set.customDesc"), Style = (Style)FindResource("T.Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) });
        var commands = new ObservableCollection<CustomCommand>(S.CustomCommands);
        var list = new ListBox { Style = (Style)FindResource("CleanList"), ItemsSource = commands, MaxHeight = 200 };
        list.ItemTemplate = (DataTemplate)Resources["CommandTemplate"];
        p.Children.Add(list);
        var form = new Grid { Margin = new Thickness(0, 8, 0, 4) };
        foreach (var w in new[] { 110.0, 8, 160, 8, 0, 8, 90 })
            form.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
        var kw = new TextBox(); Ui.SetPlaceholder(kw, L.T("set.keyword"));
        var title = new TextBox(); Ui.SetPlaceholder(title, L.T("set.cmdTitle"));
        var target = new TextBox(); Ui.SetPlaceholder(target, L.T("set.cmdTarget"));
        var error = new TextBlock { Foreground = (Brush)FindResource("Danger"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
        var add = Btn("set.add", Glyphs.Add, (_, _) =>
        {
            var k = kw.Text.Trim().ToLowerInvariant();
            var t = target.Text.Trim();
            error.Text = "";
            if (k.Length == 0 || k.Contains(' ')) { error.Text = L.T("set.keywordInvalid"); return; }
            var isUrl = UrlSafety.TryGetSafeUrl(t.Replace("{query}", "x"), out _);
            if (!isUrl && !(Path.IsPathFullyQualified(t) && (File.Exists(t) || Directory.Exists(t))))
            {
                error.Text = L.T("set.targetInvalid");
                return;
            }
            if (commands.Any(c => c.Keyword == k)) { error.Text = L.T("set.keywordExists"); return; }
            commands.Add(new CustomCommand { Keyword = k, Title = title.Text.Trim().Length > 0 ? title.Text.Trim() : k, Target = t });
            Change(s => s.CustomCommands = [.. commands]);
            kw.Clear(); title.Clear(); target.Clear();
        });
        Grid.SetColumn(title, 2); Grid.SetColumn(target, 4); Grid.SetColumn(add, 6);
        form.Children.Add(kw); form.Children.Add(title); form.Children.Add(target); form.Children.Add(add);
        p.Children.Add(form);
        p.Children.Add(error);
        var del = Btn("set.removeSelected", Glyphs.Delete, (_, _) =>
        {
            if (list.SelectedItem is CustomCommand c) { commands.Remove(c); Change(s => s.CustomCommands = [.. commands]); }
        }, "Btn.Ghost");
        del.HorizontalAlignment = HorizontalAlignment.Left;
        del.Margin = new Thickness(0, 4, 0, 12);
        p.Children.Add(del);

        // Aliases
        p.Children.Add(new Border { Height = 1, Background = (Brush)FindResource("BorderBrush") });
        p.Children.Add(new TextBlock { Text = L.T("set.aliases"), Foreground = (Brush)FindResource("Text"), FontSize = 14, Margin = new Thickness(0, 12, 0, 2) });
        p.Children.Add(new TextBlock { Text = L.T("set.aliasesDesc"), Style = (Style)FindResource("T.Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        var aliases = new ObservableCollection<CommandAlias>(S.Aliases);
        var alist = new ListBox { Style = (Style)FindResource("CleanList"), ItemsSource = aliases, MaxHeight = 160, ItemTemplate = (DataTemplate)Resources["AliasTemplate"] };
        p.Children.Add(alist);
        var aform = new Grid { Margin = new Thickness(0, 8, 0, 4) };
        foreach (var w in new[] { 120.0, 8, 0, 8, 90 })
            aform.ColumnDefinitions.Add(new ColumnDefinition { Width = w == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
        var alias = new TextBox(); Ui.SetPlaceholder(alias, L.T("set.alias"));
        var expansion = new TextBox(); Ui.SetPlaceholder(expansion, L.T("set.expansion"));
        var aerror = new TextBlock { Foreground = (Brush)FindResource("Danger"), FontSize = 12 };
        var aadd = Btn("set.add", Glyphs.Add, (_, _) =>
        {
            var a = alias.Text.Trim().ToLowerInvariant();
            var x = expansion.Text.Trim();
            aerror.Text = "";
            if (a.Length == 0 || a.Contains(' ') || x.Length == 0) { aerror.Text = L.T("set.aliasInvalid"); return; }
            if (aliases.Any(i => i.Alias == a)) { aerror.Text = L.T("set.keywordExists"); return; }
            aliases.Add(new CommandAlias { Alias = a, Expansion = x });
            Change(s => s.Aliases = [.. aliases]);
            alias.Clear(); expansion.Clear();
        });
        Grid.SetColumn(expansion, 2); Grid.SetColumn(aadd, 4);
        aform.Children.Add(alias); aform.Children.Add(expansion); aform.Children.Add(aadd);
        p.Children.Add(aform);
        p.Children.Add(aerror);
        var adel = Btn("set.removeSelected", Glyphs.Delete, (_, _) =>
        {
            if (alist.SelectedItem is CommandAlias c) { aliases.Remove(c); Change(s => s.Aliases = [.. aliases]); }
        }, "Btn.Ghost");
        adel.HorizontalAlignment = HorizontalAlignment.Left;
        adel.Margin = new Thickness(0, 4, 0, 8);
        p.Children.Add(adel);
    }

    private void BuildClipboard()
    {
        var p = Section("clipboard", Glyphs.Clipboard, "set.clipboard");
        Toggle(p, "set.clipEnabled", "set.clipEnabledDesc", S.ClipboardHistoryEnabled, (s, v) => s.ClipboardHistoryEnabled = v);
        Toggle(p, "set.clipSensitive", "set.clipSensitiveDesc", S.ClipboardSkipSensitive, (s, v) => s.ClipboardSkipSensitive = v);
        Toggle(p, "set.clipImages", null, S.ClipboardSaveImages, (s, v) => s.ClipboardSaveImages = v);
        Choice(p, "set.clipRetention", "set.clipRetentionDesc",
            new[] { 1, 7, 30, 90, 365, 0 }.Select(d => (d, d == 0 ? L.T("set.forever") : L.F("set.days", d))), S.ClipboardRetentionDays, (s, v) => s.ClipboardRetentionDays = v, 140);
        Choice(p, "set.clipMax", null, new[] { 100, 500, 1000, 5000, 20000 }.Select(n => (n, n.ToString("N0", L.CultureFor(L.Current)))), S.ClipboardMaxItems, (s, v) => s.ClipboardMaxItems = v, 140);
        Toggle(p, "set.clipClearOnExit", "set.clipClearOnExitDesc", S.ClipboardClearOnExit, (s, v) => s.ClipboardClearOnExit = v);

        p.Children.Add(new Border { Height = 1, Background = (Brush)FindResource("BorderBrush"), Margin = new Thickness(0, 2, 0, 2) });
        p.Children.Add(new TextBlock { Text = L.T("set.clipExcluded"), Foreground = (Brush)FindResource("Text"), FontSize = 14, Margin = new Thickness(0, 10, 0, 2) });
        p.Children.Add(new TextBlock { Text = L.T("set.clipExcludedDesc"), Style = (Style)FindResource("T.Caption"), TextWrapping = TextWrapping.Wrap });
        var box = new TextBox { Style = (Style)FindResource("TextArea"), Height = 110, Margin = new Thickness(0, 8, 0, 8), Text = string.Join(Environment.NewLine, S.ClipboardExcludedApps), FontFamily = (FontFamily)FindResource("MonoFont") };
        box.LostFocus += (_, _) =>
        {
            var apps = box.Text.Split(['\r', '\n', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(a => Path.GetFileName(a)).Where(a => a.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (!apps.SequenceEqual(S.ClipboardExcludedApps)) Change(s => s.ClipboardExcludedApps = apps);
        };
        p.Children.Add(box);
        var clear = Btn("clipPage.clear", Glyphs.Delete, (_, _) =>
        {
            if (!ConfirmDialog.Ask(Owner, L.T("clipPage.clearTitle"), L.T("set.clipClearAllBody"), L.T("clipPage.clear"), danger: true)) return;
            _services.Clipboard.DeleteAll(keepPinned: false);
            _services.RaiseDataChanged();
        }, "Btn.Danger");
        Row(p, "set.clipClearAll", "set.clipClearAllDesc", clear);
    }

    private void BuildCurrency()
    {
        var p = Section("currency", Glyphs.Currency, "set.currency");
        Toggle(p, "set.currencyOnline", "set.currencyOnlineDesc", S.CurrencyOnline, (s, v) => s.CurrencyOnline = v);
        Choice(p, "set.defaultCurrency", null, CurrencyCatalog.All.Select(c => (c.Code, $"{c.Code} · {(L.Current == AppLanguage.Turkish ? c.NameTr : c.NameEn)}")), S.DefaultCurrency, (s, v) => s.DefaultCurrency = v, 240);
        var refresh = new StackPanel { Orientation = Orientation.Horizontal };
        _rateStatus = new TextBlock { Style = (Style)FindResource("T.Caption"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0), MaxWidth = 360, TextWrapping = TextWrapping.Wrap };
        refresh.Children.Add(_rateStatus);
        refresh.Children.Add(Btn("convPage.refresh", Glyphs.Refresh, async (_, _) =>
        {
            if (!S.CurrencyOnline) { _rateStatus.Text = L.T("currency.offlineDisabled"); return; }
            _rateStatus.Text = L.T("convPage.refreshing");
            await _services.Currency.RefreshAsync(force: true);
            UpdateRateStatus();
        }));
        Row(p, "set.rates", "set.ratesDesc", refresh);
        UpdateRateStatus();
    }

    private void OnRatesUpdated(object? s, EventArgs e) => Dispatcher.BeginInvoke(UpdateRateStatus);

    private void UpdateRateStatus()
    {
        if (_rateStatus is null) return;
        var st = _services.Currency.Status;
        _rateStatus.Text = st.Freshness == RateFreshness.Unavailable
            ? L.T("currency.unavailable") + (st.LastError is not null ? " · " + L.T("set.ratesError") : "")
            : Core.Commands.Providers.CurrencyProvider.Describe(st, L.Current);
    }

    private void BuildData()
    {
        var p = Section("data", Glyphs.Shield, "set.data");
        var paths = _services.Paths;
        var folder = new StackPanel { Orientation = Orientation.Horizontal };
        folder.Children.Add(Btn("set.openFolder", Glyphs.Open, (_, _) => _services.Executor.Execute(new OpenPathAction(paths.DataDir), Owner), "Btn.Ghost"));
        if (!paths.IsPortable)
        {
            var change = Btn("set.changeFolder", Glyphs.Folder, (_, _) => ChangeDataFolder());
            change.Margin = new Thickness(8, 0, 0, 0);
            folder.Children.Add(change);
        }
        var row = Row(p, "set.dataFolder", null, folder);
        ((StackPanel)row.Children[0]).Children.Add(new TextBlock { Text = paths.DataDir + (paths.IsPortable ? "  ·  " + L.T("set.portable") : ""), Style = (Style)FindResource("T.Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });

        var backup = new StackPanel { Orientation = Orientation.Horizontal };
        backup.Children.Add(Btn("set.backupCreate", Glyphs.Save, (_, _) => CreateBackup()));
        var restore = Btn("set.backupRestore", Glyphs.Undo, (_, _) => RestoreBackup(), "Btn.Ghost");
        restore.Margin = new Thickness(8, 0, 0, 0);
        backup.Children.Add(restore);
        Row(p, "set.backup", "set.backupDesc", backup);

        Row(p, "set.clearUsage", "set.clearUsageDesc", Btn("set.clear", Glyphs.Delete, (_, _) =>
        {
            if (ConfirmDialog.Ask(Owner, L.T("set.clearUsage"), L.T("set.clearUsageConfirm"), L.T("set.clear"), danger: true)) _services.Usage.Clear();
        }, "Btn.Ghost"));

        p.Children.Add(new Border { Height = 1, Background = (Brush)FindResource("BorderBrush"), Margin = new Thickness(0, 2, 0, 2) });
        p.Children.Add(new TextBlock { Text = L.T("set.privacyText"), Style = (Style)FindResource("T.Secondary"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 10) });
    }

    private void ChangeDataFolder()
    {
        var dlg = new OpenFolderDialog { Title = L.T("set.changeFolder") };
        if (dlg.ShowDialog(Owner) != true) return;
        var target = Path.GetFullPath(dlg.FolderName);
        if (string.Equals(target.TrimEnd('\\'), _services.Paths.DataDir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return;
        var targetDb = Path.Combine(target, "quickflow.db");
        var hasExisting = File.Exists(targetDb);
        var message = hasExisting ? L.F("set.changeFolderExisting", target) : L.F("set.changeFolderCopy", target);
        if (!ConfirmDialog.Ask(Owner, L.T("set.changeFolder"), message, L.T("set.changeAndRestart"))) return;
        try
        {
            if (!hasExisting)
            {
                // Copy the current data. Nothing in the target folder is overwritten.
                Directory.CreateDirectory(target);
                _services.Database.BackupTo(targetDb);
                var targetSettings = Path.Combine(target, "settings.json");
                if (!File.Exists(targetSettings)) File.Copy(_services.Paths.SettingsPath, targetSettings, overwrite: false);
            }
            AppPaths.SetCustomLocation(target);
            Log.Info("Data folder changed; restarting");
            ((App)Application.Current).Restart();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            Log.Error("Change data folder", ex);
            ConfirmDialog.Info(Owner, L.T("set.changeFolder"), L.T("file.error.access"));
        }
    }

    private void CreateBackup()
    {
        var dlg = new SaveFileDialog
        {
            Filter = L.T("set.backupFilter") + " (*.qfbackup)|*.qfbackup",
            FileName = $"QuickFlow-{DateTime.Now:yyyy-MM-dd-HHmm}.qfbackup",
            DefaultExt = ".qfbackup",
            OverwritePrompt = true,
            InitialDirectory = Directory.Exists(_services.Paths.BackupDir) ? _services.Paths.BackupDir : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(Owner) != true) return;
        try
        {
            BackupService.Create(_services.Database, _services.Paths.SettingsPath, dlg.FileName, AppServices.Version);
            ConfirmDialog.Info(Owner, L.T("set.backup"), L.F("set.backupDone", dlg.FileName));
        }
        catch (Exception ex)
        {
            Log.Error("Backup", ex);
            ConfirmDialog.Info(Owner, L.T("set.backup"), L.T("set.backupFailed"));
        }
    }

    private void RestoreBackup()
    {
        var dlg = new OpenFileDialog { Filter = L.T("set.backupFilter") + " (*.qfbackup;*.zip)|*.qfbackup;*.zip", CheckFileExists = true };
        if (dlg.ShowDialog(Owner) != true) return;
        string staging;
        BackupManifest manifest;
        try
        {
            (staging, manifest) = BackupService.Validate(dlg.FileName);
        }
        catch (InvalidDataException ex)
        {
            Log.Warn("Restore rejected: " + ex.Message);
            ConfirmDialog.Info(Owner, L.T("set.backupRestore"), L.T("set.restoreInvalid"));
            return;
        }
        var when = manifest.CreatedAt.ToLocalTime().ToString("g", L.CultureFor(L.Current));
        if (!ConfirmDialog.Ask(Owner, L.T("set.backupRestore"), L.F("set.restoreConfirm", when, manifest.Version), L.T("set.restoreAndRestart"), danger: true))
        {
            try { Directory.Delete(staging, true); } catch { }
            return;
        }
        try
        {
            // The restore is applied at the next start, before the database is opened.
            var pending = Path.Combine(_services.Paths.DataDir, App.PendingRestoreFolder);
            if (Directory.Exists(pending)) Directory.Delete(pending, true);
            Directory.CreateDirectory(pending);
            foreach (var f in Directory.GetFiles(staging)) File.Copy(f, Path.Combine(pending, Path.GetFileName(f)), overwrite: false);
            Directory.Delete(staging, true);
            ((App)Application.Current).Restart();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Restore staging", ex);
            ConfirmDialog.Info(Owner, L.T("set.backupRestore"), L.T("file.error.access"));
        }
    }

    private void BuildAbout()
    {
        var p = Section("about", Glyphs.Info, "set.about");
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 6) };
        head.Children.Add(new Image { Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/QuickFlow;component/Assets/QuickFlow.png")), Width = 44, Height = 44 });
        var t = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        t.Children.Add(new TextBlock { Text = "QuickFlow " + AppServices.Version, FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = (Brush)FindResource("Text") });
        t.Children.Add(new TextBlock { Text = L.T("set.aboutTagline"), Style = (Style)FindResource("T.Secondary") });
        head.Children.Add(t);
        p.Children.Add(head);
        p.Children.Add(new TextBlock { Text = L.T("set.aboutText"), Style = (Style)FindResource("T.Caption"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 10) });
        var links = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        links.Children.Add(Btn("set.openLogs", Glyphs.Open, (_, _) =>
        {
            Directory.CreateDirectory(_services.Paths.LogDir);
            _services.Executor.Execute(new OpenPathAction(_services.Paths.LogDir), Owner);
        }, "Btn.Ghost"));
        var license = Path.Combine(AppPaths.ExeDir, "LICENSE.txt");
        if (File.Exists(license))
            links.Children.Add(Btn("set.license", Glyphs.Info, (_, _) => _services.Executor.Execute(new OpenPathAction(license), Owner), "Btn.Ghost"));
        var guide = Path.Combine(AppPaths.ExeDir, "docs", L.Current == AppLanguage.Turkish ? "KULLANIM.md" : "USER_GUIDE.md");
        if (File.Exists(guide))
            links.Children.Add(Btn("set.userGuide", Glyphs.Info, (_, _) => _services.Executor.Execute(new OpenPathAction(guide), Owner), "Btn.Ghost"));
        p.Children.Add(links);
    }

    public void Dispose()
    {
        _services.FileIndex.Rebuilt -= OnIndexRebuilt;
        _services.Currency.Updated -= OnRatesUpdated;
        // If the page closes while recording, make sure the hotkey is registered again.
        if (_services.Hotkey?.Current is null) _services.ApplyHotkey();
    }
}
