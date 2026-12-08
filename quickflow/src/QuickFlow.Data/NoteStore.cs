using Microsoft.Data.Sqlite;
using QuickFlow.Core.Notes;

namespace QuickFlow.Data;

public sealed class NoteStore(Database db) : INoteStore
{
    public Note Create(string content, string category = "")
    {
        var now = DateTimeOffset.UtcNow;
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO notes (content, content_lower, category, pinned, created_at, updated_at) VALUES ($c, $l, $cat, 0, $now, $now) RETURNING id;";
        cmd.Parameters.AddWithValue("$c", content);
        cmd.Parameters.AddWithValue("$l", Lower(content, category));
        cmd.Parameters.AddWithValue("$cat", category.Trim());
        cmd.Parameters.AddWithValue("$now", now.ToUnixTimeMilliseconds());
        var id = (long)cmd.ExecuteScalar()!;
        return new Note { Id = id, Content = content, Category = category.Trim(), CreatedAt = now, UpdatedAt = now };
    }

    private static string Lower(string content, string category) => (content + "\n" + category).ToLowerInvariant();

    public void Update(Note note)
    {
        note.UpdatedAt = DateTimeOffset.UtcNow;
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE notes SET content = $c, content_lower = $l, category = $cat, pinned = $p, updated_at = $u WHERE id = $id;";
        cmd.Parameters.AddWithValue("$c", note.Content);
        cmd.Parameters.AddWithValue("$l", Lower(note.Content, note.Category));
        cmd.Parameters.AddWithValue("$cat", note.Category.Trim());
        cmd.Parameters.AddWithValue("$p", note.Pinned ? 1 : 0);
        cmd.Parameters.AddWithValue("$u", note.UpdatedAt.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$id", note.Id);
        cmd.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM notes WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public Note? Get(long id)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id, content, category, pinned, created_at, updated_at FROM notes WHERE id = $id;";
        cmd.Parameters.AddWithValue("$id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? Read(r) : null;
    }

    public IReadOnlyList<Note> Search(string? text, string? category, int limit = 500)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        var where = new List<string>();
        if (!string.IsNullOrWhiteSpace(text))
        {
            // Every word must appear somewhere ("toplantı salı" finds notes containing both words).
            var words = text.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(8).ToArray();
            for (var i = 0; i < words.Length; i++)
            {
                where.Add($"content_lower LIKE $w{i} ESCAPE '\\'");
                cmd.Parameters.AddWithValue("$w" + i, "%" + Database.EscapeLike(words[i]) + "%");
            }
        }
        if (category is not null)
        {
            where.Add("category = $cat");
            cmd.Parameters.AddWithValue("$cat", category);
        }
        cmd.CommandText = "SELECT id, content, category, pinned, created_at, updated_at FROM notes " +
                          (where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "") +
                          " ORDER BY pinned DESC, updated_at DESC LIMIT $limit;";
        cmd.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 10_000));
        using var r = cmd.ExecuteReader();
        var list = new List<Note>();
        while (r.Read()) list.Add(Read(r));
        return list;
    }

    public IReadOnlyList<string> Categories()
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT DISTINCT category FROM notes WHERE category <> '' ORDER BY category COLLATE NOCASE;";
        using var r = cmd.ExecuteReader();
        var list = new List<string>();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    public void SetPinned(long id, bool pinned)
    {
        using var c = db.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE notes SET pinned = $p WHERE id = $id;";
        cmd.Parameters.AddWithValue("$p", pinned ? 1 : 0);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    private static Note Read(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        Content = r.GetString(1),
        Category = r.GetString(2),
        Pinned = r.GetInt64(3) != 0,
        CreatedAt = DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(4)),
        UpdatedAt = DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(5)),
    };
}
