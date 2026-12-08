using System.Collections.Concurrent;
using QuickFlow.Core.Notes;

namespace QuickFlow.Data;

/// <summary>
/// Learns which results the user picks. Kept in memory for ranking (no DB access per keystroke) and persisted.
/// Boost = frequency (log) × recency decay (half-life 14 days), in 0..1.
/// </summary>
public sealed class UsageStore : IUsageStore
{
    private readonly Database _db;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<string, (int Count, DateTimeOffset Last)> _cache = new();

    public UsageStore(Database db, TimeProvider? time = null)
    {
        _db = db;
        _time = time ?? TimeProvider.System;
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT key, count, last_used FROM usage ORDER BY last_used DESC LIMIT 5000;";
        using var r = cmd.ExecuteReader();
        while (r.Read()) _cache[r.GetString(0)] = (r.GetInt32(1), DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(2)));
    }

    public bool Enabled { get; set; } = true;

    public double GetBoost(string usageKey)
    {
        if (!Enabled || !_cache.TryGetValue(usageKey, out var u)) return 0;
        var days = Math.Max(0, (_time.GetUtcNow() - u.Last).TotalDays);
        var recency = Math.Pow(0.5, days / 14);
        var freq = Math.Min(1, Math.Log(1 + u.Count) / Math.Log(21)); // 20 uses = full
        return Math.Clamp(0.35 * recency + 0.65 * freq * (0.3 + 0.7 * recency), 0, 1);
    }

    public void Record(string usageKey, string title, string? detail)
    {
        if (!Enabled) return;
        var now = _time.GetUtcNow();
        _cache.AddOrUpdate(usageKey, _ => (1, now), (_, old) => (old.Count + 1, now));
        using var c = _db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            INSERT INTO usage (key, title, detail, count, last_used) VALUES ($k, $t, $d, 1, $now)
            ON CONFLICT(key) DO UPDATE SET count = count + 1, last_used = $now, title = $t, detail = $d;
            """;
        cmd.Parameters.AddWithValue("$k", usageKey);
        cmd.Parameters.AddWithValue("$t", title);
        cmd.Parameters.AddWithValue("$d", (object?)detail ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$now", now.ToUnixTimeMilliseconds());
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<(string Key, string Title, string? Detail, DateTimeOffset LastUsed)> Recent(int count)
    {
        using var c = _db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT key, title, detail, last_used FROM usage ORDER BY last_used DESC LIMIT $n;";
        cmd.Parameters.AddWithValue("$n", Math.Clamp(count, 1, 100));
        using var r = cmd.ExecuteReader();
        var list = new List<(string, string, string?, DateTimeOffset)>();
        while (r.Read()) list.Add((r.GetString(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetString(2), DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(3))));
        return list;
    }

    public void Clear()
    {
        _cache.Clear();
        using var c = _db.Open();
        Database.Exec(c, null, "DELETE FROM usage;");
    }
}
