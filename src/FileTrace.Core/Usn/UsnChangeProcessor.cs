using FileTrace.Core.Model;

namespace FileTrace.Core.Usn;

/// <summary>
/// Converts a stream of raw USN records into normalized <see cref="FileChange"/>s.
/// <para>
/// NTFS writes several records per operation and accumulates reason flags until the handle is closed.
/// This processor keeps an "open session" per file reference and emits changes when the CLOSE record arrives.
/// Renames are detected by comparing the (parent, name) of consecutive records which pairs
/// RENAME_OLD_NAME / RENAME_NEW_NAME records reliably, even for several renames within one session.
/// Temporary files that are created and deleted within one session are dropped.
/// </para>
/// </summary>
public sealed class UsnChangeProcessor
{
    private readonly Dictionary<ulong, Session> _sessions = new();

    public UsnChangeProcessor(long volumeId, DirectoryMap dirs, string? mountPoint = null, PathFilter? filter = null,
        EventSource source = EventSource.UsnJournal, Confidence confidence = Confidence.High)
    {
        VolumeId = volumeId;
        Directories = dirs;
        MountPoint = mountPoint;
        Filter = filter ?? PathFilter.Empty;
        Source = source;
        BaseConfidence = confidence;
    }

    public long VolumeId { get; }
    public DirectoryMap Directories { get; }
    public string? MountPoint { get; set; }
    public PathFilter Filter { get; set; }
    public EventSource Source { get; set; }
    public Confidence BaseConfidence { get; set; }

    /// <summary>Changes whose closing record has a USN lower than this are not emitted (replay after restart).</summary>
    public long SuppressBeforeUsn { get; set; } = long.MinValue;

    public int OpenSessionCount => _sessions.Count;

    private sealed class Session
    {
        public long FirstUsn;
        public DateTime Start;
        public bool IsDirectory;
        public bool Created;
        public ulong CurParent;
        public string CurName = "";
        public string CurPath = "";
        public bool PathComplete;
        public string OriginalPath = "";
        public readonly List<FileChange> Renames = new();
    }

    public IReadOnlyList<FileChange> Process(UsnRecord r)
    {
        var output = new List<FileChange>();
        Process(r, output);
        return output;
    }

    public void Process(UsnRecord r, List<FileChange> output)
    {
        if (string.IsNullOrEmpty(r.Name) || r.FileRef == Directories.RootRef) return;

        var isDir = r.IsDirectory;
        var complete = Directories.TryResolveChild(r.ParentRef, r.Name, out var path);

        if (!_sessions.TryGetValue(r.FileRef, out var s))
        {
            s = new Session
            {
                FirstUsn = r.Usn,
                Start = r.TimeUtc,
                IsDirectory = isDir,
                Created = r.Has(UsnReason.FileCreate),
                CurParent = r.ParentRef,
                CurName = r.Name,
                CurPath = path,
                PathComplete = complete,
                OriginalPath = path,
            };
            // We may have missed the RENAME_OLD_NAME record (e.g. cursor started in between). For directories
            // the map still knows the previous location.
            if (isDir && r.Has(UsnReason.RenameNewName) && !s.Created &&
                Directories.TryGet(r.FileRef, out var known) &&
                (known.ParentRef != r.ParentRef || known.Name != r.Name))
            {
                s.CurParent = known.ParentRef;
                s.CurName = known.Name;
                s.PathComplete = Directories.TryResolveChild(known.ParentRef, known.Name, out var knownPath);
                s.CurPath = knownPath;
                s.OriginalPath = knownPath;
            }
            _sessions[r.FileRef] = s;
            if (s.Created && isDir) Directories.Set(r.FileRef, r.ParentRef, r.Name);
        }
        else if (r.Has(UsnReason.FileCreate) && !s.Created)
        {
            s.Created = true;
            if (isDir) Directories.Set(r.FileRef, r.ParentRef, r.Name);
        }

        if ((r.ParentRef != s.CurParent || r.Name != s.CurName) && r.Has(UsnReason.RenameNewName))
        {
            var kind = r.ParentRef == s.CurParent ? FileEventKind.Renamed
                : string.Equals(r.Name, s.CurName, StringComparison.Ordinal) ? FileEventKind.Moved
                : FileEventKind.RenamedAndMoved;
            s.Renames.Add(new FileChange
            {
                VolumeId = VolumeId,
                FileRef = r.FileRef,
                ParentRef = r.ParentRef,
                IsDirectory = isDir,
                Kind = kind,
                TimeUtc = r.TimeUtc,
                OldPath = s.CurPath,
                NewPath = path,
                Usn = r.Usn,
                Source = Source,
                Confidence = (s.PathComplete && complete) ? BaseConfidence : Confidence.Low,
            });
            if (isDir) Directories.Set(r.FileRef, r.ParentRef, r.Name);
            s.CurParent = r.ParentRef;
            s.CurName = r.Name;
            s.CurPath = path;
            s.PathComplete = complete;
        }
        else if (isDir && !Directories.Contains(r.FileRef) && !r.Has(UsnReason.FileDelete))
        {
            // Directory that existed before tracking started but was missing from the map.
            Directories.Set(r.FileRef, r.ParentRef, r.Name);
        }

        if (r.Has(UsnReason.Close))
        {
            _sessions.Remove(r.FileRef);
            var produced = Finalize(s, r, path, complete);
            if (r.Usn >= SuppressBeforeUsn)
                foreach (var c in produced)
                {
                    var classified = Classify(c);
                    if (classified is not null) output.Add(classified);
                }
        }
    }

    private List<FileChange> Finalize(Session s, UsnRecord r, string path, bool complete)
    {
        var list = new List<FileChange>(2);
        var created = s.Created || r.Has(UsnReason.FileCreate);
        var deleted = r.Has(UsnReason.FileDelete);
        var confidence = complete ? BaseConfidence : Confidence.Low;

        if (created && deleted)
        {
            if (s.IsDirectory) Directories.Remove(r.FileRef);
            return list; // transient item, nothing worth recording
        }

        FileChange Make(FileEventKind kind, string? oldPath, string? newPath, string? detail = null) => new()
        {
            VolumeId = VolumeId,
            FileRef = r.FileRef,
            ParentRef = r.ParentRef,
            IsDirectory = s.IsDirectory,
            Kind = kind,
            TimeUtc = r.TimeUtc,
            OldPath = oldPath,
            NewPath = newPath,
            Usn = r.Usn,
            Source = Source,
            Confidence = confidence,
            Detail = detail,
        };

        if (created)
        {
            string? detail = null;
            if (!string.Equals(s.OriginalPath, path, StringComparison.Ordinal) && s.Renames.Count > 0)
                detail = "initial:" + s.OriginalPath;
            list.Add(Make(FileEventKind.Created, null, path, detail));
        }
        else
        {
            list.AddRange(s.Renames);
        }

        if (!created && !deleted && r.Has(UsnReason.AnyDataChange) && !s.IsDirectory)
            list.Add(Make(FileEventKind.Modified, null, path));

        if (deleted)
        {
            list.Add(Make(FileEventKind.Deleted, path, null));
            if (s.IsDirectory) Directories.Remove(r.FileRef);
        }
        return list;
    }

    /// <summary>Applies recycle bin semantics and exclusion filters. Returns null when the change is dropped.</summary>
    public FileChange? Classify(FileChange c)
    {
        var oldIn = PathUtil.IsInRecycleBin(c.OldPath);
        var newIn = PathUtil.IsInRecycleBin(c.NewPath);
        switch (c.Kind)
        {
            case FileEventKind.Renamed or FileEventKind.Moved or FileEventKind.RenamedAndMoved:
                if (oldIn && newIn) return null;
                if (!oldIn && newIn)
                {
                    if (Filter.IsExcluded(MountPoint, c.OldPath, c.IsDirectory)) return null;
                    return c with { Kind = FileEventKind.Recycled };
                }
                if (oldIn && !newIn)
                {
                    if (Filter.IsExcluded(MountPoint, c.NewPath, c.IsDirectory)) return null;
                    return c with { Kind = FileEventKind.Restored };
                }
                if (Filter.IsExcluded(MountPoint, c.OldPath, c.IsDirectory) &&
                    Filter.IsExcluded(MountPoint, c.NewPath, c.IsDirectory)) return null;
                return c;
            case FileEventKind.Deleted:
                if (oldIn)
                {
                    // Only top-level recycle bin items: $Recycle.Bin\<SID>\$Rxxxx
                    var parts = c.OldPath!.Split(PathUtil.Separator);
                    if (parts.Length != 3 || !parts[2].StartsWith("$R", StringComparison.Ordinal)) return null;
                    return c with { Detail = "recyclebin-emptied" };
                }
                return Filter.IsExcluded(MountPoint, c.OldPath, c.IsDirectory) ? null : c;
            default:
                if (newIn || oldIn) return null;
                return Filter.IsExcluded(MountPoint, c.CurrentPath, c.IsDirectory) ? null : c;
        }
    }

    /// <summary>Emits buffered renames of sessions that never received a CLOSE record (used at shutdown).</summary>
    public List<FileChange> FlushOpenSessions()
    {
        var list = new List<FileChange>();
        foreach (var s in _sessions.Values)
            foreach (var c in s.Renames)
            {
                var classified = Classify(c);
                if (classified is not null) list.Add(classified);
            }
        _sessions.Clear();
        return list;
    }

    /// <summary>
    /// Lowest first-USN of sessions that are still open and started after <paramref name="notBefore"/>.
    /// Used to compute a safe resume point so that sessions spanning a restart are not lost.
    /// </summary>
    public long? OldestOpenSessionUsn(DateTime notBefore)
    {
        long? min = null;
        foreach (var s in _sessions.Values)
            if (s.Start >= notBefore && (min is null || s.FirstUsn < min)) min = s.FirstUsn;
        return min;
    }

    public void DropSessionsOlderThan(DateTime cutoff)
    {
        foreach (var key in _sessions.Where(kv => kv.Value.Start < cutoff && kv.Value.Renames.Count == 0).Select(kv => kv.Key).ToList())
            _sessions.Remove(key);
    }
}
