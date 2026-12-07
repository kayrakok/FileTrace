using FileTrace.Core;
using FileTrace.Core.Logging;
using Microsoft.Data.Sqlite;

namespace FileTrace.Data;

/// <summary>
/// Owns the SQLite database file: opening, migrations, integrity checks, corruption recovery, backup and restore.
/// </summary>
public sealed class TraceDatabase
{
    private readonly ILog _log;

    private TraceDatabase(string path, ILog log)
    {
        FilePath = path;
        _log = log;
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = true,
            DefaultTimeout = 30,
        }.ToString();
    }

    public string FilePath { get; }
    public string ConnectionString { get; }

    /// <summary>Set when the database had to be recreated or restored because of corruption.</summary>
    public string? RecoveryNote { get; private set; }

    public static int CurrentSchemaVersion => Schema.Migrations.Length;

    public static TraceDatabase Open(string path, ILog? log = null, string? backupFolder = null)
    {
        log ??= NullLog.Instance;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var db = new TraceDatabase(path, log);
        try
        {
            db.Initialize(quickCheck: true);
        }
        catch (Exception ex) when (IsCorruption(ex))
        {
            log.Error("Veritabanı bozuk görünüyor, kurtarma başlatılıyor.", ex);
            db.RecoverFromCorruption(backupFolder);
        }
        return db;
    }

    public static bool IsCorruption(Exception ex) =>
        ex is SqliteException se && (se.SqliteErrorCode is 11 /*CORRUPT*/ or 26 /*NOTADB*/)
        || ex is DatabaseCorruptException;

    public SqliteConnection OpenConnection()
    {
        var c = new SqliteConnection(ConnectionString);
        c.Open();
        Configure(c);
        return c;
    }

    internal static void Configure(SqliteConnection c)
    {
        c.CreateCollation("PATH", static (a, b) => string.Compare(a, b, StringComparison.OrdinalIgnoreCase));
        c.Exec("PRAGMA busy_timeout=10000; PRAGMA foreign_keys=OFF; PRAGMA temp_store=MEMORY; PRAGMA cache_size=-8000;");
    }

    private void Initialize(bool quickCheck)
    {
        using var c = OpenConnection();
        c.Exec("PRAGMA journal_mode=WAL;");
        c.Exec("PRAGMA synchronous=NORMAL;");
        if (quickCheck)
        {
            var result = c.Scalar("PRAGMA quick_check(1);") as string;
            if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
                throw new DatabaseCorruptException(result ?? "quick_check failed");
        }
        Migrate(c);
    }

    private void Migrate(SqliteConnection c)
    {
        var version = Convert.ToInt32(c.Scalar("PRAGMA user_version;"));
        if (version > Schema.Migrations.Length)
            throw new InvalidOperationException($"Veritabanı daha yeni bir FileTrace sürümüne ait (şema {version}).");
        for (var v = version; v < Schema.Migrations.Length; v++)
        {
            using var tx = c.BeginTransaction();
            c.Exec(Schema.Migrations[v], tx);
            c.Exec($"PRAGMA user_version={v + 1};", tx);
            tx.Commit();
            _log.Info($"Veritabanı şeması v{v + 1} sürümüne yükseltildi.");
        }
    }

    /// <summary>Full integrity check (slow on large databases; run in background).</summary>
    public string IntegrityCheck()
    {
        using var c = OpenConnection();
        return c.Scalar("PRAGMA integrity_check(5);") as string ?? "unknown";
    }

    private void RecoverFromCorruption(string? backupFolder)
    {
        SqliteConnection.ClearAllPools();
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var corruptCopy = FilePath + $".corrupt-{stamp}";
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var f = FilePath + suffix;
            if (File.Exists(f)) File.Move(f, corruptCopy + suffix, overwrite: true);
        }

        var restored = false;
        if (backupFolder is not null && Directory.Exists(backupFolder))
        {
            foreach (var backup in Directory.GetFiles(backupFolder, "filetrace-*.db").OrderByDescending(f => f))
            {
                try
                {
                    File.Copy(backup, FilePath, overwrite: true);
                    Initialize(quickCheck: true);
                    restored = true;
                    RecoveryNote = $"restored:{Path.GetFileName(backup)}";
                    _log.Warn($"Veritabanı yedekten geri yüklendi: {Path.GetFileName(backup)}");
                    break;
                }
                catch (Exception ex)
                {
                    _log.Warn($"Yedek kullanılamadı: {Path.GetFileName(backup)}", ex);
                    SqliteConnection.ClearAllPools();
                    TryDelete(FilePath);
                }
            }
        }
        if (!restored)
        {
            Initialize(quickCheck: false);
            RecoveryNote = "recreated";
            _log.Warn("Veritabanı yeniden oluşturuldu; bozuk dosya saklandı: " + Path.GetFileName(corruptCopy));
        }
    }

    private static void TryDelete(string f)
    {
        try { if (File.Exists(f)) File.Delete(f); } catch { }
    }

    /// <summary>Creates a consistent online backup using VACUUM INTO. Keeps the newest <paramref name="keep"/> files.</summary>
    public string Backup(string folder, int keep = 3)
    {
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, $"filetrace-{DateTime.Now:yyyyMMdd-HHmmss}.db");
        BackupTo(target);
        foreach (var old in Directory.GetFiles(folder, "filetrace-*.db").OrderByDescending(f => f).Skip(keep))
            TryDelete(old);
        return target;
    }

    public void BackupTo(string target)
    {
        if (File.Exists(target)) File.Delete(target);
        using var c = OpenConnection();
        using var cmd = c.Cmd("VACUUM INTO @p;");
        cmd.P("@p", target);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Replaces the database with <paramref name="backupFile"/> after validating it. All connections must be closed
    /// by the caller (engine stopped). The current database is kept as "*.before-restore".
    /// </summary>
    public void RestoreFrom(string backupFile)
    {
        ValidateDatabaseFile(backupFile);
        SqliteConnection.ClearAllPools();
        using (var c = OpenConnection()) c.Exec("PRAGMA wal_checkpoint(TRUNCATE);");
        SqliteConnection.ClearAllPools();
        var keep = FilePath + ".before-restore";
        File.Copy(FilePath, keep, overwrite: true);
        TryDelete(FilePath + "-wal");
        TryDelete(FilePath + "-shm");
        File.Copy(backupFile, FilePath, overwrite: true);
        Initialize(quickCheck: true);
    }

    /// <summary>Throws when the file is not a valid FileTrace database.</summary>
    public static void ValidateDatabaseFile(string file)
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = file, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        using var c = new SqliteConnection(cs);
        c.Open();
        Configure(c);
        var ok = c.Scalar("PRAGMA quick_check(1);") as string;
        if (!string.Equals(ok, "ok", StringComparison.OrdinalIgnoreCase)) throw new DatabaseCorruptException(ok ?? "invalid");
        var hasTables = Convert.ToInt64(c.Scalar("SELECT count(*) FROM sqlite_master WHERE name IN ('files','events','volumes');"));
        if (hasTables < 3) throw new InvalidDataException("Dosya bir FileTrace veritabanı değil.");
    }

    /// <summary>Moves the database to a new path (engine must be stopped). Returns the new database.</summary>
    public TraceDatabase MoveTo(string newPath, string? backupFolder)
    {
        newPath = Path.GetFullPath(newPath);
        if (string.Equals(newPath, Path.GetFullPath(FilePath), StringComparison.OrdinalIgnoreCase)) return this;
        if (File.Exists(newPath)) throw new IOException("Hedef konumda zaten bir dosya var.");
        Directory.CreateDirectory(Path.GetDirectoryName(newPath)!);
        BackupTo(newPath);
        ValidateDatabaseFile(newPath);
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" }) TryDelete(FilePath + suffix);
        return Open(newPath, _log, backupFolder);
    }

    public long GetSizeOnDisk()
    {
        long total = 0;
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var f = new FileInfo(FilePath + suffix);
            if (f.Exists) total += f.Length;
        }
        return total;
    }

    public void Optimize(bool vacuum)
    {
        using var c = OpenConnection();
        c.Exec("INSERT INTO names_fts(names_fts) VALUES('optimize');");
        c.Exec("PRAGMA optimize;");
        if (vacuum) c.Exec("VACUUM;");
        c.Exec("PRAGMA wal_checkpoint(TRUNCATE);");
    }
}

public sealed class DatabaseCorruptException(string message) : Exception(message);
