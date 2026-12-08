using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using QuickFlow.App.Controls;
using QuickFlow.Core.Commands.Providers;
using QuickFlow.Core.Currency;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Units;
using QuickFlow.Core.Util;

namespace QuickFlow.App.Views.Pages;

public partial class ConverterPage : UserControl, IPage, IDisposable
{
    private readonly AppServices _services;
    private UnitCategory _category = UnitCategory.Length;
    private bool _refreshing;
    // True until construction finishes: XAML initial values (Text="1", Text="100") raise change events
    // inside InitializeComponent, before the combo boxes declared after them exist.
    private bool _suppress = true;

    public sealed record UnitOption(UnitDef Unit, string Label);
    public sealed record CurrencyOption(string Code, string Label);
    public sealed record UnitValueRow(string Name, string Value);

    public ConverterPage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        var tr = L.Current == AppLanguage.Turkish;
        foreach (var cat in Enum.GetValues<UnitCategory>())
        {
            var rb = new RadioButton { Style = (Style)FindResource("Segment"), GroupName = "ucat", Content = L.T("unitcat." + cat.ToString().ToLowerInvariant()), Tag = cat, IsChecked = cat == _category, Margin = new Thickness(0, 0, 4, 4) };
            rb.Checked += (_, _) => SetCategory(cat);
            CategoryPanel.Children.Add(rb);
        }
        var currencies = CurrencyCatalog.All.Select(c => new CurrencyOption(c.Code, $"{c.Code} · {(tr ? c.NameTr : c.NameEn)}")).ToList();
        FromCur.ItemsSource = currencies;
        ToCur.ItemsSource = currencies;
        FromCur.SelectedItem = currencies.FirstOrDefault(c => c.Code == "USD");
        ToCur.SelectedItem = currencies.FirstOrDefault(c => c.Code == _services.Settings.DefaultCurrency && c.Code != "USD") ?? currencies.FirstOrDefault(c => c.Code == "EUR");
        _suppress = false;
        SetCategory(_category);
        _services.Currency.Updated += OnRatesUpdated;
    }

    /// <summary>Argument "currency" or "currency:100 usd eur" opens the currency tab; "10 km mile" fills the unit converter.</summary>
    public void OnNavigated(string? argument)
    {
        if (argument is null) return;
        if (argument.StartsWith("currency", StringComparison.OrdinalIgnoreCase))
        {
            TabCurrency.IsChecked = true;
            return;
        }
        var req = UnitConverter.Parse(argument);
        if (req is null) return;
        TabUnits.IsChecked = true;
        SetCategory(req.From.Category);
        _suppress = true;
        UnitValue.Text = NumberFormat.Plain(req.Value, L.Current);
        FromUnit.SelectedItem = ((IEnumerable<UnitOption>)FromUnit.ItemsSource).First(o => o.Unit == req.From);
        var to = req.To ?? UnitConverter.SuggestedTargets(req.From).FirstOrDefault();
        if (to is not null) ToUnit.SelectedItem = ((IEnumerable<UnitOption>)ToUnit.ItemsSource).First(o => o.Unit == to);
        _suppress = false;
        UpdateUnits();
    }

    private void OnTab(object sender, RoutedEventArgs e)
    {
        if (UnitsPanel is null) return;
        var cur = TabCurrency.IsChecked == true;
        UnitsPanel.Visibility = cur ? Visibility.Collapsed : Visibility.Visible;
        CurrencyPanel.Visibility = cur ? Visibility.Visible : Visibility.Collapsed;
        if (cur)
        {
            UpdateCurrency();
            if (_services.Currency.NeedsRefresh) _ = RefreshRates(false);
        }
    }

    // ---------- Units ----------

    private void SetCategory(UnitCategory cat)
    {
        _category = cat;
        foreach (var rb in CategoryPanel.Children.OfType<RadioButton>()) rb.IsChecked = (UnitCategory)rb.Tag == cat;
        var tr = L.Current == AppLanguage.Turkish;
        var units = UnitCatalog.InCategory(cat).Select(u => new UnitOption(u, $"{u.Name(tr)} ({u.Symbol(tr)})")).ToList();
        _suppress = true;
        FromUnit.ItemsSource = units;
        ToUnit.ItemsSource = units;
        FromUnit.SelectedIndex = 0;
        var suggested = UnitConverter.SuggestedTargets(units[0].Unit).FirstOrDefault();
        ToUnit.SelectedItem = units.FirstOrDefault(u => u.Unit == suggested) ?? units[Math.Min(1, units.Count - 1)];
        _suppress = false;
        UpdateUnits();
    }

    private void OnUnitChanged(object sender, RoutedEventArgs e) => UpdateUnits();

    private void UpdateUnits()
    {
        if (_suppress || FromUnit?.SelectedItem is not UnitOption from || ToUnit.SelectedItem is not UnitOption to) return;
        var lang = L.Current;
        var tr = lang == AppLanguage.Turkish;
        if (!NumberFormat.TryParseFlexible(UnitValue.Text, out var v))
        {
            UnitResult.Text = "";
            UnitFormula.Text = UnitValue.Text.Trim().Length == 0 ? "" : L.T("calcPage.invalid");
            AllUnits.ItemsSource = null;
            return;
        }
        var result = UnitConverter.Convert(v, from.Unit, to.Unit);
        UnitResult.Text = NumberFormat.Display(result, lang);
        var one = UnitConverter.Convert(1, from.Unit, to.Unit);
        UnitFormula.Text = from.Unit.Offset == 0 && to.Unit.Offset == 0
            ? $"1 {from.Unit.Symbol(tr)} = {NumberFormat.Display(one, lang)} {to.Unit.Symbol(tr)}"
            : $"{NumberFormat.Display(v, lang)} {from.Unit.Symbol(tr)} = {NumberFormat.Display(result, lang)} {to.Unit.Symbol(tr)}";
        AllUnits.ItemsSource = UnitCatalog.InCategory(_category).Where(u => u != from.Unit)
            .Select(u => new UnitValueRow(u.Name(tr), $"{NumberFormat.Display(UnitConverter.Convert(v, from.Unit, u), lang)} {u.Symbol(tr)}")).ToList();
    }

    private void OnSwapUnits(object sender, RoutedEventArgs e)
    {
        _suppress = true;
        (FromUnit.SelectedItem, ToUnit.SelectedItem) = (ToUnit.SelectedItem, FromUnit.SelectedItem);
        _suppress = false;
        UpdateUnits();
    }

    private void OnCopyUnit(object sender, RoutedEventArgs e)
    {
        if (FromUnit.SelectedItem is UnitOption from && ToUnit.SelectedItem is UnitOption to && NumberFormat.TryParseFlexible(UnitValue.Text, out var v))
            _services.SetClipboardText(NumberFormat.Plain(UnitConverter.Convert(v, from.Unit, to.Unit), L.Current));
    }

    // ---------- Currency ----------

    private void OnRatesUpdated(object? s, EventArgs e) => Dispatcher.BeginInvoke(UpdateCurrency);

    private async Task RefreshRates(bool force)
    {
        if (_refreshing) return;
        _refreshing = true;
        RefreshButton.IsEnabled = false;
        RateDetail.Text = L.T("convPage.refreshing");
        try { await _services.Currency.RefreshAsync(force); }
        finally
        {
            _refreshing = false;
            RefreshButton.IsEnabled = true;
            UpdateCurrency();
        }
    }

    private void OnRefreshRates(object sender, RoutedEventArgs e)
    {
        if (!_services.Settings.CurrencyOnline)
        {
            RateDetail.Text = L.T("currency.offlineDisabled");
            return;
        }
        _ = RefreshRates(true);
    }

    private void OnCurrencyChanged(object sender, RoutedEventArgs e) => UpdateCurrency();

    private void UpdateCurrency()
    {
        if (_suppress || RateBanner is null) return;
        var lang = L.Current;
        var status = _services.Currency.Status;
        switch (status.Freshness)
        {
            case RateFreshness.Current:
                SetBanner("SuccessSoft", "Success", Glyphs.Check, L.T("convPage.ratesCurrent"), CurrencyProvider.Describe(status, lang));
                break;
            case RateFreshness.Stale:
                // Never present old rates as live: show the age prominently.
                SetBanner("WarningSoft", "Warning", Glyphs.Warning, CurrencyProvider.StaleWarning(status, lang), CurrencyProvider.Describe(status, lang));
                break;
            default:
                SetBanner("DangerSoft", "Danger", Glyphs.Warning, L.T("currency.unavailable"),
                    _services.Settings.CurrencyOnline ? L.T("currency.unavailableSub") : L.T("currency.offlineDisabled"));
                break;
        }

        if (FromCur.SelectedItem is not CurrencyOption from || ToCur.SelectedItem is not CurrencyOption to) return;
        if (!decimal.TryParse(NormalizeDecimal(CurAmount.Text), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
        {
            CurResult.Text = "";
            CurRateLine.Text = CurAmount.Text.Trim().Length == 0 ? "" : L.T("calcPage.invalid");
            return;
        }
        if (_services.Currency.TryConvert(amount, from.Code, to.Code, out var result, out var st))
        {
            var c = L.CultureFor(lang);
            var decimals = CurrencyCatalog.ByIsoCode(to.Code)?.Decimals ?? 2;
            CurResult.Text = result.ToString("N" + decimals, c);
            var rate = st.Snapshot!.Rate(from.Code, to.Code);
            CurRateLine.Text = $"1 {from.Code} = {rate.ToString("N4", c)} {to.Code}" + (st.Freshness == RateFreshness.Stale ? "  ·  " + L.T("convPage.notLive") : "");
        }
        else
        {
            CurResult.Text = "";
            CurRateLine.Text = status.Snapshot is null ? L.T("currency.unavailable") : L.T("convPage.unsupported");
        }
    }

    private void SetBanner(string bg, string fg, string glyph, string title, string detail)
    {
        RateBanner.Background = (Brush)FindResource(bg);
        RateGlyph.Foreground = (Brush)FindResource(fg);
        RateGlyph.Text = glyph;
        RateTitle.Text = title;
        RateDetail.Text = detail;
    }

    /// <summary>Accepts "1.234,56", "1,234.56", "1234,5" and "1234.5".</summary>
    internal static string NormalizeDecimal(string s)
    {
        s = s.Trim().Replace(" ", "").Replace(" ", "");
        var lastComma = s.LastIndexOf(',');
        var lastDot = s.LastIndexOf('.');
        if (lastComma > lastDot) s = s.Replace(".", "").Replace(',', '.');
        else if (lastDot > lastComma && lastComma >= 0) s = s.Replace(",", "");
        else if (lastComma >= 0 && lastDot < 0) s = s.Replace(',', '.');
        return s;
    }

    private void OnSwapCurrency(object sender, RoutedEventArgs e)
    {
        _suppress = true;
        (FromCur.SelectedItem, ToCur.SelectedItem) = (ToCur.SelectedItem, FromCur.SelectedItem);
        _suppress = false;
        UpdateCurrency();
    }

    private void OnCopyCurrency(object sender, RoutedEventArgs e)
    {
        if (CurResult.Text.Length > 0) _services.SetClipboardText(CurResult.Text);
    }

    public void Dispose() => _services.Currency.Updated -= OnRatesUpdated;
}
