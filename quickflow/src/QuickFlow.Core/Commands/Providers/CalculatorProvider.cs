using System.Text.RegularExpressions;
using QuickFlow.Core.Calculation;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Util;

namespace QuickFlow.Core.Commands.Providers;

public sealed partial class CalculatorProvider(Func<CalcOptions> options) : ICommandProvider
{
    public string Id => "calc";

    [GeneratedRegex(@"\d{1,4}[./-]\d{1,2}[./-]\d{1,4}")]
    private static partial Regex DateLike();

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var text = ctx.Text;
        var forced = text.StartsWith('=');
        if (forced) text = text[1..].Trim();
        else if (ctx.TryKeyword(["calc", "hesap", "hesapla"], out var r)) { text = r; forced = true; }
        if (text.Length == 0) yield break;
        if (!forced && (DateLike().IsMatch(text) || !text.Any(char.IsDigit) && !text.Contains("pi", StringComparison.OrdinalIgnoreCase) && !text.Contains('π'))) yield break;

        var ev = new ExpressionEvaluator(options());
        var outcome = ev.Run(text);
        if (outcome.Success)
        {
            if (!forced && ev.OperationCount == 0) yield break; // a plain number is not a calculation
            var display = NumberFormat.Display(outcome.Value, ctx.Language);
            var plain = NumberFormat.Plain(outcome.Value, ctx.Language);
            yield return new SearchResult
            {
                Title = "= " + display,
                Subtitle = L.F("calc.subtitle", ctx.Language, text),
                Category = ResultCategory.Calculation,
                Score = 960,
                Action = new CopyTextAction(plain),
                CopyText = plain,
                SecondaryActions =
                [
                    new SecondaryAction(L.T("action.copyExpression", ctx.Language), new CopyTextAction($"{text} = {plain}")),
                    new SecondaryAction(L.T("action.openCalculator", ctx.Language), new OpenToolAction(ToolId.Calculator, text)),
                ],
            };
        }
        else if (forced)
        {
            yield return new SearchResult
            {
                Title = L.T(outcome.ErrorKey ?? "calc.error.syntax", ctx.Language),
                Subtitle = text,
                Category = ResultCategory.Calculation,
                Score = 900,
                Action = new OpenToolAction(ToolId.Calculator, text),
            };
        }
    }
}

public sealed class DateProvider : ICommandProvider
{
    public string Id => "date";

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        if (ctx.Text.Length < 5) yield break;
        var today = DateOnly.FromDateTime(ctx.Now.LocalDateTime);
        var r = DateCalculator.TryEvaluate(ctx.Text, today);
        if (r is null) yield break;
        var c = L.CultureFor(ctx.Language);
        var lang = ctx.Language;
        string title, subtitle;
        switch (r.Kind)
        {
            case DateQueryKind.Offset:
                title = r.To.ToString("d MMMM yyyy, dddd", c);
                subtitle = L.F("date.offsetSubtitle", lang, r.From.ToString("d MMMM yyyy", c), Math.Abs(r.Days).ToString("N0", c));
                break;
            default:
                var (y, m, d) = r.Ymd();
                title = L.F("date.days", lang, Math.Abs(r.Days).ToString("N0", c));
                var parts = new List<string>();
                if (y > 0) parts.Add(L.F("date.years", lang, y));
                if (m > 0) parts.Add(L.F("date.months", lang, m));
                if (d > 0 || parts.Count == 0) parts.Add(L.F("date.daysShort", lang, d));
                var ymd = string.Join(" ", parts);
                var weeks = L.F("date.weeks", lang, r.Weeks, r.RemainderDays);
                subtitle = r.Kind switch
                {
                    DateQueryKind.Until when r.Days < 0 => L.F("date.passed", lang, r.To.ToString("d MMMM yyyy", c), ymd),
                    DateQueryKind.Until => L.F("date.until", lang, r.To.ToString("d MMMM yyyy, dddd", c), ymd, weeks),
                    DateQueryKind.Since => L.F("date.since", lang, r.From.ToString("d MMMM yyyy", c), ymd),
                    _ => $"{r.From.ToString("d MMM yyyy", c)} → {r.To.ToString("d MMM yyyy", c)} · {ymd} · {weeks}",
                };
                break;
        }
        var copy = r.Kind == DateQueryKind.Offset ? r.To.ToString("d", c) : Math.Abs(r.Days).ToString(c);
        yield return new SearchResult
        {
            Title = title,
            Subtitle = subtitle,
            Category = ResultCategory.Calculation,
            Score = 955,
            Action = new CopyTextAction(copy),
            CopyText = copy,
        };
    }
}

public sealed partial class FinanceProvider : ICommandProvider
{
    public string Id => "finance";

    [GeneratedRegex(@"^%?\s*(?<n>\d+(?:[.,]\d+)?)\s*%?$")]
    private static partial Regex PercentRx();

    private static bool TryNum(string s, out double v) => NumberFormat.TryParseFlexible(s.Trim().TrimEnd('%').TrimStart('%'), out v);

    private static bool TryPercent(string s, out double v)
    {
        v = 0;
        var m = PercentRx().Match(s.Trim());
        return m.Success && NumberFormat.TryParseFlexible(m.Groups["n"].Value, out v);
    }

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var lang = ctx.Language;
        var c = L.CultureFor(lang);
        string Money(double v) => v.ToString("N2", c);
        var args = ctx.Rest.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();

        if (ctx.TryKeyword(["loan", "kredi", "taksit", "mortgage"], out _))
        {
            var monthly = ctx.Keyword is "kredi" or "taksit";
            if (args.RemoveAll(a => a is "aylık" or "aylik" or "monthly") > 0) monthly = true;
            if (args.RemoveAll(a => a is "yıllık" or "yillik" or "yearly" or "annual") > 0) monthly = false;
            if (args.Count >= 3 && TryNum(args[0], out var p) && TryPercent(args[1], out var rate) && int.TryParse(args[2], out var months) && p > 0 && months is > 0 and <= 1200)
            {
                var res = FinanceCalculator.Loan(p, rate, months, monthly);
                yield return new SearchResult
                {
                    Title = L.F("finance.loan.title", lang, Money(res.MonthlyPayment), months),
                    Subtitle = L.F(monthly ? "finance.loan.subMonthly" : "finance.loan.subYearly", lang, Money(p), rate.ToString("0.##", c), Money(res.TotalPayment), Money(res.TotalInterest)),
                    Category = ResultCategory.Calculation,
                    Score = 950,
                    Action = new CopyTextAction(res.MonthlyPayment.ToString("0.00", c)),
                    CopyText = res.MonthlyPayment.ToString("0.00", c),
                };
            }
            else yield return Hint(L.T("finance.loan.hint", lang));
            yield break;
        }

        if (ctx.TryKeyword(["compound", "bileşik", "bilesik", "faiz", "interest"], out _))
        {
            if (args.Count >= 3 && TryNum(args[0], out var p) && TryPercent(args[1], out var rate) && TryNum(args[2], out var years) && years is > 0 and <= 200)
            {
                var res = FinanceCalculator.Compound(p, rate, years, 1);
                yield return new SearchResult
                {
                    Title = Money(res.FinalAmount),
                    Subtitle = L.F("finance.compound.sub", lang, Money(p), rate.ToString("0.##", c), years.ToString("0.##", c), Money(res.Interest)),
                    Category = ResultCategory.Calculation,
                    Score = 950,
                    Action = new CopyTextAction(res.FinalAmount.ToString("0.00", c)),
                    CopyText = res.FinalAmount.ToString("0.00", c),
                };
            }
            else yield return Hint(L.T("finance.compound.hint", lang));
            yield break;
        }

        if (ctx.TryKeyword(["kdv", "vat", "tax", "vergi"], out _))
        {
            if (args.Count >= 1 && TryNum(args[0], out var amount))
            {
                var rate = 20.0;
                if (args.Count >= 2 && !TryPercent(args[1], out rate)) yield break;
                var plus = FinanceCalculator.Vat(amount, rate, false);
                var incl = FinanceCalculator.Vat(amount, rate, true);
                yield return new SearchResult
                {
                    Title = L.F("finance.vat.plus", lang, Money(plus.Gross)),
                    Subtitle = L.F("finance.vat.plusSub", lang, Money(amount), rate.ToString("0.##", c), Money(plus.Tax)),
                    Category = ResultCategory.Calculation, Score = 950,
                    Action = new CopyTextAction(plus.Gross.ToString("0.00", c)), CopyText = plus.Gross.ToString("0.00", c),
                };
                yield return new SearchResult
                {
                    Title = L.F("finance.vat.minus", lang, Money(incl.Net)),
                    Subtitle = L.F("finance.vat.minusSub", lang, Money(amount), rate.ToString("0.##", c), Money(incl.Tax)),
                    Category = ResultCategory.Calculation, Score = 949,
                    Action = new CopyTextAction(incl.Net.ToString("0.00", c)), CopyText = incl.Net.ToString("0.00", c),
                };
            }
            else yield return Hint(L.T("finance.vat.hint", lang));
            yield break;
        }

        if (ctx.TryKeyword(["discount", "indirim", "iskonto"], out _))
        {
            if (args.Count >= 2 && TryNum(args[0], out var price) && TryPercent(args[1], out var pct))
            {
                var (final, saved) = FinanceCalculator.Discount(price, pct);
                yield return new SearchResult
                {
                    Title = Money(final),
                    Subtitle = L.F("finance.discount.sub", lang, Money(price), pct.ToString("0.##", c), Money(saved)),
                    Category = ResultCategory.Calculation, Score = 950,
                    Action = new CopyTextAction(final.ToString("0.00", c)), CopyText = final.ToString("0.00", c),
                };
            }
            else yield return Hint(L.T("finance.discount.hint", lang));
            yield break;
        }

        if (ctx.TryKeyword(["change", "değişim", "degisim", "fark"], out _))
        {
            if (args.Count >= 2 && TryNum(args[0], out var a) && TryNum(args[1], out var b))
            {
                var pc = FinanceCalculator.PercentChange(a, b);
                if (double.IsNaN(pc)) yield break;
                var t = (pc >= 0 ? "+" : "") + pc.ToString("0.##", c) + "%";
                yield return new SearchResult
                {
                    Title = t,
                    Subtitle = L.F("finance.change.sub", lang, a.ToString("N2", c), b.ToString("N2", c)),
                    Category = ResultCategory.Calculation, Score = 950,
                    Action = new CopyTextAction(t), CopyText = t,
                };
            }
        }
    }

    private static SearchResult Hint(string text) => new()
    {
        Title = text,
        Category = ResultCategory.Info,
        Score = 900,
    };
}
