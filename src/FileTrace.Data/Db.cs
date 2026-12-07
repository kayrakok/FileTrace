using Microsoft.Data.Sqlite;

namespace FileTrace.Data;

internal static class Db
{
    private static readonly DateTime Epoch = DateTime.UnixEpoch;

    public static long ToMs(DateTime t) =>
        t == DateTime.MinValue ? 0 : (long)(t.ToUniversalTime() - Epoch).TotalMilliseconds;

    public static DateTime FromMs(long ms) => Epoch.AddMilliseconds(ms);

    public static DateTime? FromMs(object? v) => v is null or DBNull ? null : FromMs(Convert.ToInt64(v));

    public static SqliteCommand Cmd(this SqliteConnection c, string sql, SqliteTransaction? tx = null)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.Transaction = tx;
        return cmd;
    }

    public static SqliteCommand P(this SqliteCommand cmd, string name, object? value)
    {
        cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    public static int Exec(this SqliteConnection c, string sql, SqliteTransaction? tx = null, params (string, object?)[] ps)
    {
        using var cmd = c.Cmd(sql, tx);
        foreach (var (n, v) in ps) cmd.P(n, v);
        return cmd.ExecuteNonQuery();
    }

    public static object? Scalar(this SqliteConnection c, string sql, SqliteTransaction? tx = null, params (string, object?)[] ps)
    {
        using var cmd = c.Cmd(sql, tx);
        foreach (var (n, v) in ps) cmd.P(n, v);
        var r = cmd.ExecuteScalar();
        return r is DBNull ? null : r;
    }

    public static long? GetLongOrNull(this SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt64(i);
    public static string? GetStringOrNull(this SqliteDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);

    /// <summary>ulong FRNs are stored as signed 64-bit integers (bit pattern preserved).</summary>
    public static long FrnToDb(ulong frn) => unchecked((long)frn);
    public static ulong FrnFromDb(long v) => unchecked((ulong)v);
}
