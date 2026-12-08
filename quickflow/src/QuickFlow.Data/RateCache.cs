using System.Globalization;
using System.Text.Json;
using QuickFlow.Core.Currency;

namespace QuickFlow.Data;

public sealed class RateCache(Database db) : IRateCache
{
    public RateSnapshot? Load()
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT base, rates_json, rate_date, fetched_at, source FROM rate_cache WHERE id = 1;";
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        var rates = JsonSerializer.Deserialize<Dictionary<string, decimal>>(r.GetString(1)) ?? [];
        return new RateSnapshot(
            r.GetString(0),
            new Dictionary<string, decimal>(rates, StringComparer.OrdinalIgnoreCase),
            DateOnly.ParseExact(r.GetString(2), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(3)),
            r.GetString(4));
    }

    public void Save(RateSnapshot s)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO rate_cache (id, base, rates_json, rate_date, fetched_at, source) VALUES (1, $b, $r, $d, $f, $s)
            ON CONFLICT(id) DO UPDATE SET base = $b, rates_json = $r, rate_date = $d, fetched_at = $f, source = $s;
            """;
        cmd.Parameters.AddWithValue("$b", s.BaseCurrency);
        cmd.Parameters.AddWithValue("$r", JsonSerializer.Serialize(s.Rates));
        cmd.Parameters.AddWithValue("$d", s.RateDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        cmd.Parameters.AddWithValue("$f", s.FetchedAt.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$s", s.Source);
        cmd.ExecuteNonQuery();
    }
}
