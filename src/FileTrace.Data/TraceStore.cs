using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Core.Usn;
using Microsoft.Data.Sqlite;

namespace FileTrace.Data;

public sealed record BatchResult(int EventsWritten, int Skipped, int FilesCreated);

/// <summary>Cursor state persisted atomically with each batch of changes.</summary>
public sealed record JournalCursor(ulong JournalId, long NextUsn, long ResumeUsn);

/// <summary>
/// Write side of the database. All writes of one batch (events, file states, directory map changes and the
/// journal cursor) are committed in a single transaction so that a crash never loses or duplicates events.
/// </summary>
public sealed partial class TraceStore : IDisposable
{
    private readonly TraceDatabase _db;
    private readonly SqliteConnection _c;
    private readonly Lock _lock = new();

    public static readonly TimeSpan ModifiedCoalesceWindow = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan DuplicateWindow = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan CrossVolumeWindow = TimeSpan.FromMinutes(3);

    public TraceStore(TraceDatabase db)
    {
        _db = db;
        _c = db.OpenConnection();
    }

    public TraceDatabase Database => _db;

    public void Dispose() => _c.Dispose();

    // ----------------------------------------------------------------- volumes

    public VolumeRecord UpsertVolume(VolumeInfo info, DateTime now)
    {
        lock (_lock)
        {
            using var tx = _c.BeginTransaction();
            var id = _c.Scalar("SELECT id FROM volumes WHERE volume_key=@k;", tx, ("@k", info.VolumeKey));
            if (id is null)
            {
                // A different mount point may hold an old record with the same GUID path but other key → new volume.
                _c.Exec("""
                    INSERT INTO volumes(volume_key, guid_path, serial, label, file_system, mount_point, drive_kind,
                                        total_size, free_space, is_connected, first_seen, last_seen)
                    VALUES(@k,@g,@s,@l,@fs,@m,@dk,@ts,@fr,1,@now,@now);
                    """, tx, ("@k", info.VolumeKey), ("@g", info.GuidPath), ("@s", (long)info.SerialNumber), ("@l", info.Label),
                    ("@fs", info.FileSystem), ("@m", info.MountPoint), ("@dk", (int)info.DriveKind), ("@ts", info.TotalSize),
                    ("@fr", info.FreeSpace), ("@now", Db.ToMs(now)));
                id = _c.Scalar("SELECT last_insert_rowid();", tx);
            }
            else
            {
                // Same volume, possibly with another drive letter → update the mount point.
                _c.Exec("UPDATE volumes SET mount_point=NULL WHERE mount_point=@m AND id<>@id;", tx, ("@m", info.MountPoint), ("@id", id));
                _c.Exec("""
                    UPDATE volumes SET guid_path=@g, label=@l, mount_point=@m, drive_kind=@dk, total_size=@ts, free_space=@fr,
                                       is_connected=1 WHERE id=@id;
                    """, tx, ("@g", info.GuidPath), ("@l", info.Label), ("@m", info.MountPoint), ("@dk", (int)info.DriveKind),
                    ("@ts", info.TotalSize), ("@fr", info.FreeSpace), ("@id", id));
            }
            tx.Commit();
            return TraceQueries.ReadVolume(_c, Convert.ToInt64(id))!;
        }
    }

    public VolumeRecord? GetVolume(long id)
    {
        lock (_lock) return TraceQueries.ReadVolume(_c, id);
    }

    public void SetVolumeState(long id, bool? connected = null, TrackingMode? mode = null, VolumeStatus? status = null,
        string? detail = null, bool clearDetail = false, DateTime? lastSeen = null)
    {
        lock (_lock)
        {
            using var cmd = _c.Cmd("""
                UPDATE volumes SET
                  is_connected = COALESCE(@c, is_connected),
                  tracking_mode = COALESCE(@m, tracking_mode),
                  status = COALESCE(@s, status),
                  status_detail = CASE WHEN @clear=1 THEN NULL ELSE COALESCE(@d, status_detail) END,
                  last_seen = COALESCE(@ls, last_seen)
                WHERE id=@id;
                """);
            cmd.P("@c", connected is null ? null : (connected.Value ? 1 : 0)).P("@m", mode is null ? null : (int)mode)
               .P("@s", status is null ? null : (int)status).P("@d", detail).P("@clear", clearDetail ? 1 : 0)
               .P("@ls", lastSeen is null ? null : Db.ToMs(lastSeen.Value)).P("@id", id);
            cmd.ExecuteNonQuery();
        }
    }

    public void SetVolumeTrackingEnabled(long id, bool enabled)
    {
        lock (_lock) _c.Exec("UPDATE volumes SET tracking_enabled=@e WHERE id=@id;", null, ("@e", enabled ? 1 : 0), ("@id", id));
    }

    public void MarkAllVolumesDisconnected()
    {
        lock (_lock) _c.Exec("UPDATE volumes SET is_connected=0;");
    }

    public void SaveJournalInfo(long volumeId, UsnJournalData data, DateTime? oldestRecord)
    {
        lock (_lock)
            _c.Exec("UPDATE volumes SET journal_first_usn=@f, journal_max_size=@m, journal_oldest_time=COALESCE(@o, journal_oldest_time) WHERE id=@id;", null,
                ("@f", data.FirstUsn), ("@m", (long)data.MaximumSize), ("@o", oldestRecord is null ? null : Db.ToMs(oldestRecord.Value)), ("@id", volumeId));
    }

    public void SetHistoryImported(long volumeId)
    {
        lock (_lock) _c.Exec("UPDATE volumes SET history_imported=1 WHERE id=@id;", null, ("@id", volumeId));
    }

    /// <summary>Clears the stored cursor so the next start performs a full re-initialisation.</summary>
    public void ResetJournalCursor(long volumeId)
    {
        lock (_lock)
        {
            using var tx = _c.BeginTransaction();
            _c.Exec("UPDATE volumes SET journal_id=NULL, next_usn=NULL, resume_usn=NULL, dirs_ready=0 WHERE id=@id;", tx, ("@id", volumeId));
            _c.Exec("DELETE FROM dirs WHERE volume_id=@id;", tx, ("@id", volumeId));
            tx.Commit();
        }
    }

    // ----------------------------------------------------------------- directory map

    public DirectoryMap LoadDirectories(long volumeId, ulong rootRef)
    {
        lock (_lock)
        {
            var count = Convert.ToInt32(_c.Scalar("SELECT count(*) FROM dirs WHERE volume_id=@v;", null, ("@v", volumeId)));
            var map = new DirectoryMap(rootRef, count);
            using var cmd = _c.Cmd("SELECT frn, parent_frn, name FROM dirs WHERE volume_id=@v;");
            cmd.P("@v", volumeId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
                map.Set(Db.FrnFromDb(r.GetInt64(0)), Db.FrnFromDb(r.GetInt64(1)), r.GetString(2), trackDirty: false);
            return map;
        }
    }

    /// <summary>Replaces the persisted directory map (after an MFT enumeration) and stores the cursor.</summary>
    public void ReplaceDirectories(long volumeId, DirectoryMap map, JournalCursor cursor)
    {
        lock (_lock)
        {
            using var tx = _c.BeginTransaction();
            _c.Exec("DELETE FROM dirs WHERE volume_id=@v;", tx, ("@v", volumeId));
            using (var cmd = _c.Cmd("INSERT INTO dirs(volume_id, frn, parent_frn, name) VALUES(@v,@f,@p,@n);", tx))
            {
                var pv = cmd.Parameters.Add("@v", SqliteType.Integer);
                var pf = cmd.Parameters.Add("@f", SqliteType.Integer);
                var pp = cmd.Parameters.Add("@p", SqliteType.Integer);
                var pn = cmd.Parameters.Add("@n", SqliteType.Text);
                cmd.Prepare();
                pv.Value = volumeId;
                foreach (var (frn, e) in map.Entries)
                {
                    pf.Value = Db.FrnToDb(frn);
                    pp.Value = Db.FrnToDb(e.ParentRef);
                    pn.Value = e.Name;
                    cmd.ExecuteNonQuery();
                }
            }
            SaveCursor(volumeId, cursor, tx);
            _c.Exec("UPDATE volumes SET dirs_ready=1, root_frn=@r WHERE id=@v;", tx, ("@r", Db.FrnToDb(map.RootRef)), ("@v", volumeId));
            tx.Commit();
            map.ClearDirty();
        }
    }

    private void SaveCursor(long volumeId, JournalCursor cursor, SqliteTransaction tx) =>
        _c.Exec("UPDATE volumes SET journal_id=@j, next_usn=@n, resume_usn=@r WHERE id=@v;", tx,
            ("@j", Db.FrnToDb(cursor.JournalId)), ("@n", cursor.NextUsn), ("@r", cursor.ResumeUsn), ("@v", volumeId));

    private void PersistDirectoryChanges(long volumeId, DirectoryMap map, SqliteTransaction tx)
    {
        if (!map.HasChanges) return;
        var (ups, dels) = map.TakeChanges();
        if (ups.Count > 0)
        {
            using var cmd = _c.Cmd("INSERT OR REPLACE INTO dirs(volume_id, frn, parent_frn, name) VALUES(@v,@f,@p,@n);", tx);
            var pv = cmd.Parameters.Add("@v", SqliteType.Integer); pv.Value = volumeId;
            var pf = cmd.Parameters.Add("@f", SqliteType.Integer);
            var pp = cmd.Parameters.Add("@p", SqliteType.Integer);
            var pn = cmd.Parameters.Add("@n", SqliteType.Text);
            foreach (var (frn, e) in ups)
            {
                pf.Value = Db.FrnToDb(frn); pp.Value = Db.FrnToDb(e.ParentRef); pn.Value = e.Name;
                cmd.ExecuteNonQuery();
            }
        }
        if (dels.Count > 0)
        {
            using var cmd = _c.Cmd("DELETE FROM dirs WHERE volume_id=@v AND frn=@f;", tx);
            var pv = cmd.Parameters.Add("@v", SqliteType.Integer); pv.Value = volumeId;
            var pf = cmd.Parameters.Add("@f", SqliteType.Integer);
            foreach (var frn in dels) { pf.Value = Db.FrnToDb(frn); cmd.ExecuteNonQuery(); }
        }
    }

    // ----------------------------------------------------------------- gaps & system events

    public void AddGap(long? volumeId, DateTime start, DateTime end, string reason, string? detail = null)
    {
        lock (_lock)
        {
            if (end < start) end = start;
            _c.Exec("INSERT INTO gaps(volume_id, start_time, end_time, reason, detail) VALUES(@v,@s,@e,@r,@d);", null,
                ("@v", volumeId), ("@s", Db.ToMs(start)), ("@e", Db.ToMs(end)), ("@r", reason), ("@d", detail));
            _c.Exec("INSERT INTO events(volume_id, time, kind, source, confidence, detail) VALUES(@v,@t,@k,@s,@c,@d);", null,
                ("@v", volumeId), ("@t", Db.ToMs(end)), ("@k", (int)FileEventKind.TrackingGap), ("@s", (int)EventSource.System),
                ("@c", (int)Confidence.High), ("@d", reason));
        }
    }

    public void AddSystemEvent(long? volumeId, FileEventKind kind, DateTime time, string? detail = null)
    {
        lock (_lock)
            _c.Exec("INSERT INTO events(volume_id, time, kind, source, confidence, detail) VALUES(@v,@t,@k,@s,@c,@d);", null,
                ("@v", volumeId), ("@t", Db.ToMs(time)), ("@k", (int)kind), ("@s", (int)EventSource.System), ("@c", (int)Confidence.High), ("@d", detail));
    }

    // ----------------------------------------------------------------- meta & commands

    public void SetMeta(string key, string? value)
    {
        lock (_lock) _c.Exec("INSERT OR REPLACE INTO meta(key, value) VALUES(@k,@v);", null, ("@k", key), ("@v", value));
    }

    public string? GetMeta(string key)
    {
        lock (_lock) return _c.Scalar("SELECT value FROM meta WHERE key=@k;", null, ("@k", key)) as string;
    }

    public long EnqueueCommand(string kind, string? arg)
    {
        lock (_lock)
        {
            _c.Exec("INSERT INTO commands(kind, arg, created) VALUES(@k,@a,@t);", null, ("@k", kind), ("@a", arg), ("@t", Db.ToMs(DateTime.UtcNow)));
            return Convert.ToInt64(_c.Scalar("SELECT last_insert_rowid();"));
        }
    }

    public List<(long Id, string Kind, string? Arg)> TakePendingCommands()
    {
        lock (_lock)
        {
            var list = new List<(long, string, string?)>();
            using (var cmd = _c.Cmd("SELECT id, kind, arg FROM commands WHERE done=0 ORDER BY id;"))
            using (var r = cmd.ExecuteReader())
                while (r.Read()) list.Add((r.GetInt64(0), r.GetString(1), r.GetStringOrNull(2)));
            foreach (var (id, _, _) in list) _c.Exec("UPDATE commands SET done=1 WHERE id=@id;", null, ("@id", id));
            return list;
        }
    }

    public void CompleteCommand(long id, string result)
    {
        lock (_lock)
        {
            _c.Exec("UPDATE commands SET done=2, result=@r WHERE id=@id;", null, ("@r", result), ("@id", id));
            _c.Exec("DELETE FROM commands WHERE done=2 AND created < @t;", null, ("@t", Db.ToMs(DateTime.UtcNow.AddDays(-1))));
        }
    }
}
