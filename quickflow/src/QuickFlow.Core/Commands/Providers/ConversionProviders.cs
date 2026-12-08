using System.Globalization;
using System.Text.RegularExpressions;
using QuickFlow.Core.Currency;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Units;
using QuickFlow.Core.Util;

namespace QuickFlow.Core.Commands.Providers;

public sealed class UnitProvider : ICommandProvider
{
    public string Id => "units";

    private static string CategoryName(UnitCategory c, AppLanguage lang) => L.T("unitcat." + c.ToString().ToLowerInvariant(), lang);

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var text = ctx.Text;
        if (ctx.TryKeyword(["convert", "dönüştür", "donustur", "çevir", "cevir"], out var rest)) text = rest;
        if (text.Length < 2 || !char.IsDigit(text.TrimStart('-', '+')[0])) yield break;
        var req = UnitConverter.Parse(text);
        if (req is null) yield break;
        var tr = ctx.Language == AppLanguage.Turkish;
        var targets = req.To is not null ? [req.To] : UnitConverter.SuggestedTargets(req.From).ToList();
        var score = req.To is not null ? 958 : 930;
        foreach (var to in targets)
        {
            var v = UnitConverter.Convert(req.Value, req.From, to);
            var display = NumberFormat.Display(v, ctx.Language, 6);
            var plain = NumberFormat.Plain(v, ctx.Language, 6);
            yield return new SearchResult
            {
                Title = $"{display} {to.Symbol(tr)}",
                Subtitle = $"{NumberFormat.Display(req.Value, ctx.Language, 6)} {req.From.Symbol(tr)} = {display} {to.Symbol(tr)} · {to.Name(tr)} · {CategoryName(to.Category, ctx.Language)}",
                Category = ResultCategory.Conversion,
                Score = score--,
                Action = new CopyTextAction(plain),
                CopyText = plain,
                SecondaryActions = [new SecondaryAction(L.T("action.copyWithUnit", ctx.Language), new CopyTextAction($"{plain} {to.Symbol(tr)}")),
                                    new SecondaryAction(L.T("action.openConverter", ctx.Language), new OpenToolAction(ToolId.Converter, ctx.Text))],
            };
        }
    }
}

public sealed partial class CurrencyProvider(CurrencyService service) : ICommandProvider
{
    public string Id => "currency";

    [GeneratedRegex(@"^(?<amt>[-+]?\d[\d.,]*)?\s*(?<from>[\p{L}$€£¥₺₽₹₩₴]+(?:\s+lirası)?)\s*(?:(?:to|in|=|->|→|kaç|kac|ise)\s*)?(?<to>[\p{L}$€£¥₺₽₹₩₴]+)?\s*\??$", RegexOptions.IgnoreCase)]
    private static partial Regex Rx();

    [GeneratedRegex(@"^(?<from>[$€£¥₺])\s*(?<amt>\d[\d.,]*)\s*(?:(?:to|in|=|->|→)\s*)?(?<to>[\p{L}$€£¥₺]+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex SymbolFirstRx();

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var text = ctx.Text;
        var forced = false;
        if (ctx.TryKeyword(["kur", "döviz", "doviz", "currency", "fx"], out var rest))
        {
            forced = true;
            text = rest;
            if (text.Length == 0)
            {
                foreach (var r in Overview(ctx)) yield return r;
                yield break;
            }
        }
        if (text.Length < 3 || text.Length > 60) yield break;
        var m = Rx().Match(text);
        if (!m.Success) m = SymbolFirstRx().Match(text);
        if (!m.Success) yield break;
        var from = CurrencyCatalog.Find(m.Groups["from"].Value);
        if (from is null) yield break;
        var hasAmount = m.Groups["amt"].Success && m.Groups["amt"].Value.Length > 0;
        var toText = m.Groups["to"].Success ? m.Groups["to"].Value : null;
        var to = toText is null ? null : CurrencyCatalog.Find(toText);
        if (toText is not null && to is null) yield break;
        // "usd" alone is too ambiguous unless an amount, a target or the keyword ("kur usd") is present.
        if (!hasAmount && to is null && !forced) yield break;
        var amount = 1m;
        if (hasAmount)
        {
            if (!NumberFormat.TryParseFlexible(m.Groups["amt"].Value, out var a) || Math.Abs(a) > 1e15) yield break;
            amount = (decimal)a;
        }
        var targets = to is not null ? [to.Code] : DefaultTargets(from.Code);

        if (service.NeedsRefresh) _ = service.RefreshAsync();
        var status = service.Status;
        var lang = ctx.Language;
        var c = L.CultureFor(lang);
        if (status.Snapshot is null)
        {
            yield return new SearchResult
            {
                Title = L.T("currency.unavailable", lang),
                Subtitle = service.OnlineEnabled ? L.T("currency.unavailableSub", lang) : L.T("currency.offlineDisabled", lang),
                Category = ResultCategory.Currency,
                Score = 940,
                Action = new OpenToolAction(ToolId.Converter, ctx.Text),
            };
            yield break;
        }
        var score = 957;
        foreach (var code in targets)
        {
            if (!service.TryConvert(amount, from.Code, code, out var value, out status)) continue;
            var info = CurrencyCatalog.ByIsoCode(code);
            var decimals = info?.Decimals ?? 2;
            var display = value.ToString("N" + decimals, c);
            var plain = value.ToString("F" + decimals, c);
            var rate = status.Snapshot!.Rate(from.Code, code);
            yield return new SearchResult
            {
                Title = $"{display} {code}",
                Subtitle = $"{amount.ToString("N2", c)} {from.Code} → {code} · 1 {from.Code} = {rate.ToString("N4", c)} {code} · {Describe(status, lang)}",
                Warning = status.Freshness == RateFreshness.Stale ? StaleWarning(status, lang) : null,
                Category = ResultCategory.Currency,
                Score = score--,
                Action = new CopyTextAction(plain),
                CopyText = plain,
                SecondaryActions = [new SecondaryAction(L.T("action.openConverter", lang), new OpenToolAction(ToolId.Converter, ctx.Text))],
            };
        }
    }

    private IEnumerable<SearchResult> Overview(QueryContext ctx)
    {
        if (service.NeedsRefresh) _ = service.RefreshAsync();
        var status = service.Status;
        var lang = ctx.Language;
        var c = L.CultureFor(lang);
        if (status.Snapshot is null)
        {
            yield return new SearchResult { Title = L.T("currency.unavailable", lang), Subtitle = L.T("currency.unavailableSub", lang), Category = ResultCategory.Currency, Score = 940, Action = new OpenToolAction(ToolId.Converter) };
            yield break;
        }
        var score = 940;
        foreach (var code in new[] { "USD", "EUR", "GBP", "CHF" })
        {
            if (!service.TryConvert(1, code, "TRY", out var v, out status)) continue;
            yield return new SearchResult
            {
                Title = $"1 {code} = {v.ToString("N4", c)} TRY",
                Subtitle = Describe(status, lang),
                Warning = status.Freshness == RateFreshness.Stale ? StaleWarning(status, lang) : null,
                Category = ResultCategory.Currency,
                Score = score--,
                Action = new CopyTextAction(v.ToString("F4", c)),
                CopyText = v.ToString("F4", c),
            };
        }
    }

    private static string[] DefaultTargets(string from) => from == "TRY" ? ["USD", "EUR", "GBP"] : from == "USD" ? ["TRY", "EUR"] : ["TRY", "USD"];

    public static string Describe(CurrencyStatus status, AppLanguage lang)
    {
        var snap = status.Snapshot!;
        var c = L.CultureFor(lang);
        var rateDate = snap.RateDate.ToString("d", c);
        var fetched = snap.FetchedAt.ToLocalTime().ToString("g", c);
        return status.Freshness == RateFreshness.Current
            ? L.F("currency.current", lang, snap.Source, rateDate, fetched)
            : L.F("currency.lastKnown", lang, snap.Source, rateDate, fetched);
    }

    public static string StaleWarning(CurrencyStatus status, AppLanguage lang)
    {
        var age = DateTimeOffset.UtcNow - status.Snapshot!.FetchedAt;
        var ageText = age.TotalDays >= 1 ? L.F("time.daysAgo", lang, (int)age.TotalDays) : L.F("time.hoursAgo", lang, Math.Max(1, (int)age.TotalHours));
        return L.F("currency.staleWarning", lang, ageText);
    }
}
