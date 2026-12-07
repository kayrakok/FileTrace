using FileTrace.Data;
using Microsoft.Data.Sqlite;

namespace FileTrace.Tests;

public class RecoveryTests
{
    private static string TempDir() => Directory.CreateTempSubdirectory("ft-rec").FullName;

    [Fact]
    public void CorruptDatabaseIsRecreatedAndOriginalKept()
    {
        var dir = TempDir();
        var path = Path.Combine(dir, "x.db");
        File.WriteAllBytes(path, Enumerable.Repeat((byte)0x5A, 8192).ToArray());
        var db = TraceDatabase.Open(path, backupFolder: Path.Combine(dir, "b"));
        Assert.Equal("recreated", db.RecoveryNote);
        Assert.Single(Directory.GetFiles(dir, "x.db.corrupt-*"));
        Assert.Equal("ok", db.IntegrityCheck());
        SqliteConnection.ClearAllPools();
    }

    [Fact]
    public void CorruptDatabaseIsRestoredFromLatestBackup()
    {
        var dir = TempDir();
        var path = Path.Combine(dir, "x.db");
        var backups = Path.Combine(dir, "backups");
        var db = TraceDatabase.Open(path, backupFolder: backups);
        using (var s = new TraceStore(db))
        {
            var v = s.UpsertVolume(new() { VolumeKey = "NTFS-1", FileSystem = "NTFS", MountPoint = @"C:\" }, DateTime.UtcNow);
            s.ApplyBatch(v.Id, [Ch.Created(v.Id, 1, "kalici.txt")]);
        }
        db.Backup(backups);
        SqliteConnection.ClearAllPools();
        // Corrupt the main file (overwrite the header page).
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Write))
        {
            fs.Write(Enumerable.Repeat((byte)0xFF, 4096).ToArray());
        }
        var recovered = TraceDatabase.Open(path, backupFolder: backups);
        Assert.StartsWith("restored:", recovered.RecoveryNote);
        Assert.Single(new TraceQueries(recovered).Search(new SearchQuery { NameText = "kalici" }).Items);
        SqliteConnection.ClearAllPools();
    }

    [Fact]
    public void BackupRestoreAndMove()
    {
        var dir = TempDir();
        var db = TraceDatabase.Open(Path.Combine(dir, "a.db"));
        long vid;
        using (var s = new TraceStore(db))
        {
            vid = s.UpsertVolume(new() { VolumeKey = "NTFS-1", FileSystem = "NTFS", MountPoint = @"C:\" }, DateTime.UtcNow).Id;
            s.ApplyBatch(vid, [Ch.Created(vid, 1, "bir.txt")]);
        }
        var backup = db.Backup(Path.Combine(dir, "bk"));
        using (var s = new TraceStore(db)) s.ApplyBatch(vid, [Ch.Created(vid, 2, "iki.txt", 5)]);
        Assert.Equal(2, new TraceQueries(db).Search(new SearchQuery()).TotalCount);
        db.RestoreFrom(backup);
        Assert.Equal(1, new TraceQueries(db).Search(new SearchQuery()).TotalCount);
        Assert.Throws<SqliteException>(() => db.RestoreFrom(Path.Combine(dir, "yok.db")));

        var moved = db.MoveTo(Path.Combine(dir, "yeni", "tasindi.db"), null);
        Assert.False(File.Exists(Path.Combine(dir, "a.db")));
        Assert.Equal(1, new TraceQueries(moved).Search(new SearchQuery()).TotalCount);
        SqliteConnection.ClearAllPools();
    }

    [Fact]
    public void RejectsNonFileTraceDatabase()
    {
        var dir = TempDir();
        var p = Path.Combine(dir, "other.db");
        using (var c = new SqliteConnection($"Data Source={p};Pooling=False"))
        {
            c.Open();
            using var cmd = c.CreateCommand();
            cmd.CommandText = "CREATE TABLE x(a);";
            cmd.ExecuteNonQuery();
        }
        Assert.Throws<InvalidDataException>(() => TraceDatabase.ValidateDatabaseFile(p));
    }
}
