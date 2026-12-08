using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Text;

namespace QuickFlow.App.Views.Pages;

public partial class TextToolsPage : UserControl, IPage
{
    private readonly AppServices _services;
    private readonly DispatcherTimer _statsTimer;
    private readonly DispatcherTimer _diffTimer;

    public sealed record DiffRow(string Left, string Right, string Marker, string Text);

    public TextToolsPage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        _statsTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Background, (_, _) => { _statsTimer!.Stop(); UpdateStats(); }, Dispatcher);
        _diffTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(300), DispatcherPriority.Background, (_, _) => { _diffTimer!.Stop(); RunDiff(); }, Dispatcher);
        _statsTimer.Stop();
        _diffTimer.Stop();
        BuildOps();
        UpdateStats();
    }

    public void OnNavigated(string? argument)
    {
        if (argument == "compare")
        {
            TabCompare.IsChecked = true;
            return;
        }
        TabTransform.IsChecked = true;
        if (!string.IsNullOrEmpty(argument)) InputBox.Text = argument;
        Dispatcher.BeginInvoke(() => InputBox.Focus(), DispatcherPriority.Input);
    }

    /// <summary>Adds an operation chip. <paramref name="labelOrKey"/> is a string key or a literal label (e.g. "camelCase").</summary>
    private void Add(Panel panel, string labelOrKey, Func<string, string> op)
    {
        var label = Strings.Table.ContainsKey(labelOrKey) ? L.T(labelOrKey) : labelOrKey;
        var b = new Button { Content = label, Style = (Style)FindResource("Chip") };
        b.Click += (_, _) => Apply(label, op);
        panel.Children.Add(b);
    }

    private void BuildOps()
    {
        var culture = L.CultureFor(L.Current);
        Add(CaseOps, "text.case.upper", t => TextTools.ChangeCase(t, CaseMode.Upper, culture));
        Add(CaseOps, "text.case.lower", t => TextTools.ChangeCase(t, CaseMode.Lower, culture));
        Add(CaseOps, "text.case.title", t => TextTools.ChangeCase(t, CaseMode.Title, culture));
        Add(CaseOps, "textPage.sentence", t => TextTools.ChangeCase(t, CaseMode.Sentence, culture));
        Add(CaseOps, "textPage.toggle", t => TextTools.ChangeCase(t, CaseMode.Toggle, culture));
        Add(CaseOps, "camelCase", t => TextTools.ChangeCase(t, CaseMode.Camel, culture));
        Add(CaseOps, "PascalCase", t => TextTools.ChangeCase(t, CaseMode.Pascal, culture));
        Add(CaseOps, "snake_case", t => TextTools.ChangeCase(t, CaseMode.Snake, culture));
        Add(CaseOps, "kebab-case", t => TextTools.ChangeCase(t, CaseMode.Kebab, culture));
        Add(CaseOps, "CONSTANT_CASE", t => TextTools.ChangeCase(t, CaseMode.Constant, culture));

        Add(LineOps, "textPage.cleanSpaces", t => TextTools.CleanWhitespace(t));
        Add(LineOps, "textPage.removeSpaces", TextTools.RemoveAllWhitespace);
        Add(LineOps, "textPage.sortAz", t => TextTools.SortLines(t, false, true, culture));
        Add(LineOps, "textPage.sortZa", t => TextTools.SortLines(t, true, true, culture));
        Add(LineOps, "textPage.dedupe", t => TextTools.RemoveDuplicateLines(t));
        Add(LineOps, "textPage.removeEmpty", TextTools.RemoveEmptyLines);
        Add(LineOps, "textPage.reverseLines", TextTools.ReverseLines);
        Add(LineOps, "textPage.numberLines", t => TextTools.NumberLines(t));
        Add(LineOps, "textPage.shuffle", t => TextTools.ShuffleLines(t));

        Add(EncodeOps, "URL encode", TextTools.UrlEncode);
        Add(EncodeOps, "URL decode", t => TextTools.TryUrlDecode(t, out var r) ? r : throw new FormatException(L.T("textPage.invalidUrl")));
        Add(EncodeOps, "Base64", TextTools.Base64Encode);
        Add(EncodeOps, "Base64 decode", t => TextTools.TryBase64Decode(t, out var r) ? r : throw new FormatException(L.T("text.base64.invalid")));
        Add(EncodeOps, "HTML encode", TextTools.HtmlEncode);
        Add(EncodeOps, "HTML decode", TextTools.HtmlDecode);

        foreach (var k in Enum.GetValues<HashAlgorithmKind>())
            Add(HashOps, k.ToString().ToUpperInvariant().Replace("SHA", "SHA-"), t => TextTools.Hash(t, k));

        Add(OtherOps, "textPage.jsonFormat", t => FormatJson(t, true));
        Add(OtherOps, "textPage.jsonMinify", t => FormatJson(t, false));
        Add(OtherOps, "text.slug", TextTools.Slugify);
        Add(OtherOps, "text.reverse", TextTools.ReverseText);
        Add(OtherOps, "UUID v4", _ => TextTools.NewUuid());
        Add(OtherOps, "UUID v7", _ => TextTools.NewUuidV7());
    }

    private static string FormatJson(string t, bool indent)
    {
        var r = TextTools.FormatJson(t, indent);
        if (r.Valid) return r.Formatted!;
        var where = r.Line is { } line ? L.F("textPage.jsonAt", line + 1, (r.Position ?? 0) + 1) : "";
        throw new FormatException(L.T("text.json.invalid") + where + (r.Error is { Length: > 0 } ? " — " + r.Error : ""));
    }

    private void Apply(string label, Func<string, string> op)
    {
        var input = InputBox.Text;
        if (input.Length > TextTools.MaxInput)
        {
            OutputInfo.Text = L.T("textPage.tooLarge");
            return;
        }
        try
        {
            OutputBox.Text = op(input);
            OutputInfo.Text = L.F("textPage.applied", label, OutputBox.Text.Length.ToString("N0", L.CultureFor(L.Current)));
            OutputInfo.Foreground = (System.Windows.Media.Brush)FindResource("TextTertiary");
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            OutputInfo.Text = ex.Message;
            OutputInfo.Foreground = (System.Windows.Media.Brush)FindResource("Danger");
        }
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e)
    {
        _statsTimer.Stop();
        _statsTimer.Start();
    }

    private void UpdateStats()
    {
        var s = TextTools.Stats(InputBox.Text);
        var c = L.CultureFor(L.Current);
        InputStats.Text = L.F("textPage.stats", s.Characters.ToString("N0", c), s.CharactersNoSpaces.ToString("N0", c), s.Words.ToString("N0", c),
            s.Lines.ToString("N0", c), s.Bytes.ToString("N0", c), Math.Max(1, (int)Math.Ceiling(s.ReadingTime.TotalMinutes)));
    }

    private void OnPaste(object sender, RoutedEventArgs e)
    {
        try
        {
            if (Clipboard.ContainsText()) InputBox.Text = Clipboard.GetText();
        }
        catch (System.Runtime.InteropServices.ExternalException) { }
    }

    private void OnUseAsInput(object sender, RoutedEventArgs e)
    {
        if (OutputBox.Text.Length > 0) InputBox.Text = OutputBox.Text;
    }

    private void OnCopyOutput(object sender, RoutedEventArgs e)
    {
        if (OutputBox.Text.Length == 0) return;
        _services.SetClipboardText(OutputBox.Text);
        OutputInfo.Text = L.T("launcher.copied");
    }

    private void OnTab(object sender, RoutedEventArgs e)
    {
        if (TransformPanel is null) return;
        var compare = TabCompare.IsChecked == true;
        TransformPanel.Visibility = compare ? Visibility.Collapsed : Visibility.Visible;
        ComparePanel.Visibility = compare ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCompareChanged(object sender, RoutedEventArgs e)
    {
        _diffTimer.Stop();
        _diffTimer.Start();
    }

    private async void RunDiff()
    {
        var left = LeftBox.Text;
        var right = RightBox.Text;
        var ic = IgnoreCase.IsChecked == true;
        var iw = IgnoreWs.IsChecked == true;
        if (left.Length == 0 && right.Length == 0)
        {
            DiffList.ItemsSource = null;
            DiffSummary.Text = "";
            return;
        }
        try
        {
            var r = await Task.Run(() => TextDiff.Compare(left, right, ic, iw));
            if (left != LeftBox.Text || right != RightBox.Text) return; // stale
            DiffList.ItemsSource = r.Lines.Select(l => new DiffRow(
                l.LeftNumber?.ToString() ?? "", l.RightNumber?.ToString() ?? "",
                l.Kind switch { DiffKind.Added => "+", DiffKind.Removed => "−", _ => "" }, l.Text)).ToList();
            DiffSummary.Text = r.Identical ? L.T("textPage.identical") : L.F("textPage.diffSummary", r.Added, r.Removed, r.Unchanged);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            DiffSummary.Text = L.T("textPage.tooLarge");
        }
    }
}
