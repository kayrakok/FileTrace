using Microsoft.Data.Sqlite;

namespace QuickFlow.Data;

/// <summary>
/// Owns the SQLite file. Connections are pooled and opened per operation, so stores are thread-safe.
/// All SQL uses parameters; no user text is ever concatenated into a statement.
/// </summary>
public sealed class Database
{
    public const int SchemaVersion = 1;

    private readonly string _connectionString;

    public Database(string path)
    {
        Path = System.IO.Path.GetFullPath(path);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = true,
            DefaultTimeout = 10,
        }.ToString();
        Migrate();
    }

    public string Path { get; }

    public SqliteConnection Open()
    {
        var c = new SqliteConnection(_connectionString);
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;";
        cmd.ExecuteNonQuery();
        return c;
    }

    private void Migrate()
    {
        using var c = Open();
        using (var wal = c.CreateCommand())
        {
            wal.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL;";
            wal.ExecuteNonQuery();
        }
        var version = Scalar<long>(c, "PRAGMA user_version;");
        if (version > SchemaVersion)
            throw new InvalidOperationException($"The database was created by a newer QuickFlow (schema {version}).");
        if (version < 1)
        {
            using var tx = c.BeginTransaction();
            Exec(c, tx, """
                CREATE TABLE IF NOT EXISTS clip_items (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    kind INTEGER NOT NULL,
                    text TEXT NOT NULL,
                    text_lower TEXT NOT NULL,
                    image_png BLOB NULL,
                    thumb_png BLOB NULL,
                    image_w INTEGER NOT NULL DEFAULT 0,
                    image_h INTEGER NOT NULL DEFAULT 0,
                    hash TEXT NOT NULL UNIQUE,
                    source_app TEXT NULL,
                    created_at INTEGER NOT NULL,
                    last_used_at INTEGER NOT NULL,
                    pinned INTEGER NOT NULL DEFAULT 0,
                    use_count INTEGER NOT NULL DEFAULT 0
                );
                CREATE INDEX IF NOT EXISTS ix_clip_created ON clip_items(created_at DESC);
                CREATE INDEX IF NOT EXISTS ix_clip_pinned ON clip_items(pinned, created_at DESC);
                CREATE INDEX IF NOT EXISTS ix_clip_kind ON clip_items(kind, created_at DESC);

                CREATE TABLE IF NOT EXISTS notes (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    content TEXT NOT NULL,
                    content_lower TEXT NOT NULL,
                    category TEXT NOT NULL DEFAULT '',
                    pinned INTEGER NOT NULL DEFAULT 0,
                    created_at INTEGER NOT NULL,
                    updated_at INTEGER NOT NULL
                );
                CREATE INDEX IF NOT EXISTS ix_notes_order ON notes(pinned DESC, updated_at DESC);

                CREATE TABLE IF NOT EXISTS usage (
                    key TEXT PRIMARY KEY,
                    title TEXT NOT NULL,
                    detail TEXT NULL,
                    count INTEGER NOT NULL,
                    last_used INTEGER NOT NULL
                );
                CREATE INDEX IF NOT EXISTS ix_usage_last ON usage(last_used DESC);

                CREATE TABLE IF NOT EXISTS rate_cache (
                    id INTEGER PRIMARY KEY CHECK (id = 1),
                    base TEXT NOT NULL,
                    rates_json TEXT NOT NULL,
                    rate_date TEXT NOT NULL,
                    fetched_at INTEGER NOT NULL,
                    source TEXT NOT NULL
                );
                """);
            Exec(c, tx, "PRAGMA user_version = 1;");
            tx.Commit();
        }
    }

    internal static void Exec(SqliteConnection c, SqliteTransaction? tx, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    internal static T Scalar<T>(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        return (T)Convert.ChangeType(cmd.ExecuteScalar()!, typeof(T));
    }

    /// <summary>Consistent copy of the live database (used by backups).</summary>
    public void BackupTo(string destinationPath)
    {
        if (File.Exists(destinationPath)) File.Delete(destinationPath);
        using var src = Open();
        using var dst = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destinationPath, Pooling = false }.ToString());
        dst.Open();
        src.BackupDatabase(dst);
    }

    /// <summary>Releases pooled handles so the file can be replaced or deleted.</summary>
    public static void ReleasePools() => SqliteConnection.ClearAllPools();

    public void Vacuum()
    {
        using var c = Open();
        Exec(c, null, "PRAGMA wal_checkpoint(TRUNCATE); VACUUM;");
    }

    internal static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
