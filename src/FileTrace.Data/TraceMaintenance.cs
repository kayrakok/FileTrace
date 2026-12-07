using System.Globalization;
using System.Text;
using System.Text.Json;
using FileTrace.Core;
using FileTrace.Core.Model;
using Microsoft.Data.Sqlite;

namespace FileTrace.Data;

/// <summary>Retention, privacy deletion and export.</summary>
public sealed class TraceMaintenance
{
    private readonly TraceDatabase _db;

    public TraceMaintenance(TraceDatabase db) => _db = db;

    /// <summary>Deletes history older than <paramref name="days"/> days. Works in small batches to keep locks short.</summary>
    public int ApplyRetention(int days, CancellationToken ct = default)
    {
        if (days <= 0) return 0;
        var cutoff = Db.ToMs(DateTime.UtcNow.AddDays(-days));
        using var c = _db.OpenConnection();
        var total = 0;
        int n;
        do
        {
            ct.ThrowIfCancellationRequested();
            n = c.Exec("DELETE FROM events WHERE id IN (SELECT id FROM events WHERE time<@c LIMIT 5000);", null, ("@c", cutoff));
            total += n;
        } while (n > 0);
        do
        {
            ct.ThrowIfCancellationRequested();
            n = c.Exec("DELETE FROM names WHERE id IN (SELECT id FROM names WHERE to_time IS NOT NULL AND to_time<@c LIMIT 5000);", null, ("@c", cutoff));
        } while (n > 0);
        do
        {
            ct.ThrowIfCancellationRequested();
            // Missing files whose last trace is older than the retention period are removed entirely.
            n = c.Exec("""
                DELETE FROM files WHERE id IN (SELECT id FROM files WHERE state<>0 AND last_seen<@c LIMIT 5000);
                """, null, ("@c", cutoff));
            total += n;
        } while (n > 0);
        c.Exec("DELETE FROM names WHERE file_id NOT IN (SELECT id FROM files);");
        c.Exec("DELETE FROM gaps WHERE end_time<@c;", null, ("@c", cutoff));
        return total;
    }

    /// <summary>Removes every recorded trace below a folder (privacy). Returns removed file records.</summary>
    public int DeleteHistoryUnder(long volumeId, string relFolder)
    {
        relFolder = PathUtil.Normalize(relFolder).TrimStart('\\');
        var (lo, hi) = PathUtil.PrefixRange(relFolder);
        using var c = _db.OpenConnection();
        using var tx = c.BeginTransaction();
        var ids = new List<long>();
        using (var cmd = c.Cmd("SELECT DISTINCT file_id FROM names WHERE rel_path=@f OR (rel_path>=@lo AND rel_path<@hi);", tx))
        {
            cmd.P("@f", relFolder).P("@lo", lo).P("@hi", hi);
            using var r = cmd.ExecuteReader();
            while (r.Read()) ids.Add(r.GetInt64(0));
        }
        // names.rel_path has no index-friendly collation guarantee for every file → also check files table.
        using (var cmd = c.Cmd("SELECT id FROM files WHERE volume_id=@v AND (rel_path=@f OR (rel_path>=@lo AND rel_path<@hi));", tx))
        {
            cmd.P("@v", volumeId).P("@f", relFolder).P("@lo", lo).P("@hi", hi);
            using var r = cmd.ExecuteReader();
            while (r.Read()) ids.Add(r.GetInt64(0));
        }
        ids = ids.Distinct().ToList();
        // Only files on this volume.
        var removed = 0;
        foreach (var id in ids)
        {
            var vol = c.Scalar("SELECT volume_id FROM files WHERE id=@id;", tx, ("@id", id));
            if (vol is null || Convert.ToInt64(vol) != volumeId) continue;
            c.Exec("DELETE FROM events WHERE file_id=@id;", tx, ("@id", id));
            c.Exec("DELETE FROM names WHERE file_id=@id;", tx, ("@id", id));
            c.Exec("DELETE FROM files WHERE id=@id;", tx, ("@id", id));
            removed++;
        }
        c.Exec("DELETE FROM events WHERE volume_id=@v AND (new_path=@f OR old_path=@f OR (new_path>=@lo AND new_path<@hi) OR (old_path>=@lo AND old_path<@hi));", tx,
            ("@v", volumeId), ("@f", relFolder), ("@lo", lo), ("@hi", hi));
        tx.Commit();
        return removed;
    }

    /// <summary>Deletes the complete history but keeps volume tracking state (cursors, directory map).</summary>
    public void DeleteAllHistory()
    {
        using var c = _db.OpenConnection();
        using (var tx = c.BeginTransaction())
        {
            c.Exec("DELETE FROM events; DELETE FROM names; DELETE FROM files; DELETE FROM gaps; DELETE FROM snapshots;", tx);
            tx.Commit();
        }
        c.Exec("INSERT INTO names_fts(names_fts) VALUES('rebuild');");
        c.Exec("VACUUM;");
    }

    public void DeleteFileHistory(long fileId)
    {
        using var c = _db.OpenConnection();
        using var tx = c.BeginTransaction();
        c.Exec("DELETE FROM events WHERE file_id=@id; DELETE FROM names WHERE file_id=@id; DELETE FROM files WHERE id=@id;", tx, ("@id", fileId));
        tx.Commit();
    }

    /// <summary>Exports events as CSV (UTF-8 with BOM so Excel opens Turkish characters correctly).</summary>
    public int ExportEventsCsv(string file, DateTime? from = null, DateTime? to = null)
    {
        using var c = _db.OpenConnection();
        var volumes = new TraceQueries(_db).GetVolumes().ToDictionary(v => v.Id);
        using var w = new StreamWriter(file, false, new UTF8Encoding(true));
        w.WriteLine("Zaman;Olay;Eski Yol;Yeni Yol;Boyut;Kaynak;Güvenilirlik;Sürücü");
        using var cmd = c.Cmd("SELECT time, kind, old_path, new_path, size, source, confidence, volume_id FROM events WHERE time>=@a AND time<=@b ORDER BY time;");
        cmd.P("@a", from is null ? 0 : Db.ToMs(from.Value)).P("@b", to is null ? long.MaxValue : Db.ToMs(to.Value));
        using var r = cmd.ExecuteReader();
        var n = 0;
        while (r.Read())
        {
            volumes.TryGetValue(r.IsDBNull(7) ? -1 : r.GetInt64(7), out var vol);
            string Disp(int i) => r.IsDBNull(i) ? "" : (vol?.ToDisplayPath(r.GetString(i)) ?? r.GetString(i));
            w.Write(Db.FromMs(r.GetInt64(0)).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)); w.Write(';');
            w.Write(((FileEventKind)r.GetInt32(1)).ToString()); w.Write(';');
            w.Write(Csv(Disp(2))); w.Write(';');
            w.Write(Csv(Disp(3))); w.Write(';');
            w.Write(r.IsDBNull(4) ? "" : r.GetInt64(4).ToString(CultureInfo.InvariantCulture)); w.Write(';');
            w.Write(((EventSource)r.GetInt32(5)).ToString()); w.Write(';');
            w.Write(((Confidence)r.GetInt32(6)).ToString()); w.Write(';');
            w.WriteLine(Csv(vol?.DisplayName ?? ""));
            n++;
        }
        return n;
    }

    /// <summary>Exports tracked files with their name history as JSON.</summary>
    public int ExportFilesJson(string file)
    {
        var q = new TraceQueries(_db);
        var volumes = q.GetVolumes().ToDictionary(v => v.Id);
        using var c = _db.OpenConnection();
        using var stream = File.Create(file);
        using var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        json.WriteStartObject();
        json.WriteString("exportedAt", DateTime.UtcNow);
        json.WriteString("application", "FileTrace");
        json.WriteStartArray("files");
        using var cmd = c.Cmd("SELECT id, volume_id, name, rel_path, state, first_seen, last_seen, size, is_dir FROM files ORDER BY id;");
        using var r = cmd.ExecuteReader();
        var n = 0;
        while (r.Read())
        {
            var id = r.GetInt64(0);
            volumes.TryGetValue(r.GetInt64(1), out var vol);
            json.WriteStartObject();
            json.WriteNumber("id", id);
            json.WriteString("volume", vol?.DisplayName);
            json.WriteString("name", r.GetString(2));
            json.WriteString("lastKnownPath", vol?.ToDisplayPath(r.GetString(3)) ?? r.GetString(3));
            json.WriteString("state", ((FileState)r.GetInt32(4)).ToString());
            json.WriteString("firstSeen", Db.FromMs(r.GetInt64(5)));
            json.WriteString("lastSeen", Db.FromMs(r.GetInt64(6)));
            if (!r.IsDBNull(7)) json.WriteNumber("size", r.GetInt64(7));
            json.WriteBoolean("isDirectory", r.GetInt64(8) != 0);
            json.WriteStartArray("locations");
            foreach (var h in q.GetNameHistory(id))
            {
                json.WriteStartObject();
                json.WriteString("path", vol?.ToDisplayPath(h.RelativePath) ?? h.RelativePath);
                json.WriteString("from", h.From);
                if (h.To is not null) json.WriteString("to", h.To.Value);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
            n++;
        }
        json.WriteEndArray();
        json.WriteEndObject();
        return n;
    }

    private static string Csv(string s) =>
        s.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    // ----------------------------------------------------------------- snapshots (non-NTFS drives)

    public Dictionary<string, (long Size, long MTime, bool IsDir)> LoadSnapshot(long volumeId)
    {
        using var c = _db.OpenConnection();
        using var cmd = c.Cmd("SELECT rel_path, size, mtime, is_dir FROM snapshots WHERE volume_id=@v;");
        cmd.P("@v", volumeId);
        using var r = cmd.ExecuteReader();
        var d = new Dictionary<string, (long, long, bool)>(StringComparer.OrdinalIgnoreCase);
        while (r.Read()) d[r.GetString(0)] = (r.GetInt64(1), r.GetInt64(2), r.GetInt64(3) != 0);
        return d;
    }

    public void ReplaceSnapshot(long volumeId, IEnumerable<(string Path, long Size, long MTime, bool IsDir)> entries)
    {
        using var c = _db.OpenConnection();
        using var tx = c.BeginTransaction();
        c.Exec("DELETE FROM snapshots WHERE volume_id=@v;", tx, ("@v", volumeId));
        using var cmd = c.Cmd("INSERT OR REPLACE INTO snapshots(volume_id, rel_path, size, mtime, is_dir) VALUES(@v,@p,@s,@m,@d);", tx);
        var pv = cmd.Parameters.Add("@v", SqliteType.Integer); pv.Value = volumeId;
        var pp = cmd.Parameters.Add("@p", SqliteType.Text);
        var psz = cmd.Parameters.Add("@s", SqliteType.Integer);
        var pm = cmd.Parameters.Add("@m", SqliteType.Integer);
        var pd = cmd.Parameters.Add("@d", SqliteType.Integer);
        foreach (var e in entries)
        {
            pp.Value = e.Path; psz.Value = e.Size; pm.Value = e.MTime; pd.Value = e.IsDir ? 1 : 0;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }
}
