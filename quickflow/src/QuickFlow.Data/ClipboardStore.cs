using Microsoft.Data.Sqlite;
using QuickFlow.Core.Clipboard;

namespace QuickFlow.Data;

public sealed class ClipboardStore(Database db) : IClipboardStore
{
    private const string Columns = "id, kind, text, thumb_png, image_w, image_h, hash, source_app, created_at, last_used_at, pinned, use_count";

    public long Upsert(ClipItem item)
    {
        if (string.IsNullOrEmpty(item.Hash)) item.Hash = ClipItem.ComputeHash(item.Kind, item.Text, item.ImagePng);
        var now = (item.CreatedAt == default ? DateTimeOffset.UtcNow : item.CreatedAt).ToUnixTimeMilliseconds();
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        // Same content again: move it to the top instead of storing a duplicate.
        cmd.CommandText = """
            INSERT INTO clip_items (kind, text, text_lower, image_png, thumb_png, image_w, image_h, hash, source_app, created_at, last_used_at, pinned, use_count)
            VALUES ($kind, $text, $lower, $img, $thumb, $w, $h, $hash, $src, $now, $now, $pinned, 0)
            ON CONFLICT(hash) DO UPDATE SET created_at = excluded.created_at, source_app = excluded.source_app
            RETURNING id;
            """;
        cmd.Parameters.AddWithValue("$kind", (int)item.Kind);
        cmd.Parameters.AddWithValue("$text", item.Text);
        cmd.Parameters.AddWithValue("$lower", item.Text.ToLowerInvariant());
        cmd.Parameters.AddWithValue("$img", (object?)item.ImagePng ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$thumb", (object?)item.ThumbnailPng ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$w", item.ImageWidth);
        cmd.Parameters.AddWithValue("$h", item.ImageHeight);
        cmd.Parameters.AddWithValue("$hash", item.Hash);
        cmd.Parameters.AddWithValue("$src", (object?)item.SourceApp ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$now", now);
        cmd.Parameters.AddWithValue("$pinned", item.Pinned ? 1 : 0);
        var id = (long)cmd.ExecuteScalar()!;
        item.Id = id;
        return id;
    }

    public IReadOnlyList<ClipItem> Query(string? search, ClipKind? kind, bool pinnedOnly, int limit, int offset = 0, bool includeImages = false)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        var where = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            where.Add("text_lower LIKE $q ESCAPE '\\'");
            cmd.Parameters.AddWithValue("$q", "%" + Database.EscapeLike(search.Trim().ToLowerInvariant()) + "%");
        }
        if (kind is { } k)
        {
            where.Add("kind = $kind");
            cmd.Parameters.AddWithValue("$kind", (int)k);
        }
        if (pinnedOnly) where.Add("pinned = 1");
        var cols = includeImages ? Columns + ", image_png" : Columns;
        cmd.CommandText = $"SELECT {cols} FROM clip_items {(where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "")} " +
                          "ORDER BY pinned DESC, created_at DESC LIMIT $limit OFFSET $offset;";
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 10_000));
        cmd.Parameters.AddWithValue("$offset", Math.Max(0, offset));
        using var r = cmd.ExecuteReader();
        var list = new List<ClipItem>();
        while (r.Read()) list.Add(Read(r, includeImages));
        return list;
    }

    private static ClipItem Read(SqliteDataReader r, bool withImage) => new()
    {
        Id = r.GetInt64(0),
        Kind = (ClipKind)r.GetInt32(1),
        Text = r.GetString(2),
        ThumbnailPng = r.IsDBNull(3) ? null : (byte[])r[3],
        ImageWidth = r.GetInt32(4),
        ImageHeight = r.GetInt32(5),
        Hash = r.GetString(6),
        SourceApp = r.IsDBNull(7) ? null : r.GetString(7),
        CreatedAt = DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(8)),
        LastUsedAt = DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(9)),
        Pinned = r.GetInt64(10) != 0,
        UseCount = r.GetInt32(11),
        ImagePng = withImage && !r.IsDBNull(12) ? (byte[])r[12] : null,
    };

    public ClipItem? Get(long id, bool includeImage = true)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = $"SELECT {Columns}{(includeImage ? ", image_png" : "")} FROM clip_items WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? Read(r, includeImage) : null;
    }

    public void SetPinned(long id, bool pinned) => Exec("UPDATE clip_items SET pinned = $v WHERE id = $id;", ("$v", pinned ? 1 : 0), ("$id", id));

    public void Delete(long id) => Exec("DELETE FROM clip_items WHERE id = $id;", ("$id", id));

    public int DeleteAll(bool keepPinned) => Exec(keepPinned ? "DELETE FROM clip_items WHERE pinned = 0;" : "DELETE FROM clip_items;");

    public void MarkUsed(long id) => Exec("UPDATE clip_items SET last_used_at = $now, use_count = use_count + 1, created_at = $now WHERE id = $id;",
        ("$now", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), ("$id", id));

    public int Cleanup(TimeSpan? maxAge, int maxItems)
    {
        var removed = 0;
        if (maxAge is { } age && age > TimeSpan.Zero)
            removed += Exec("DELETE FROM clip_items WHERE pinned = 0 AND created_at < $cut;", ("$cut", (DateTimeOffset.UtcNow - age).ToUnixTimeMilliseconds()));
        if (maxItems > 0)
            removed += Exec("""
                DELETE FROM clip_items WHERE pinned = 0 AND id NOT IN (
                    SELECT id FROM clip_items WHERE pinned = 0 ORDER BY created_at DESC LIMIT $max);
                """, ("$max", maxItems));
        return removed;
    }

    public int Count()
    {
        using var c = db.Open();
        return (int)Database.Scalar<long>(c, "SELECT COUNT(*) FROM clip_items;");
    }

    private int Exec(string sql, params (string Name, object Value)[] ps)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (n, v) in ps) cmd.Parameters.AddWithValue(n, v);
        return cmd.ExecuteNonQuery();
    }
}
