namespace QuickFlow.Core.Calculation;

public sealed record LoanResult(double Principal, double AnnualRatePercent, int Months, double MonthlyPayment, double TotalPayment, double TotalInterest);

public sealed record CompoundResult(double Principal, double AnnualRatePercent, double Years, int CompoundsPerYear, double FinalAmount, double Interest);

/// <summary>Simple, well-defined finance formulas. Rates are percentages (5 means 5%).</summary>
public static class FinanceCalculator
{
    /// <summary>Equal monthly installments (annuity). <paramref name="ratePercent"/> is the MONTHLY rate when <paramref name="rateIsMonthly"/>.</summary>
    public static LoanResult Loan(double principal, double ratePercent, int months, bool rateIsMonthly = false)
    {
        if (principal <= 0 || months <= 0 || months > 1200 || ratePercent < 0) throw new ArgumentOutOfRangeException(nameof(principal));
        var monthlyRate = rateIsMonthly ? ratePercent / 100 : ratePercent / 100 / 12;
        var payment = monthlyRate == 0
            ? principal / months
            : principal * monthlyRate / (1 - Math.Pow(1 + monthlyRate, -months));
        var total = payment * months;
        var annual = rateIsMonthly ? ratePercent * 12 : ratePercent;
        return new LoanResult(principal, annual, months, payment, total, total - principal);
    }

    public static CompoundResult Compound(double principal, double annualRatePercent, double years, int compoundsPerYear = 12)
    {
        if (principal < 0 || years < 0 || years > 200 || compoundsPerYear <= 0) throw new ArgumentOutOfRangeException(nameof(principal));
        var r = annualRatePercent / 100;
        var final = principal * Math.Pow(1 + r / compoundsPerYear, compoundsPerYear * years);
        return new CompoundResult(principal, annualRatePercent, years, compoundsPerYear, final, final - principal);
    }

    /// <summary>Returns (net, tax, gross) for an amount and VAT rate. When <paramref name="amountIncludesTax"/> the tax is extracted.</summary>
    public static (double Net, double Tax, double Gross) Vat(double amount, double ratePercent, bool amountIncludesTax)
    {
        var r = ratePercent / 100;
        if (amountIncludesTax)
        {
            var net = amount / (1 + r);
            return (net, amount - net, amount);
        }
        return (amount, amount * r, amount * (1 + r));
    }

    public static (double Final, double Saved) Discount(double price, double percent) => (price * (1 - percent / 100), price * percent / 100);

    /// <summary>Percentage change from a to b.</summary>
    public static double PercentChange(double from, double to) => from == 0 ? double.NaN : (to - from) / Math.Abs(from) * 100;
}
