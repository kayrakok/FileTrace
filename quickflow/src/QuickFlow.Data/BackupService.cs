using System.IO.Compression;
using System.Text.Json;

namespace QuickFlow.Data;

public sealed record BackupManifest(string App, string Version, DateTimeOffset CreatedAt, int SchemaVersion);

/// <summary>
/// Backup = ZIP with manifest.json, quickflow.db (consistent SQLite copy) and settings.json.
/// Restore validates every entry name (no paths, no traversal) and the database header before replacing anything.
/// </summary>
public static class BackupService
{
    public const string DbEntry = "quickflow.db";
    public const string SettingsEntry = "settings.json";
    public const string ManifestEntry = "manifest.json";
    private static readonly HashSet<string> AllowedEntries = [DbEntry, SettingsEntry, ManifestEntry];
    private const long MaxEntryBytes = 2L * 1024 * 1024 * 1024;

    public static void Create(Database db, string settingsPath, string zipPath, string appVersion)
    {
        var tmpDir = Path.Combine(Path.GetTempPath(), "qf-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            var dbCopy = Path.Combine(tmpDir, DbEntry);
            db.BackupTo(dbCopy);
            Database.ReleasePools();
            var tmpZip = zipPath + ".tmp";
            if (File.Exists(tmpZip)) File.Delete(tmpZip);
            using (var zip = ZipFile.Open(tmpZip, ZipArchiveMode.Create))
            {
                var manifest = new BackupManifest("QuickFlow", appVersion, DateTimeOffset.UtcNow, Database.SchemaVersion);
                var me = zip.CreateEntry(ManifestEntry);
                using (var s = me.Open()) JsonSerializer.Serialize(s, manifest);
                zip.CreateEntryFromFile(dbCopy, DbEntry, CompressionLevel.Optimal);
                if (File.Exists(settingsPath)) zip.CreateEntryFromFile(settingsPath, SettingsEntry, CompressionLevel.Optimal);
            }
            File.Move(tmpZip, zipPath, overwrite: true);
        }
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { }
        }
    }

    /// <summary>Checks a backup file and extracts it to a staging folder. Throws <see cref="InvalidDataException"/> for bad files.</summary>
    public static (string StagingDir, BackupManifest Manifest) Validate(string zipPath)
    {
        var staging = Path.Combine(Path.GetTempPath(), "qf-restore-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            BackupManifest? manifest = null;
            foreach (var e in zip.Entries)
            {
                // Zip-slip protection: only known flat names are accepted.
                if (!AllowedEntries.Contains(e.FullName)) throw new InvalidDataException("Unexpected entry in backup: " + e.FullName);
                if (e.Length > MaxEntryBytes) throw new InvalidDataException("Backup entry too large.");
                var dest = Path.Combine(staging, e.FullName);
                e.ExtractToFile(dest, overwrite: false);
                if (e.FullName == ManifestEntry)
                    manifest = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(dest));
            }
            if (manifest is null || manifest.App != "QuickFlow") throw new InvalidDataException("Not a QuickFlow backup.");
            if (manifest.SchemaVersion > Database.SchemaVersion) throw new InvalidDataException("Backup is from a newer QuickFlow version.");
            var dbFile = Path.Combine(staging, DbEntry);
            if (!File.Exists(dbFile)) throw new InvalidDataException("Backup has no database.");
            var header = new byte[16];
            using (var fs = File.OpenRead(dbFile)) fs.ReadExactly(header);
            if (System.Text.Encoding.ASCII.GetString(header) != "SQLite format 3\0") throw new InvalidDataException("Backup database is damaged.");
            // Opening it runs the integrity of the schema/migrations.
            _ = new Database(dbFile);
            Database.ReleasePools();
            var settingsFile = Path.Combine(staging, SettingsEntry);
            if (File.Exists(settingsFile))
            {
                using var _ = JsonDocument.Parse(File.ReadAllText(settingsFile));
            }
            return (staging, manifest);
        }
        catch (Exception ex)
        {
            Database.ReleasePools();
            try { Directory.Delete(staging, true); } catch { }
            if (ex is InvalidDataException) throw;
            throw new InvalidDataException("The backup file is damaged or not a QuickFlow backup.", ex);
        }
    }

    /// <summary>
    /// Replaces the database and settings with the staged backup. The current files are kept as *.before-restore.
    /// Call only when nothing else uses the database (the app restarts afterwards).
    /// </summary>
    public static void ApplyStaged(string stagingDir, string dbPath, string settingsPath)
    {
        Database.ReleasePools();
        void Replace(string staged, string target)
        {
            if (!File.Exists(staged)) return;
            if (File.Exists(target)) File.Copy(target, target + ".before-restore", overwrite: true);
            foreach (var side in new[] { "-wal", "-shm" })
                if (File.Exists(target + side)) File.Delete(target + side);
            File.Copy(staged, target, overwrite: true);
        }
        Replace(Path.Combine(stagingDir, DbEntry), dbPath);
        Replace(Path.Combine(stagingDir, SettingsEntry), settingsPath);
        try { Directory.Delete(stagingDir, true); } catch { }
    }
}
