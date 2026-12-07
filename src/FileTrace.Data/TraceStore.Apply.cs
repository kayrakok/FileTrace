using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Core.Usn;
using Microsoft.Data.Sqlite;

namespace FileTrace.Data;

public sealed partial class TraceStore
{
    private sealed class FileRow
    {
        public long Id;
        public ulong? Frn;
        public bool IsDir;
        public string Name = "";
        public string RelPath = "";
        public long? Size;
        public FileState State;
        public long LastSeen;
        public long? LinkedFileId;
    }

    /// <summary>
    /// Applies a batch of changes for one volume, persists directory map changes and the cursor, all in one transaction.
    /// </summary>
    public BatchResult ApplyBatch(long volumeId, IReadOnlyList<FileChange> changes, DirectoryMap? dirs = null, JournalCursor? cursor = null)
    {
        lock (_lock)
        {
            using var tx = _c.BeginTransaction();
            int written = 0, skipped = 0, created = 0;
            long lastTime = 0;
            foreach (var change in changes)
            {
                var (w, c) = ApplyOne(change, tx);
                if (w) written++; else skipped++;
                created += c;
                lastTime = Math.Max(lastTime, Db.ToMs(change.TimeUtc));
            }
            if (dirs is not null) PersistDirectoryChanges(volumeId, dirs, tx);
            if (cursor is not null) SaveCursor(volumeId, cursor, tx);
            if (lastTime > 0)
                _c.Exec("UPDATE volumes SET last_event_time=MAX(COALESCE(last_event_time,0), @t) WHERE id=@v;", tx, ("@t", lastTime), ("@v", volumeId));
            tx.Commit();
            return new BatchResult(written, skipped, created);
        }
    }

    private (bool Written, int Created) ApplyOne(FileChange ch, SqliteTransaction tx)
    {
        var t = Db.ToMs(ch.TimeUtc);
        var createdFiles = 0;
        FileRow? file = Find(ch, tx);

        if (file is not null && IsDuplicate(file.Id, ch, t, tx))
            return (false, 0);

        switch (ch.Kind)
        {
            case FileEventKind.Created:
            {
                if (file is null || (file.Frn is null && file.State != FileState.Exists))
                {
                    file = InsertFile(ch, ch.NewPath!, t, FileState.Exists, tx);
                    createdFiles++;
                }
                else
                {
                    if (!string.Equals(file.RelPath, ch.NewPath, StringComparison.OrdinalIgnoreCase))
                        MoveFile(file, ch.NewPath!, t, tx);
                    UpdateState(file.Id, FileState.Exists, t, ch.Size, tx, clearDeleted: true);
                }
                InsertEvent(file.Id, ch, t, tx);
                CorrelateCreated(file, ch, t, tx);
                return (true, createdFiles);
            }
            case FileEventKind.Renamed or FileEventKind.Moved or FileEventKind.RenamedAndMoved or FileEventKind.Restored:
            {
                if (file is null)
                {
                    file = InsertFile(ch, ch.OldPath ?? ch.NewPath!, t, FileState.Exists, tx, Confidence.Medium);
                    createdFiles++;
                }
                var oldPath = ch.OldPath ?? file.RelPath;
                MoveFile(file, ch.NewPath!, t, tx);
                UpdateState(file.Id, FileState.Exists, t, ch.Size, tx, clearDeleted: ch.Kind == FileEventKind.Restored);
                InsertEvent(file.Id, ch, t, tx);
                if (ch.IsDirectory && ch.Kind != FileEventKind.Restored)
                    RemapDescendants(ch.VolumeId, oldPath, ch.NewPath!, t, ch, tx);
                return (true, createdFiles);
            }
            case FileEventKind.Recycled:
            {
                if (file is null)
                {
                    file = InsertFile(ch, ch.OldPath!, t, FileState.InRecycleBin, tx);
                    createdFiles++;
                }
                _c.Exec("UPDATE files SET state=@s, deleted_at=@t, recycle_path=@rp, last_seen=MAX(last_seen,@t) WHERE id=@id;", tx,
                    ("@s", (int)FileState.InRecycleBin), ("@t", t), ("@rp", ch.NewPath), ("@id", file.Id));
                if (ch.IsDirectory && ch.OldPath is not null)
                {
                    var (lo, hi) = PathUtil.PrefixRange(ch.OldPath);
                    _c.Exec("UPDATE files SET state=@s, deleted_at=@t WHERE volume_id=@v AND rel_path>=@lo AND rel_path<@hi AND state=0;", tx,
                        ("@s", (int)FileState.InRecycleBin), ("@t", t), ("@v", ch.VolumeId), ("@lo", lo), ("@hi", hi));
                }
                InsertEvent(file.Id, ch, t, tx);
                return (true, createdFiles);
            }
            case FileEventKind.Deleted:
            {
                if (file is null)
                {
                    file = InsertFile(ch, ch.OldPath!, t, FileState.Deleted, tx);
                    createdFiles++;
                }
                if (file.State != FileState.MovedToOtherVolume)
                    _c.Exec("UPDATE files SET state=@s, deleted_at=@t, last_seen=MAX(last_seen,@t) WHERE id=@id;", tx,
                        ("@s", (int)FileState.Deleted), ("@t", t), ("@id", file.Id));
                InsertEvent(file.Id, ch, t, tx);
                if (!ch.IsDirectory && ch.Detail is null) CorrelateDeleted(file, ch, t, tx);
                return (true, createdFiles);
            }
            case FileEventKind.Modified:
            {
                if (file is null)
                {
                    file = InsertFile(ch, ch.NewPath!, t, FileState.Exists, tx, Confidence.Medium);
                    createdFiles++;
                }
                UpdateState(file.Id, FileState.Exists, t, ch.Size, tx, clearDeleted: false, onlyIfUnknown: true);
                // Coalesce frequent saves into a single event.
                using (var cmd = _c.Cmd("SELECT id, kind, time FROM events WHERE file_id=@f ORDER BY id DESC LIMIT 1;", tx))
                {
                    cmd.P("@f", file.Id);
                    using var r = cmd.ExecuteReader();
                    if (r.Read() && r.GetInt32(1) == (int)FileEventKind.Modified &&
                        t - r.GetInt64(2) < (long)ModifiedCoalesceWindow.TotalMilliseconds && t >= r.GetInt64(2))
                    {
                        var evId = r.GetInt64(0);
                        r.Close();
                        _c.Exec("UPDATE events SET time=@t, size=COALESCE(@s,size), usn=@u WHERE id=@id;", tx,
                            ("@t", t), ("@s", ch.Size), ("@u", ch.Usn), ("@id", evId));
                        return (true, createdFiles);
                    }
                }
                InsertEvent(file.Id, ch, t, tx);
                return (true, createdFiles);
            }
            default:
                InsertEvent(file?.Id, ch, t, tx);
                return (true, createdFiles);
        }
    }

    private FileRow? Find(FileChange ch, SqliteTransaction tx)
    {
        if (ch.FileRef != 0)
        {
            using var cmd = _c.Cmd("SELECT id, frn, is_dir, name, rel_path, size, state, last_seen, linked_file_id FROM files WHERE volume_id=@v AND frn=@f;", tx);
            cmd.P("@v", ch.VolumeId).P("@f", Db.FrnToDb(ch.FileRef));
            var row = ReadRow(cmd);
            if (row is not null) return row;
            // Fall back to a path match for records created by a non-USN source (e.g. watcher mode before).
            var p = ch.OldPath ?? ch.NewPath;
            if (p is null) return null;
            using var cmd2 = _c.Cmd("SELECT id, frn, is_dir, name, rel_path, size, state, last_seen, linked_file_id FROM files WHERE volume_id=@v AND rel_path=@p AND frn IS NULL AND state IN (0,1) ORDER BY id DESC LIMIT 1;", tx);
            cmd2.P("@v", ch.VolumeId).P("@p", p);
            row = ReadRow(cmd2);
            if (row is not null)
                _c.Exec("UPDATE files SET frn=@f WHERE id=@id;", tx, ("@f", Db.FrnToDb(ch.FileRef)), ("@id", row.Id));
            return row;
        }
        else
        {
            string?[] candidates = ch.Kind == FileEventKind.Created ? [ch.NewPath] : [ch.OldPath, ch.NewPath];
            foreach (var p in candidates)
            {
                if (p is null) continue;
                using var cmd = _c.Cmd("SELECT id, frn, is_dir, name, rel_path, size, state, last_seen, linked_file_id FROM files WHERE volume_id=@v AND rel_path=@p ORDER BY (state IN (0,1)) DESC, id DESC LIMIT 1;", tx);
                cmd.P("@v", ch.VolumeId).P("@p", p);
                var row = ReadRow(cmd);
                if (row is not null) return row;
            }
            return null;
        }
    }

    private static FileRow? ReadRow(SqliteCommand cmd)
    {
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new FileRow
        {
            Id = r.GetInt64(0),
            Frn = r.IsDBNull(1) ? null : Db.FrnFromDb(r.GetInt64(1)),
            IsDir = r.GetInt64(2) != 0,
            Name = r.GetString(3),
            RelPath = r.GetString(4),
            Size = r.GetLongOrNull(5),
            State = (FileState)r.GetInt32(6),
            LastSeen = r.GetInt64(7),
            LinkedFileId = r.GetLongOrNull(8),
        };
    }

    /// <summary>
    /// The same change can be reported twice (e.g. watcher and journal, or a replay after restart).
    /// An identical event for the same file within a few seconds is treated as a duplicate.
    /// </summary>
    private bool IsDuplicate(long fileId, FileChange ch, long t, SqliteTransaction tx)
    {
        if (ch.Kind == FileEventKind.Modified) return false; // coalesced separately
        using var cmd = _c.Cmd("""
            SELECT 1 FROM events WHERE file_id=@f AND kind=@k AND time BETWEEN @a AND @b
              AND COALESCE(old_path,'')=COALESCE(@o,'') AND COALESCE(new_path,'')=COALESCE(@n,'')
              AND (usn=0 OR @u=0 OR usn=@u OR source<>@src) LIMIT 1;
            """, tx);
        var w = (long)DuplicateWindow.TotalMilliseconds;
        cmd.P("@f", fileId).P("@k", (int)ch.Kind).P("@a", t - w).P("@b", t + w).P("@o", ch.OldPath).P("@n", ch.NewPath)
           .P("@u", ch.Usn).P("@src", (int)ch.Source);
        return cmd.ExecuteScalar() is not null;
    }

    private FileRow InsertFile(FileChange ch, string path, long t, FileState state, SqliteTransaction tx, Confidence? confidence = null)
    {
        var name = PathUtil.GetName(path);
        _c.Exec("""
            INSERT INTO files(volume_id, frn, is_dir, name, ext, rel_path, size, first_seen, last_seen, state, deleted_at, confidence)
            VALUES(@v,@f,@d,@n,@e,@p,@s,@t,@t,@st,@del,@c);
            """, tx, ("@v", ch.VolumeId), ("@f", ch.FileRef == 0 ? null : Db.FrnToDb(ch.FileRef)), ("@d", ch.IsDirectory ? 1 : 0),
            ("@n", name), ("@e", ch.IsDirectory ? "" : PathUtil.GetExtension(name)), ("@p", path), ("@s", ch.Size), ("@t", t),
            ("@st", (int)state), ("@del", state is FileState.Deleted or FileState.InRecycleBin ? t : null),
            ("@c", (int)(confidence is null ? ch.Confidence : (Confidence)Math.Min((int)confidence, (int)ch.Confidence))));
        var id = Convert.ToInt64(_c.Scalar("SELECT last_insert_rowid();", tx));
        _c.Exec("INSERT INTO names(file_id, name, rel_path, from_time) VALUES(@f,@n,@p,@t);", tx,
            ("@f", id), ("@n", name), ("@p", path), ("@t", t));
        return new FileRow { Id = id, Frn = ch.FileRef == 0 ? null : ch.FileRef, IsDir = ch.IsDirectory, Name = name, RelPath = path, Size = ch.Size, State = state, LastSeen = t };
    }

    private void MoveFile(FileRow file, string newPath, long t, SqliteTransaction tx)
    {
        var name = PathUtil.GetName(newPath);
        _c.Exec("UPDATE files SET name=@n, ext=@e, rel_path=@p, recycle_path=NULL WHERE id=@id;", tx,
            ("@n", name), ("@e", file.IsDir ? "" : PathUtil.GetExtension(name)), ("@p", newPath), ("@id", file.Id));
        _c.Exec("UPDATE names SET to_time=@t WHERE file_id=@f AND to_time IS NULL;", tx, ("@t", t), ("@f", file.Id));
        _c.Exec("INSERT INTO names(file_id, name, rel_path, from_time) VALUES(@f,@n,@p,@t);", tx,
            ("@f", file.Id), ("@n", name), ("@p", newPath), ("@t", t));
        file.Name = name;
        file.RelPath = newPath;
    }

    private void UpdateState(long id, FileState state, long t, long? size, SqliteTransaction tx, bool clearDeleted, bool onlyIfUnknown = false)
    {
        _c.Exec($"""
            UPDATE files SET state=@s, last_seen=MAX(last_seen,@t), size=COALESCE(@sz,size)
              {(clearDeleted ? ", deleted_at=NULL, recycle_path=NULL" : "")}
            WHERE id=@id {(onlyIfUnknown ? "AND state IN (0,3)" : "")};
            """, tx, ("@s", (int)state), ("@t", t), ("@sz", size), ("@id", id));
    }

    private void InsertEvent(long? fileId, FileChange ch, long t, SqliteTransaction tx)
    {
        _c.Exec("""
            INSERT INTO events(file_id, volume_id, time, kind, is_dir, old_path, new_path, size, usn, source, confidence, detail)
            VALUES(@f,@v,@t,@k,@d,@o,@n,@s,@u,@src,@c,@det);
            """, tx, ("@f", fileId), ("@v", ch.VolumeId), ("@t", t), ("@k", (int)ch.Kind), ("@d", ch.IsDirectory ? 1 : 0),
            ("@o", ch.OldPath), ("@n", ch.NewPath), ("@s", ch.Size), ("@u", ch.Usn), ("@src", (int)ch.Source),
            ("@c", (int)ch.Confidence), ("@det", ch.Detail));
    }

    /// <summary>
    /// After a folder rename/move, tracked items below it get new paths. Name history is extended so that a search
    /// for the old folder still finds them.
    /// </summary>
    private void RemapDescendants(long volumeId, string oldPrefix, string newPrefix, long t, FileChange parent, SqliteTransaction tx)
    {
        var (lo, hi) = PathUtil.PrefixRange(oldPrefix);
        var rows = new List<(long Id, string Path, bool IsDir)>();
        using (var cmd = _c.Cmd("SELECT id, rel_path, is_dir FROM files WHERE volume_id=@v AND rel_path>=@lo AND rel_path<@hi AND state IN (0,3);", tx))
        {
            cmd.P("@v", volumeId).P("@lo", lo).P("@hi", hi);
            using var r = cmd.ExecuteReader();
            while (r.Read()) rows.Add((r.GetInt64(0), r.GetString(1), r.GetInt64(2) != 0));
        }
        var writeEvents = rows.Count <= 500;
        foreach (var (id, path, isDir) in rows)
        {
            var np = PathUtil.ReplacePrefix(path, oldPrefix, newPrefix);
            _c.Exec("UPDATE files SET rel_path=@p WHERE id=@id;", tx, ("@p", np), ("@id", id));
            _c.Exec("UPDATE names SET to_time=@t WHERE file_id=@f AND to_time IS NULL;", tx, ("@t", t), ("@f", id));
            _c.Exec("INSERT INTO names(file_id, name, rel_path, from_time) VALUES(@f,@n,@p,@t);", tx,
                ("@f", id), ("@n", PathUtil.GetName(np)), ("@p", np), ("@t", t));
            if (writeEvents)
                InsertEvent(id, parent with { Kind = FileEventKind.ParentMoved, OldPath = path, NewPath = np, IsDirectory = isDir, FileRef = 0, Detail = null }, t, tx);
        }
    }

    // ----------------------------------------------------------------- cross volume correlation

    private void CorrelateCreated(FileRow file, FileChange ch, long t, SqliteTransaction tx)
    {
        if (ch.IsDirectory) return;
        var w = (long)CrossVolumeWindow.TotalMilliseconds;
        using var cmd = _c.Cmd("""
            SELECT id, volume_id, rel_path FROM files
            WHERE name=@n AND volume_id<>@v AND state=2 AND linked_file_id IS NULL AND is_dir=0
              AND deleted_at BETWEEN @a AND @b AND (size IS NULL OR @s IS NULL OR size=@s)
            ORDER BY deleted_at DESC LIMIT 1;
            """, tx);
        cmd.P("@n", file.Name).P("@v", ch.VolumeId).P("@a", t - w).P("@b", t + 5000).P("@s", ch.Size);
        using var r = cmd.ExecuteReader();
        if (r.Read())
        {
            var srcId = r.GetInt64(0);
            var srcVol = r.GetInt64(1);
            var srcPath = r.GetString(2);
            r.Close();
            LinkCrossVolume(srcId, srcVol, srcPath, file.Id, ch.VolumeId, file.RelPath, t, tx);
            return;
        }
        r.Close();

        // Possible copy: same name and size exists elsewhere.
        if (ch.Size is > 0)
        {
            var other = _c.Scalar("""
                SELECT id FROM files WHERE name=@n AND size=@s AND id<>@id AND state=0 AND is_dir=0 ORDER BY last_seen DESC LIMIT 1;
                """, tx, ("@n", file.Name), ("@s", ch.Size), ("@id", file.Id));
            if (other is not null)
            {
                _c.Exec("UPDATE files SET linked_file_id=@o, link_kind=@k WHERE id=@id AND linked_file_id IS NULL;", tx,
                    ("@o", other), ("@k", (int)LinkKind.PossibleCopyOf), ("@id", file.Id));
                InsertEvent(file.Id, ch with { Kind = FileEventKind.PossibleCopy, Source = EventSource.Correlation, Confidence = Confidence.Low, Detail = $"file:{other}" }, t, tx);
            }
        }
    }

    private void CorrelateDeleted(FileRow file, FileChange ch, long t, SqliteTransaction tx)
    {
        var w = (long)CrossVolumeWindow.TotalMilliseconds;
        using var cmd = _c.Cmd("""
            SELECT id, volume_id, rel_path FROM files
            WHERE name=@n AND volume_id<>@v AND state=0 AND (linked_file_id IS NULL OR link_kind=3) AND is_dir=0
              AND first_seen BETWEEN @a AND @b AND (size IS NULL OR @s IS NULL OR size=@s)
            ORDER BY first_seen DESC LIMIT 1;
            """, tx);
        cmd.P("@n", file.Name).P("@v", ch.VolumeId).P("@a", t - w).P("@b", t + 5000).P("@s", file.Size);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return;
        var dstId = r.GetInt64(0);
        var dstVol = r.GetInt64(1);
        var dstPath = r.GetString(2);
        r.Close();
        LinkCrossVolume(file.Id, ch.VolumeId, file.RelPath, dstId, dstVol, dstPath, t, tx);
    }

    private void LinkCrossVolume(long srcId, long srcVol, string srcPath, long dstId, long dstVol, string dstPath, long t, SqliteTransaction tx)
    {
        _c.Exec("UPDATE files SET state=@s, linked_file_id=@d, link_kind=@k WHERE id=@id;", tx,
            ("@s", (int)FileState.MovedToOtherVolume), ("@d", dstId), ("@k", (int)LinkKind.MovedToOtherVolume), ("@id", srcId));
        _c.Exec("UPDATE files SET linked_file_id=@sid, link_kind=@k WHERE id=@id;", tx,
            ("@sid", srcId), ("@k", (int)LinkKind.MovedFromOtherVolume), ("@id", dstId));
        _c.Exec("""
            INSERT INTO events(file_id, volume_id, time, kind, old_path, new_path, source, confidence, detail)
            VALUES(@f,@v,@t,@k,@o,@n,@src,@c,@d);
            """, tx, ("@f", srcId), ("@v", srcVol), ("@t", t), ("@k", (int)FileEventKind.MovedToOtherVolume), ("@o", srcPath),
            ("@n", dstPath), ("@src", (int)EventSource.Correlation), ("@c", (int)Confidence.Medium), ("@d", $"target-volume:{dstVol};file:{dstId}"));
    }

    // ----------------------------------------------------------------- hashing support

    public void SetHash(long fileId, string hash)
    {
        lock (_lock)
        {
            _c.Exec("UPDATE files SET hash=@h WHERE id=@id;", null, ("@h", hash), ("@id", fileId));
            // Upgrade copy / cross-volume links whose hashes match.
            _c.Exec("""
                UPDATE files SET confidence=3 WHERE id=@id AND linked_file_id IS NOT NULL
                  AND EXISTS (SELECT 1 FROM files o WHERE o.id=files.linked_file_id AND o.hash=@h);
                """, null, ("@id", fileId), ("@h", hash));
        }
    }

    public long? FindExistingFileId(long volumeId, string relPath)
    {
        lock (_lock)
        {
            var v = _c.Scalar("SELECT id FROM files WHERE volume_id=@v AND rel_path=@p AND state=0 ORDER BY id DESC LIMIT 1;", null, ("@v", volumeId), ("@p", relPath));
            return v is null ? null : Convert.ToInt64(v);
        }
    }

    public void SetSize(long volumeId, ulong frn, string? path, long size)
    {
        lock (_lock)
        {
            if (frn != 0)
                _c.Exec("UPDATE files SET size=@s WHERE volume_id=@v AND frn=@f;", null, ("@s", size), ("@v", volumeId), ("@f", Db.FrnToDb(frn)));
            else if (path is not null)
                _c.Exec("UPDATE files SET size=@s WHERE volume_id=@v AND rel_path=@p AND state=0;", null, ("@s", size), ("@v", volumeId), ("@p", path));
        }
    }
}
