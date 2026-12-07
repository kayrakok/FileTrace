namespace FileTrace.Core.Usn;

/// <summary>
/// In-memory map of directory file reference numbers to (parent, name). Used to reconstruct full paths
/// from USN records which only carry the parent reference. Tracks changes so they can be persisted.
/// </summary>
public sealed class DirectoryMap
{
    private readonly Dictionary<ulong, DirEntry> _dirs;
    private readonly Dictionary<ulong, string> _pathCache = new();
    private readonly HashSet<ulong> _dirtyUpserts = new();
    private readonly HashSet<ulong> _dirtyDeletes = new();

    public readonly record struct DirEntry(ulong ParentRef, string Name);

    public DirectoryMap(ulong rootRef, int capacity = 0)
    {
        RootRef = rootRef;
        _dirs = new Dictionary<ulong, DirEntry>(capacity);
    }

    public ulong RootRef { get; }
    public int Count => _dirs.Count;

    public bool Contains(ulong frn) => frn == RootRef || _dirs.ContainsKey(frn);

    public bool TryGet(ulong frn, out DirEntry entry) => _dirs.TryGetValue(frn, out entry);

    /// <summary>Adds or updates a directory. Returns true if the entry changed.</summary>
    public bool Set(ulong frn, ulong parentRef, string name, bool trackDirty = true)
    {
        if (frn == RootRef) return false;
        if (_dirs.TryGetValue(frn, out var existing) && existing.ParentRef == parentRef && existing.Name == name)
            return false;
        var renamed = _dirs.ContainsKey(frn);
        _dirs[frn] = new DirEntry(parentRef, name);
        if (renamed) _pathCache.Clear(); else _pathCache.Remove(frn);
        if (trackDirty) { _dirtyUpserts.Add(frn); _dirtyDeletes.Remove(frn); }
        return true;
    }

    public bool Remove(ulong frn, bool trackDirty = true)
    {
        if (!_dirs.Remove(frn)) return false;
        _pathCache.Clear();
        if (trackDirty) { _dirtyDeletes.Add(frn); _dirtyUpserts.Remove(frn); }
        return true;
    }

    /// <summary>
    /// Resolves the volume relative path of a directory reference. Returns false when the chain is broken
    /// (unknown parent); in that case <paramref name="path"/> contains the resolvable tail prefixed by "?".
    /// </summary>
    public bool TryResolve(ulong frn, out string path)
    {
        if (frn == RootRef) { path = string.Empty; return true; }
        if (_pathCache.TryGetValue(frn, out var cached)) { path = cached; return true; }

        var parts = new List<string>(16);
        var current = frn;
        var guard = 0;
        while (current != RootRef)
        {
            if (++guard > 1024 || !_dirs.TryGetValue(current, out var e))
            {
                parts.Reverse();
                path = "?" + (parts.Count > 0 ? PathUtil.Separator + string.Join(PathUtil.Separator, parts) : string.Empty);
                return false;
            }
            parts.Add(e.Name);
            current = e.ParentRef;
        }
        parts.Reverse();
        path = string.Join(PathUtil.Separator, parts);
        if (_pathCache.Count > 200_000) _pathCache.Clear();
        _pathCache[frn] = path;
        return true;
    }

    /// <summary>Resolves "parent\name" for a child of <paramref name="parentRef"/>.</summary>
    public bool TryResolveChild(ulong parentRef, string name, out string path)
    {
        var ok = TryResolve(parentRef, out var parentPath);
        path = PathUtil.Combine(parentPath, name);
        return ok;
    }

    public IEnumerable<KeyValuePair<ulong, DirEntry>> Entries => _dirs;

    /// <summary>Returns and clears pending changes for persistence.</summary>
    public (List<(ulong Frn, DirEntry Entry)> Upserts, List<ulong> Deletes) TakeChanges()
    {
        var ups = new List<(ulong, DirEntry)>(_dirtyUpserts.Count);
        foreach (var f in _dirtyUpserts)
            if (_dirs.TryGetValue(f, out var e)) ups.Add((f, e));
        var dels = _dirtyDeletes.ToList();
        _dirtyUpserts.Clear();
        _dirtyDeletes.Clear();
        return (ups, dels);
    }

    public bool HasChanges => _dirtyUpserts.Count > 0 || _dirtyDeletes.Count > 0;

    public void ClearDirty() { _dirtyUpserts.Clear(); _dirtyDeletes.Clear(); }

    public DirectoryMap Clone()
    {
        var c = new DirectoryMap(RootRef, _dirs.Count);
        foreach (var kv in _dirs) c._dirs[kv.Key] = kv.Value;
        return c;
    }
}
