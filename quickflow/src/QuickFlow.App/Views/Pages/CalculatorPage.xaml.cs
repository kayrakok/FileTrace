using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QuickFlow.Core.Calculation;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Commands.Providers;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Util;

namespace QuickFlow.App.Views.Pages;

public partial class CalculatorPage : UserControl, IPage
{
    private readonly AppServices _services;
    private readonly ObservableCollection<HistoryEntry> _history = [];
    private readonly ICommandProvider[] _special = [new DateProvider(), new FinanceProvider()];
    private string? _copyText;

    public sealed record HistoryEntry(string Expression, string Result, string CopyText);

    public CalculatorPage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        History.ItemsSource = _history;
        var tr = L.Current == AppLanguage.Turkish;
        DateExample.Content = tr ? "bugün + 45 gün" : "today + 45 days";
        DiffExample.Content = tr ? "01.01.2026 - 30.06.2026" : "2026-01-01 to 2026-06-30";
        FinanceExample.Content = tr ? "kdv 1500" : "vat 1500";
        Loaded += (_, _) => { UpdateResult(); UpdateFinance(); };
    }

    public void OnNavigated(string? argument)
    {
        if (!string.IsNullOrWhiteSpace(argument))
        {
            Input.Text = argument;
            Input.CaretIndex = Input.Text.Length;
        }
        Dispatcher.BeginInvoke(() => Input.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private SearchResult? Evaluate(string text, out string? error)
    {
        error = null;
        text = text.Trim();
        if (text.Length == 0) return null;
        var lang = L.Current;
        var ctx = new QueryContext(text, lang, DateTimeOffset.Now);
        foreach (var p in _special)
        {
            var r = p.Query(ctx).OrderByDescending(x => x.Score).FirstOrDefault();
            if (r is not null) return r;
        }
        var options = new CalcOptions { AngleInDegrees = _services.Settings.CalculatorAngleDegrees };
        var outcome = ExpressionEvaluator.Evaluate(text.TrimStart('='), options);
        if (!outcome.Success)
        {
            error = L.T(outcome.ErrorKey ?? "calc.error.syntax");
            return null;
        }
        return new SearchResult
        {
            Title = "= " + NumberFormat.Display(outcome.Value, lang),
            Subtitle = text,
            Category = ResultCategory.Calculation,
            Action = new CopyTextAction(NumberFormat.Plain(outcome.Value, lang)),
            CopyText = NumberFormat.Plain(outcome.Value, lang),
        };
    }

    private void OnInput(object sender, TextChangedEventArgs e) => UpdateResult();

    private void UpdateResult()
    {
        var r = Evaluate(Input.Text, out var error);
        if (r is not null)
        {
            ResultText.Text = r.Title;
            ResultText.Foreground = (System.Windows.Media.Brush)FindResource("Text");
            ResultSub.Text = r.Subtitle;
            _copyText = r.CopyText ?? (r.Action as CopyTextAction)?.Text ?? r.Title;
        }
        else
        {
            ResultText.Text = Input.Text.Trim().Length == 0 ? "0" : "…";
            ResultText.Foreground = (System.Windows.Media.Brush)FindResource("TextTertiary");
            ResultSub.Text = error ?? "";
            _copyText = null;
        }
        CopyButton.IsEnabled = _copyText is not null;
    }

    private void OnInputKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        if (_copyText is null) return;
        _services.SetClipboardText(_copyText);
        var expr = Input.Text.Trim();
        if (_history.Count == 0 || _history[0].Expression != expr)
        {
            _history.Insert(0, new HistoryEntry(expr, ResultText.Text.TrimStart('=', ' '), _copyText));
            while (_history.Count > 50) _history.RemoveAt(_history.Count - 1);
        }
        ResultSub.Text = L.T("launcher.copied");
        Input.SelectAll();
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (_copyText is null) return;
        _services.SetClipboardText(_copyText);
        ResultSub.Text = L.T("launcher.copied");
    }

    private void OnExample(object sender, RoutedEventArgs e)
    {
        Input.Text = (sender as Button)?.Content as string ?? "";
        Input.CaretIndex = Input.Text.Length;
        Input.Focus();
    }

    private void OnHistory(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is HistoryEntry h)
        {
            Input.Text = h.Expression;
            Input.CaretIndex = h.Expression.Length;
            Input.Focus();
        }
    }

    private void OnClearHistory(object sender, RoutedEventArgs e) => _history.Clear();

    private void OnFinance(object sender, RoutedEventArgs e) => UpdateFinance();

    private static bool Num(TextBox? box, out double v) { v = 0; return box is not null && NumberFormat.TryParseFlexible(box.Text, out v); }

    private void UpdateFinance()
    {
        if (!IsLoaded) return;
        var lang = L.Current;
        string F(double v) => NumberFormat.Display(Math.Round(v, 2), lang, 2);

        LoanResult.Text = Num(LoanAmount, out var p) && Num(LoanRate, out var r) && Num(LoanMonths, out var m) && p > 0 && r >= 0 && m >= 1 && m <= 1200
            ? FormatLoan(FinanceCalculator.Loan(p, r, (int)m, LoanMonthly.IsChecked == true))
            : L.T("calcPage.invalid");

        if (Num(VatAmount, out var a) && Num(VatRate, out var vr) && vr >= 0 && vr <= 1000)
        {
            var (net, tax, gross) = FinanceCalculator.Vat(a, vr, VatIncluded.IsChecked == true);
            VatResult.Text = L.F("calcPage.vatResult", F(net), F(tax), F(gross));
        }
        else VatResult.Text = L.T("calcPage.invalid");

        if (Num(CmpAmount, out var cp) && Num(CmpRate, out var cr) && Num(CmpYears, out var cy) && cp > 0 && cy > 0 && cy <= 200 && cr > -100)
        {
            var c = FinanceCalculator.Compound(cp, cr, cy);
            CmpResult.Text = L.F("calcPage.compoundResult", F(c.FinalAmount), F(c.Interest));
        }
        else CmpResult.Text = L.T("calcPage.invalid");

        string FormatLoan(LoanResult l) => L.F("calcPage.loanResult", F(l.MonthlyPayment), F(l.TotalPayment), F(l.TotalInterest));
    }
}
