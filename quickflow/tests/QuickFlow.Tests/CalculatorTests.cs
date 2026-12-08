using QuickFlow.Core.Calculation;

namespace QuickFlow.Tests;

public class CalculatorTests
{
    private static double Eval(string s)
    {
        var r = ExpressionEvaluator.Evaluate(s);
        Assert.True(r.Success, $"'{s}' failed: {r.ErrorKey}");
        return r.Value;
    }

    [Theory]
    [InlineData("250 / 5", 50)]
    [InlineData("2 + 3 * 4", 14)]
    [InlineData("(2 + 3) * 4", 20)]
    [InlineData("2 ^ 10", 1024)]
    [InlineData("2 ** 3", 8)]
    [InlineData("-2 ^ 2", -4)]
    [InlineData("2 ^ -1", 0.5)]
    [InlineData("2 ^ 3 ^ 2", 512)]
    [InlineData("10 - 2 - 3", 5)]
    [InlineData("100 / 10 / 2", 5)]
    [InlineData("7 mod 3", 1)]
    [InlineData("-7 mod 3", 2)]
    [InlineData("5!", 120)]
    [InlineData("0!", 1)]
    [InlineData("3 × 4 ÷ 2", 6)]
    [InlineData("1,5 + 2", 3.5)]
    [InlineData("1.5 * 2", 3)]
    [InlineData("2pi", 2 * Math.PI)]
    [InlineData("2(3+4)", 14)]
    [InlineData("(1+2)(3+4)", 21)]
    [InlineData("sqrt(16) + 1", 5)]
    [InlineData("sqrt 16", 4)]
    [InlineData("kök(9)", 3)]
    [InlineData("abs(-3)", 3)]
    [InlineData("round(2.567, 2)", 2.57)]
    [InlineData("round(2.5)", 3)]
    [InlineData("floor(2.9) + ceil(2.1)", 5)]
    [InlineData("max(1, 5, 3)", 5)]
    [InlineData("min(4; 2)", 2)]
    [InlineData("avg(2, 4, 6)", 4)]
    [InlineData("sum(1,2,3,4)", 10)]
    [InlineData("log(1000)", 3)]
    [InlineData("log(8, 2)", 3)]
    [InlineData("ln(e)", 1)]
    [InlineData("sin(30)", 0.5)]
    [InlineData("cos(90)", 0)]
    [InlineData("tan(45)", 1)]
    [InlineData("0xFF", 255)]
    [InlineData("0b1010 + 1", 11)]
    [InlineData("1e3 + 1", 1001)]
    [InlineData("2.5E-1 * 4", 1)]
    [InlineData("  ( ( 1 ) ) ", 1)]
    public void Evaluates(string expr, double expected) => Assert.Equal(expected, Eval(expr), 9);

    [Theory]
    [InlineData("200 + 10%", 220)]
    [InlineData("200 - 10%", 180)]
    [InlineData("15% of 200", 30)]
    [InlineData("20%", 0.2)]
    [InlineData("50 * 10%", 5)]
    [InlineData("1000 + 18% - 5%", 1121)]
    [InlineData("(100 + 50) * 2%", 3)]
    public void Percentages(string expr, double expected) => Assert.Equal(expected, Eval(expr), 9);

    [Fact]
    public void FloatingNoiseIsCleanedForDisplay()
    {
        Assert.Equal("0.3", QuickFlow.Core.Util.NumberFormat.Plain(Eval("0.1 + 0.2"), QuickFlow.Core.Localization.AppLanguage.English));
        Assert.Equal("0,3", QuickFlow.Core.Util.NumberFormat.Plain(Eval("0.1 + 0.2"), QuickFlow.Core.Localization.AppLanguage.Turkish));
        Assert.Equal("1.234.567,5", QuickFlow.Core.Util.NumberFormat.Display(1234567.5, QuickFlow.Core.Localization.AppLanguage.Turkish));
        Assert.Equal("1,234,567.5", QuickFlow.Core.Util.NumberFormat.Display(1234567.5, QuickFlow.Core.Localization.AppLanguage.English));
    }

    [Theory]
    [InlineData("1 / 0", "calc.error.divZero")]
    [InlineData("5 mod 0", "calc.error.divZero")]
    [InlineData("(1 + 2", "calc.error.paren")]
    [InlineData("1 + 2)", "calc.error.syntax")]
    [InlineData("sqrt(-1)", "calc.error.negativeRoot")]
    [InlineData("log(0)", "calc.error.log")]
    [InlineData("2.5!", "calc.error.factorial")]
    [InlineData("171!", "calc.error.overflow")]
    [InlineData("foo(2)", "calc.error.unknown")]
    [InlineData("1 +", "calc.error.syntax")]
    [InlineData("", "calc.error.empty")]
    [InlineData("max()", "calc.error.args")]
    [InlineData("tan(90)", "calc.error.undefined")]
    [InlineData("10 ^ 400", "calc.error.overflow")]
    public void ReportsErrors(string expr, string key)
    {
        var r = ExpressionEvaluator.Evaluate(expr);
        Assert.False(r.Success);
        Assert.Equal(key, r.ErrorKey);
    }

    [Theory]
    [InlineData("System.IO.File.Delete(\"x\")")]
    [InlineData("Process.Start(\"cmd\")")]
    [InlineData("1; rm -rf /")]
    [InlineData("eval('1')")]
    [InlineData("__import__('os')")]
    public void NeverExecutesCode(string input) => Assert.False(ExpressionEvaluator.Evaluate(input).Success);

    [Fact]
    public void DeepNestingIsRejectedWithoutStackOverflow()
    {
        var deep = new string('(', 5000) + "1" + new string(')', 5000);
        var r = ExpressionEvaluator.Evaluate(deep);
        Assert.False(r.Success);
    }

    [Fact]
    public void VeryLongInputIsRejected() => Assert.Equal("calc.error.tooLong", ExpressionEvaluator.Evaluate(string.Join("+", Enumerable.Repeat("1", 600))).ErrorKey);

    [Fact]
    public void RadiansOption() => Assert.Equal(1, ExpressionEvaluator.Evaluate("sin(pi/2)", new CalcOptions { AngleInDegrees = false }).Value, 9);

    [Fact]
    public void PlainNumberHasNoOperations()
    {
        var e = new ExpressionEvaluator();
        Assert.True(e.Run("42").Success);
        Assert.Equal(0, e.OperationCount);
        Assert.True(e.Run("40+2").Success);
        Assert.True(e.OperationCount > 0);
    }
}

public class DateAndFinanceTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    [Fact]
    public void DifferenceBetweenDates()
    {
        var r = DateCalculator.TryEvaluate("2026-12-31 - 2026-01-01", Today)!;
        Assert.Equal(364, r.Days);
        Assert.Equal(DateQueryKind.Difference, r.Kind);
    }

    [Fact]
    public void TurkishDateFormatAndToday()
    {
        var r = DateCalculator.TryEvaluate("15.03.2027 - bugün", Today)!;
        Assert.Equal(97, r.Days);
    }

    [Theory]
    [InlineData("today + 30 days", 2027, 1, 7)]
    [InlineData("bugün + 2 hafta", 2026, 12, 22)]
    [InlineData("2026-01-31 + 1 ay", 2026, 2, 28)]
    [InlineData("today - 1 year", 2025, 12, 8)]
    [InlineData("yarın + 1 gün", 2026, 12, 10)]
    [InlineData("today + 5 iş", 2026, 12, 15)]
    public void Offsets(string q, int y, int m, int d) => Assert.Equal(new DateOnly(y, m, d), DateCalculator.TryEvaluate(q, Today)!.To);

    [Fact]
    public void DaysUntil()
    {
        Assert.Equal(24, DateCalculator.TryEvaluate("days until 2027-01-01", Today)!.Days);
        Assert.Equal(24, DateCalculator.TryEvaluate("01.01.2027 kaç gün", Today)!.Days);
    }

    [Fact]
    public void AgeYmd()
    {
        var r = DateCalculator.TryEvaluate("yaş 1990-05-17", Today)!;
        Assert.Equal((36, 6, 21), r.Ymd());
    }

    [Theory]
    [InlineData("hello world")]
    [InlineData("250 / 5")]
    [InlineData("2026-13-45 - 2026-01-01")]
    public void NotDates(string q) => Assert.Null(DateCalculator.TryEvaluate(q, Today));

    [Fact]
    public void LoanAnnuity()
    {
        // 100,000 at 12% yearly for 12 months → 8,884.88 (standard annuity table value).
        var r = FinanceCalculator.Loan(100_000, 12, 12);
        Assert.Equal(8884.88, Math.Round(r.MonthlyPayment, 2));
        Assert.Equal(r.TotalPayment - 100_000, r.TotalInterest, 6);
        var zero = FinanceCalculator.Loan(1200, 0, 12);
        Assert.Equal(100, zero.MonthlyPayment, 9);
        var monthly = FinanceCalculator.Loan(100_000, 1, 12, rateIsMonthly: true);
        Assert.Equal(8884.88, Math.Round(monthly.MonthlyPayment, 2));
    }

    [Fact]
    public void CompoundAndVat()
    {
        Assert.Equal(1628.89, Math.Round(FinanceCalculator.Compound(1000, 5, 10, 1).FinalAmount, 2));
        var plus = FinanceCalculator.Vat(1000, 20, false);
        Assert.Equal((1000d, 200d, 1200d), plus);
        var incl = FinanceCalculator.Vat(1200, 20, true);
        Assert.Equal(1000, incl.Net, 9);
        Assert.Equal(200, incl.Tax, 9);
        Assert.Equal((212.5, 37.5), FinanceCalculator.Discount(250, 15));
        Assert.Equal(50, FinanceCalculator.PercentChange(50, 75), 9);
    }
}
