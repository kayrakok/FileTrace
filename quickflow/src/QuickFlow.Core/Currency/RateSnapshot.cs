namespace QuickFlow.Core.Currency;

/// <summary>Exchange rates relative to a base currency, as published by a source on a given date.</summary>
public sealed record RateSnapshot(
    string BaseCurrency,
    IReadOnlyDictionary<string, decimal> Rates,
    DateOnly RateDate,
    DateTimeOffset FetchedAt,
    string Source)
{
    public bool Supports(string code) => code.Equals(BaseCurrency, StringComparison.OrdinalIgnoreCase) || Rates.ContainsKey(code.ToUpperInvariant());

    /// <summary>Converts via the base currency. Throws when a currency is not in the snapshot.</summary>
    public decimal Convert(decimal amount, string from, string to)
    {
        from = from.ToUpperInvariant();
        to = to.ToUpperInvariant();
        if (from == to) return amount;
        var fromRate = from == BaseCurrency ? 1m : Rates[from];
        var toRate = to == BaseCurrency ? 1m : Rates[to];
        return amount * toRate / fromRate;
    }

    public decimal Rate(string from, string to) => Convert(1m, from, to);
}

public enum RateFreshness
{
    /// <summary>Fetched successfully within the refresh interval.</summary>
    Current,
    /// <summary>The last successful fetch is older than the refresh interval (offline or source failing).</summary>
    Stale,
    /// <summary>No rates have ever been fetched.</summary>
    Unavailable,
}

public interface IRateSource
{
    string Name { get; }
    Task<RateSnapshot> FetchAsync(CancellationToken cancellationToken);
}

public interface IRateCache
{
    RateSnapshot? Load();
    void Save(RateSnapshot snapshot);
}
