using System.Text;
using FileTrace.Core;
using FileTrace.Core.Model;
using Microsoft.Data.Sqlite;

namespace FileTrace.Data;

public enum StateFilter { All = 0, Existing = 1, Missing = 2, InRecycleBin = 3, Deleted = 4 }

public sealed record SearchQuery
{
    public string? NameText { get; init; }
    public string? FolderText { get; init; }
    public string? Extension { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public long? MinSize { get; init; }
    public long? MaxSize { get; init; }
    public long? VolumeId { get; init; }
    public StateFilter State { get; init; }
    public bool IncludeDirectories { get; init; } = true;
    public int Offset { get; init; }
    public int Limit { get; init; } = 100;
}

public sealed record SearchPage(IReadOnlyList<TrackedFile> Items, int TotalCount, bool TotalCapped);

public sealed record EventQuery
{
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    public long? VolumeId { get; init; }
    public long? FileId { get; init; }
    public IReadOnlyCollection<FileEventKind>? Kinds { get; init; }
    public string? Text { get; init; }
    /// <summary>Volume relative folder. Requires <see cref="VolumeId"/>.</summary>
    public string? Folder { get; init; }
    public bool IncludeSubfolders { get; init; } = true;
    public int Offset { get; init; }
    public int Limit { get; init; } = 200;
    public bool Ascending { get; init; }
}

public sealed record OverviewStats(long TrackedFiles, long Events, long EventsLast24h, long DeletedLast30d, long Gaps, long ConnectedVolumes, long TrackedVolumes);

/// <summary>Read side of the database (used by the UI). Every call uses its own pooled connection.</summary>
public sealed class TraceQueries
{
    private readonly TraceDatabase _db;
    public const int CountCap = 10_000;

    public TraceQueries(TraceDatabase db) => _db = db;

    public TraceDatabase Database => _db;

    // ----------------------------------------------------------------- volumes

    private const string VolumeColumns = """
        id, volume_key, guid_path, serial, label, file_system, mount_point, drive_kind, total_size, free_space, is_connected,
        tracking_enabled, tracking_mode, status, status_detail, journal_id, next_usn, resume_usn, journal_first_usn,
        journal_max_size, journal_oldest_time, dirs_ready, first_seen, last_seen, last_event_time, history_imported
        """;

    internal static VolumeRecord? ReadVolume(SqliteConnection c, long id)
    {
        using var cmd = c.Cmd($"SELECT {VolumeColumns} FROM volumes WHERE id=@id;");
        cmd.P("@id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? MapVolume(r) : null;
    }

    private static VolumeRecord MapVolume(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        VolumeKey = r.GetString(1),
        GuidPath = r.GetStringOrNull(2),
        SerialNumber = unchecked((uint)r.GetInt64(3)),
        Label = r.GetString(4),
        FileSystem = r.GetString(5),
        MountPoint = r.GetStringOrNull(6),
        DriveKind = (DriveKind)r.GetInt32(7),
        TotalSize = r.GetInt64(8),
        FreeSpace = r.GetInt64(9),
        IsConnected = r.GetInt64(10) != 0,
        TrackingEnabled = r.GetInt64(11) != 0,
        TrackingMode = (TrackingMode)r.GetInt32(12),
        Status = (VolumeStatus)r.GetInt32(13),
        StatusDetail = r.GetStringOrNull(14),
        JournalId = r.IsDBNull(15) ? null : Db.FrnFromDb(r.GetInt64(15)),
        NextUsn = r.GetLongOrNull(16),
        ResumeUsn = r.GetLongOrNull(17),
        JournalFirstUsn = r.GetLongOrNull(18),
        JournalMaxSize = r.GetLongOrNull(19),
        JournalOldestTime = r.IsDBNull(20) ? null : Db.FromMs(r.GetInt64(20)),
        DirsReady = r.GetInt64(21) != 0,
        FirstSeen = Db.FromMs(r.GetInt64(22)),
        LastSeen = Db.FromMs(r.GetInt64(23)),
        LastEventTime = r.IsDBNull(24) ? null : Db.FromMs(r.GetInt64(24)),
        HistoryImported = r.GetInt64(25) != 0,
    };

    public List<VolumeRecord> GetVolumes()
    {
        using var c = _db.OpenConnection();
        using var cmd = c.Cmd($"SELECT {VolumeColumns} FROM volumes ORDER BY is_connected DESC, mount_point IS NULL, mount_point, label;");
        using var r = cmd.ExecuteReader();
        var list = new List<VolumeRecord>();
        while (r.Read()) list.Add(MapVolume(r));
        return list;
    }

    // ----------------------------------------------------------------- files

    private const string FileColumns = "f.id, f.volume_id, f.frn, f.is_dir, f.name, f.ext, f.rel_path, f.size, f.first_seen, f.last_seen, f.state, f.deleted_at, f.recycle_path, f.hash, f.confidence, f.linked_file_id, f.link_kind";

    private static TrackedFile MapFile(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        VolumeId = r.GetInt64(1),
        FileRef = r.IsDBNull(2) ? null : Db.FrnFromDb(r.GetInt64(2)),
        IsDirectory = r.GetInt64(3) != 0,
        Name = r.GetString(4),
        Extension = r.GetString(5),
        RelativePath = r.GetString(6),
        Size = r.GetLongOrNull(7),
        FirstSeen = Db.FromMs(r.GetInt64(8)),
        LastSeen = Db.FromMs(r.GetInt64(9)),
        State = (FileState)r.GetInt32(10),
        DeletedAt = r.IsDBNull(11) ? null : Db.FromMs(r.GetInt64(11)),
        RecyclePath = r.GetStringOrNull(12),
        Hash = r.GetStringOrNull(13),
        Confidence = (Confidence)r.GetInt32(14),
        LinkedFileId = r.GetLongOrNull(15),
        LinkKind = (LinkKind)r.GetInt32(16),
    };

    public TrackedFile? GetFile(long id)
    {
        using var c = _db.OpenConnection();
        using var cmd = c.Cmd($"SELECT {FileColumns} FROM files f WHERE f.id=@id;");
        cmd.P("@id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? MapFile(r) : null;
    }

    /// <summary>Finds the tracked record of a folder by its volume relative path.</summary>
    public TrackedFile? FindByPath(long volumeId, string relPath)
    {
        using var c = _db.OpenConnection();
        using var cmd = c.Cmd($"SELECT {FileColumns} FROM files f WHERE f.volume_id=@v AND f.rel_path=@p ORDER BY f.state=0 DESC, f.last_seen DESC LIMIT 1;");
        cmd.P("@v", volumeId).P("@p", relPath);
        using var r = cmd.ExecuteReader();
        return r.Read() ? MapFile(r) : null;
    }

    /// <summary>Items that were at <paramref name="relPath"/> at any time (current or former location).</summary>
    public List<TrackedFile> FindByHistoricalPath(long volumeId, string relPath, bool directoriesOnly)
    {
        using var c = _db.OpenConnection();
        using var cmd = c.Cmd($"SELECT {FileColumns} FROM files f WHERE f.volume_id=@v AND f.id IN (SELECT file_id FROM names WHERE rel_path=@p) {(directoriesOnly ? "AND f.is_dir=1" : "")} ORDER BY f.last_seen DESC LIMIT 20;");
        cmd.P("@v", volumeId).P("@p", relPath);
        using var r = cmd.ExecuteReader();
        var list = new List<TrackedFile>();
        while (r.Read()) list.Add(MapFile(r));
        return list;
    }

    /// <summary>"Dosyamı Bul" search.</summary>
    public SearchPage Search(SearchQuery q)
    {
        using var c = _db.OpenConnection();
        var where = new StringBuilder("1=1");
        var ps = new List<(string, object?)>();

        var (folderRoot, folderRel) = PathUtil.SplitRoot(q.FolderText);
        var volumeId = q.VolumeId;
        if (volumeId is null && folderRoot is not null)
        {
            var v = c.Scalar("SELECT id FROM volumes WHERE mount_point=@m;", null, ("@m", folderRoot));
            if (v is not null) volumeId = Convert.ToInt64(v);
        }

        var name = (q.NameText ?? string.Empty).Trim().Trim('"');
        var folder = folderRel.Trim().Trim('"');
        var nameSub = new List<string>();
        var ftsTerms = new List<string>();
        if (name.Length >= 3) ftsTerms.Add($"name : {FtsQuote(name)}");
        else if (name.Length > 0) { nameSub.Add("n.name LIKE @nlike ESCAPE '\\'"); ps.Add(("@nlike", "%" + LikeEscape(name) + "%")); }
        if (folder.Length >= 3) ftsTerms.Add($"rel_path : {FtsQuote(folder)}");
        else if (folder.Length > 0) { nameSub.Add("n.rel_path LIKE @flike ESCAPE '\\'"); ps.Add(("@flike", "%" + LikeEscape(folder) + "%")); }

        if (ftsTerms.Count > 0 || nameSub.Count > 0)
        {
            var sub = new StringBuilder("SELECT n.file_id FROM names n");
            var conds = new List<string>(nameSub);
            if (ftsTerms.Count > 0)
            {
                sub.Append(" JOIN names_fts ON names_fts.rowid = n.id");
                conds.Add("names_fts MATCH @fts");
                ps.Add(("@fts", string.Join(" AND ", ftsTerms)));
            }
            sub.Append(" WHERE ").Append(string.Join(" AND ", conds));
            where.Append(" AND f.id IN (").Append(sub).Append(')');
        }

        if (!string.IsNullOrWhiteSpace(q.Extension))
        {
            where.Append(" AND f.ext=@ext");
            ps.Add(("@ext", q.Extension.Trim().TrimStart('*').TrimStart('.').ToLowerInvariant()));
        }
        if (q.From is not null) { where.Append(" AND f.last_seen>=@from"); ps.Add(("@from", Db.ToMs(q.From.Value))); }
        if (q.To is not null) { where.Append(" AND f.first_seen<=@to"); ps.Add(("@to", Db.ToMs(q.To.Value))); }
        if (q.MinSize is not null) { where.Append(" AND f.size>=@mins"); ps.Add(("@mins", q.MinSize)); }
        if (q.MaxSize is not null) { where.Append(" AND f.size<=@maxs"); ps.Add(("@maxs", q.MaxSize)); }
        if (volumeId is not null) { where.Append(" AND f.volume_id=@vol"); ps.Add(("@vol", volumeId)); }
        if (!q.IncludeDirectories) where.Append(" AND f.is_dir=0");
        where.Append(q.State switch
        {
            StateFilter.Existing => " AND f.state=0",
            StateFilter.Missing => " AND f.state<>0",
            StateFilter.InRecycleBin => " AND f.state=1",
            StateFilter.Deleted => " AND f.state IN (2,4)",
            _ => "",
        });

        var exactName = name.Length > 0 ? name : null;
        var items = new List<TrackedFile>();
        using (var cmd = c.Cmd($"""
            SELECT {FileColumns} FROM files f WHERE {where}
            ORDER BY (f.name = @exact) DESC, f.last_seen DESC, f.id DESC LIMIT @lim OFFSET @off;
            """))
        {
            foreach (var (n, v) in ps) cmd.P(n, v);
            cmd.P("@exact", exactName).P("@lim", Math.Clamp(q.Limit, 1, 1000)).P("@off", Math.Max(0, q.Offset));
            using var r = cmd.ExecuteReader();
            while (r.Read()) items.Add(MapFile(r));
        }
        int total;
        using (var cmd = c.Cmd($"SELECT count(*) FROM (SELECT 1 FROM files f WHERE {where} LIMIT {CountCap + 1});"))
        {
            foreach (var (n, v) in ps) cmd.P(n, v);
            total = Convert.ToInt32(cmd.ExecuteScalar());
        }
        return new SearchPage(items, Math.Min(total, CountCap), total > CountCap);
    }

    private static string FtsQuote(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
    private static string LikeEscape(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    public List<NameHistoryEntry> GetNameHistory(long fileId)
    {
        using var c = _db.OpenConnection();
        using var cmd = c.Cmd("SELECT id, file_id, name, rel_path, from_time, to_time FROM names WHERE file_id=@f ORDER BY from_time, id;");
        cmd.P("@f", fileId);
        using var r = cmd.ExecuteReader();
        var list = new List<NameHistoryEntry>();
        while (r.Read())
            list.Add(new NameHistoryEntry
            {
                Id = r.GetInt64(0), FileId = r.GetInt64(1), Name = r.GetString(2), RelativePath = r.GetString(3),
                From = Db.FromMs(r.GetInt64(4)), To = r.IsDBNull(5) ? null : Db.FromMs(r.GetInt64(5)),
            });
        return list;
    }

    // ----------------------------------------------------------------- events

    private const string EventColumns = "e.id, e.file_id, e.volume_id, e.time, e.kind, e.old_path, e.new_path, e.size, e.usn, e.source, e.confidence, e.detail, e.is_dir";

    private static FileEventRecord MapEvent(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        FileId = r.GetLongOrNull(1),
        VolumeId = r.GetLongOrNull(2),
        Time = Db.FromMs(r.GetInt64(3)),
        Kind = (FileEventKind)r.GetInt32(4),
        OldPath = r.GetStringOrNull(5),
        NewPath = r.GetStringOrNull(6),
        Size = r.GetLongOrNull(7),
        Usn = r.GetInt64(8),
        Source = (EventSource)r.GetInt32(9),
        Confidence = (Confidence)r.GetInt32(10),
        Detail = r.GetStringOrNull(11),
        IsDirectory = r.GetInt64(12) != 0,
    };

    public List<FileEventRecord> GetEvents(EventQuery q)
    {
        using var c = _db.OpenConnection();
        var where = new StringBuilder("1=1");
        var ps = new List<(string, object?)>();
        if (q.FileId is not null) { where.Append(" AND e.file_id=@fid"); ps.Add(("@fid", q.FileId)); }
        if (q.VolumeId is not null) { where.Append(" AND e.volume_id=@vol"); ps.Add(("@vol", q.VolumeId)); }
        if (q.From is not null) { where.Append(" AND e.time>=@from"); ps.Add(("@from", Db.ToMs(q.From.Value))); }
        if (q.To is not null) { where.Append(" AND e.time<=@to"); ps.Add(("@to", Db.ToMs(q.To.Value))); }
        if (q.Kinds is { Count: > 0 })
            where.Append(" AND e.kind IN (").Append(string.Join(',', q.Kinds.Select(k => (int)k))).Append(')');
        if (!string.IsNullOrWhiteSpace(q.Text))
        {
            where.Append(" AND (e.new_path LIKE @txt ESCAPE '\\' OR e.old_path LIKE @txt ESCAPE '\\')");
            ps.Add(("@txt", "%" + LikeEscape(q.Text.Trim()) + "%"));
        }
        if (q.Folder is not null)
        {
            var folder = PathUtil.Normalize(q.Folder).TrimStart('\\');
            var (lo, hi) = PathUtil.PrefixRange(folder);
            if (q.IncludeSubfolders)
            {
                where.Append(" AND (e.new_path=@fold OR e.old_path=@fold OR (e.new_path>=@lo AND e.new_path<@hi) OR (e.old_path>=@lo AND e.old_path<@hi))");
            }
            else
            {
                // Direct children: path under folder without further separator.
                where.Append(" AND (e.new_path=@fold OR e.old_path=@fold OR (e.new_path>=@lo AND e.new_path<@hi AND instr(substr(e.new_path, length(@lo)+1), '\\')=0) OR (e.old_path>=@lo AND e.old_path<@hi AND instr(substr(e.old_path, length(@lo)+1), '\\')=0))");
            }
            ps.Add(("@fold", folder)); ps.Add(("@lo", lo)); ps.Add(("@hi", hi));
        }
        using var cmd = c.Cmd($"SELECT {EventColumns} FROM events e WHERE {where} ORDER BY e.time {(q.Ascending ? "ASC" : "DESC")}, e.id {(q.Ascending ? "ASC" : "DESC")} LIMIT @lim OFFSET @off;");
        foreach (var (n, v) in ps) cmd.P(n, v);
        cmd.P("@lim", Math.Clamp(q.Limit, 1, 5000)).P("@off", Math.Max(0, q.Offset));
        using var r = cmd.ExecuteReader();
        var list = new List<FileEventRecord>();
        while (r.Read()) list.Add(MapEvent(r));
        return list;
    }

    public List<TrackingGap> GetGaps(long? volumeId = null, int limit = 200)
    {
        using var c = _db.OpenConnection();
        using var cmd = c.Cmd($"SELECT id, volume_id, start_time, end_time, reason, detail FROM gaps {(volumeId is null ? "" : "WHERE volume_id=@v")} ORDER BY start_time DESC LIMIT @l;");
        if (volumeId is not null) cmd.P("@v", volumeId);
        cmd.P("@l", limit);
        using var r = cmd.ExecuteReader();
        var list = new List<TrackingGap>();
        while (r.Read())
            list.Add(new TrackingGap
            {
                Id = r.GetInt64(0), VolumeId = r.GetLongOrNull(1), Start = Db.FromMs(r.GetInt64(2)), End = Db.FromMs(r.GetInt64(3)),
                Reason = r.GetString(4), Detail = r.GetStringOrNull(5),
            });
        return list;
    }

    /// <summary>Gaps overlapping the lifetime of a file (shown as a warning in the detail view).</summary>
    public List<TrackingGap> GetGapsBetween(long volumeId, DateTime from, DateTime to)
    {
        using var c = _db.OpenConnection();
        using var cmd = c.Cmd("SELECT id, volume_id, start_time, end_time, reason, detail FROM gaps WHERE (volume_id=@v OR volume_id IS NULL) AND end_time>=@a AND start_time<=@b ORDER BY start_time;");
        cmd.P("@v", volumeId).P("@a", Db.ToMs(from)).P("@b", Db.ToMs(to));
        using var r = cmd.ExecuteReader();
        var list = new List<TrackingGap>();
        while (r.Read())
            list.Add(new TrackingGap { Id = r.GetInt64(0), VolumeId = r.GetLongOrNull(1), Start = Db.FromMs(r.GetInt64(2)), End = Db.FromMs(r.GetInt64(3)), Reason = r.GetString(4), Detail = r.GetStringOrNull(5) });
        return list;
    }

    public List<TrackedFile> GetDeletedFiles(int offset, int limit, string? text = null, bool onlyRecycleBin = false)
    {
        using var c = _db.OpenConnection();
        var filter = onlyRecycleBin ? "f.state=1" : "f.state IN (1,2,4)";
        var textFilter = string.IsNullOrWhiteSpace(text) ? "" : " AND (f.name LIKE @t ESCAPE '\\' OR f.rel_path LIKE @t ESCAPE '\\')";
        using var cmd = c.Cmd($"SELECT {FileColumns} FROM files f WHERE {filter}{textFilter} ORDER BY f.deleted_at DESC, f.id DESC LIMIT @l OFFSET @o;");
        if (textFilter.Length > 0) cmd.P("@t", "%" + LikeEscape(text!.Trim()) + "%");
        cmd.P("@l", limit).P("@o", offset);
        using var r = cmd.ExecuteReader();
        var list = new List<TrackedFile>();
        while (r.Read()) list.Add(MapFile(r));
        return list;
    }

    public OverviewStats GetOverview()
    {
        using var c = _db.OpenConnection();
        var now = DateTime.UtcNow;
        long L(string sql, params (string, object?)[] ps) => Convert.ToInt64(c.Scalar(sql, null, ps) ?? 0L);
        return new OverviewStats(
            TrackedFiles: L("SELECT count(*) FROM files;"),
            Events: L("SELECT count(*) FROM events;"),
            EventsLast24h: L("SELECT count(*) FROM events WHERE time>=@t AND kind<20;", ("@t", Db.ToMs(now.AddDays(-1)))),
            DeletedLast30d: L("SELECT count(*) FROM files WHERE state IN (1,2) AND deleted_at>=@t;", ("@t", Db.ToMs(now.AddDays(-30)))),
            Gaps: L("SELECT count(*) FROM gaps WHERE end_time>=@t;", ("@t", Db.ToMs(now.AddDays(-30)))),
            ConnectedVolumes: L("SELECT count(*) FROM volumes WHERE is_connected=1;"),
            TrackedVolumes: L("SELECT count(*) FROM volumes WHERE is_connected=1 AND tracking_enabled=1 AND status IN (1,2);"));
    }

    public string? GetMeta(string key)
    {
        using var c = _db.OpenConnection();
        return c.Scalar("SELECT value FROM meta WHERE key=@k;", null, ("@k", key)) as string;
    }

    public (string Kind, string? Result, bool Done)? GetCommand(long id)
    {
        using var c = _db.OpenConnection();
        using var cmd = c.Cmd("SELECT kind, result, done FROM commands WHERE id=@id;");
        cmd.P("@id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return (r.GetString(0), r.GetStringOrNull(1), r.GetInt64(2) == 2);
    }
}
