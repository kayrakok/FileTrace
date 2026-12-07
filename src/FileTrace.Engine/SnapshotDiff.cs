using FileTrace.Core;
using FileTrace.Core.Model;

namespace FileTrace.Engine;

/// <summary>
/// Compares two directory snapshots of a volume without a change journal (FAT32/exFAT) to detect what changed
/// while the volume was not observed. Renames/moves can only be inferred (same name+size+mtime) → Medium confidence.
/// </summary>
public static class SnapshotDiff
{
    public static List<FileChange> Compare(long volumeId,
        IReadOnlyDictionary<string, (long Size, long MTime, bool IsDir)> before,
        IReadOnlyDictionary<string, (long Size, long MTime, bool IsDir)> after,
        DateTime time)
    {
        var removed = before.Where(kv => !after.ContainsKey(kv.Key)).ToList();
        var added = after.Where(kv => !before.ContainsKey(kv.Key)).ToList();
        var changes = new List<FileChange>();

        // Match removed+added files with identical size and modification time → moved/renamed.
        var addedFiles = added.Where(a => !a.Value.IsDir)
            .GroupBy(a => (a.Value.Size, a.Value.MTime))
            .ToDictionary(g => g.Key, g => g.ToList());
        var matchedAdded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var matchedRemoved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in removed.Where(r => !r.Value.IsDir))
        {
            if (!addedFiles.TryGetValue((r.Value.Size, r.Value.MTime), out var candidates)) continue;
            var name = PathUtil.GetName(r.Key);
            // Prefer a candidate with the same name (move), otherwise same folder (rename) if unique.
            var pick = candidates.FirstOrDefault(c => !matchedAdded.Contains(c.Key) && PathUtil.GetName(c.Key).Equals(name, PathUtil.Comparison));
            if (pick.Key is null)
            {
                var sameFolder = candidates.Where(c => !matchedAdded.Contains(c.Key) && PathUtil.GetParent(c.Key).Equals(PathUtil.GetParent(r.Key), PathUtil.Comparison)).ToList();
                if (sameFolder.Count == 1) pick = sameFolder[0];
            }
            if (pick.Key is null) continue;
            matchedAdded.Add(pick.Key);
            matchedRemoved.Add(r.Key);
            var sameParent = PathUtil.GetParent(pick.Key).Equals(PathUtil.GetParent(r.Key), PathUtil.Comparison);
            var sameName = PathUtil.GetName(pick.Key).Equals(name, StringComparison.Ordinal);
            changes.Add(new FileChange
            {
                VolumeId = volumeId,
                Kind = sameParent ? FileEventKind.Renamed : sameName ? FileEventKind.Moved : FileEventKind.RenamedAndMoved,
                OldPath = r.Key,
                NewPath = pick.Key,
                Size = r.Value.Size,
                TimeUtc = time,
                Source = EventSource.Snapshot,
                Confidence = Confidence.Medium,
            });
        }

        foreach (var r in removed.Where(r => !matchedRemoved.Contains(r.Key)).OrderByDescending(r => r.Key.Length))
            changes.Add(new FileChange
            {
                VolumeId = volumeId, Kind = FileEventKind.Deleted, OldPath = r.Key, IsDirectory = r.Value.IsDir,
                Size = r.Value.IsDir ? null : r.Value.Size, TimeUtc = time, Source = EventSource.Snapshot, Confidence = Confidence.Medium,
            });
        foreach (var a in added.Where(a => !matchedAdded.Contains(a.Key)).OrderBy(a => a.Key.Length))
            changes.Add(new FileChange
            {
                VolumeId = volumeId, Kind = FileEventKind.Created, NewPath = a.Key, IsDirectory = a.Value.IsDir,
                Size = a.Value.IsDir ? null : a.Value.Size, TimeUtc = DateTime.FromFileTimeUtc(Math.Max(0, a.Value.MTime)) is var mt && mt > DateTime.UnixEpoch ? mt : time,
                Source = EventSource.Snapshot, Confidence = Confidence.Medium,
            });
        foreach (var (path, now) in after)
        {
            if (now.IsDir || !before.TryGetValue(path, out var old)) continue;
            if (old.Size != now.Size || old.MTime != now.MTime)
                changes.Add(new FileChange
                {
                    VolumeId = volumeId, Kind = FileEventKind.Modified, NewPath = path, Size = now.Size,
                    TimeUtc = DateTime.FromFileTimeUtc(Math.Max(0, now.MTime)) is var mt && mt > DateTime.UnixEpoch ? mt : time,
                    Source = EventSource.Snapshot, Confidence = Confidence.Medium,
                });
        }
        return changes;
    }
}
