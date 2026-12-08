using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace QuickFlow.Core.Currency;

/// <summary>
/// Frankfurter (frankfurter.dev): free, keyless, open source; serves the European Central Bank's daily reference
/// rates. Only the base currency is sent; no user data.
/// </summary>
public sealed class FrankfurterRateSource(HttpClient http, TimeProvider? time = null) : IRateSource
{
    public const string Url = "https://api.frankfurter.dev/v1/latest?base=EUR";
    public string Name => "Frankfurter / ECB";

    public async Task<RateSnapshot> FetchAsync(CancellationToken cancellationToken)
    {
        using var doc = await GetJsonAsync(http, Url, cancellationToken).ConfigureAwait(false);
        var root = doc.RootElement;
        var baseCode = root.GetProperty("base").GetString() ?? "EUR";
        var date = DateOnly.ParseExact(root.GetProperty("date").GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var rates = RateParsing.ReadRates(root.GetProperty("rates"));
        return new RateSnapshot(baseCode.ToUpperInvariant(), rates, date, (time ?? TimeProvider.System).GetUtcNow(), Name);
    }

    internal static async Task<JsonDocument> GetJsonAsync(HttpClient http, string url, CancellationToken ct)
    {
        using var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        if (resp.Content.Headers.ContentLength is > 2_000_000) throw new InvalidDataException("Response too large.");
        await using var s = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(s, cancellationToken: ct).ConfigureAwait(false);
    }
}

/// <summary>open.er-api.com: free, keyless daily rates with wider currency coverage. Used as a fallback.</summary>
public sealed class OpenErApiRateSource(HttpClient http, TimeProvider? time = null) : IRateSource
{
    public const string Url = "https://open.er-api.com/v6/latest/USD";
    public string Name => "ExchangeRate-API (open)";

    public async Task<RateSnapshot> FetchAsync(CancellationToken cancellationToken)
    {
        using var doc = await FrankfurterRateSource.GetJsonAsync(http, Url, cancellationToken).ConfigureAwait(false);
        var root = doc.RootElement;
        if (root.TryGetProperty("result", out var result) && result.GetString() != "success")
            throw new InvalidDataException("Rate source reported an error.");
        var baseCode = root.GetProperty("base_code").GetString() ?? "USD";
        var unix = root.GetProperty("time_last_update_unix").GetInt64();
        var date = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime);
        var rates = RateParsing.ReadRates(root.GetProperty("rates"));
        rates.Remove(baseCode.ToUpperInvariant());
        return new RateSnapshot(baseCode.ToUpperInvariant(), rates, date, (time ?? TimeProvider.System).GetUtcNow(), Name);
    }
}

internal static class RateParsing
{
    public static Dictionary<string, decimal> ReadRates(JsonElement el)
    {
        var rates = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in el.EnumerateObject())
        {
            if (p.Name.Length != 3 || !p.Name.All(char.IsAsciiLetter)) continue;
            if (p.Value.ValueKind != JsonValueKind.Number || !p.Value.TryGetDecimal(out var v) || v <= 0) continue;
            rates[p.Name.ToUpperInvariant()] = v;
        }
        if (rates.Count == 0) throw new InvalidDataException("No rates in response.");
        return rates;
    }
}
