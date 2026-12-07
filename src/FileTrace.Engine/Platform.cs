using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Core.Usn;

namespace FileTrace.Engine;

public readonly record struct FileStat(long Size, DateTime ModifiedUtc, bool IsDirectory, ulong FileId);

public readonly record struct TreeEntry(string RelativePath, long Size, DateTime ModifiedUtc, bool IsDirectory);

/// <summary>Access to an NTFS change journal of one volume.</summary>
public interface IUsnVolume : IDisposable
{
    ulong RootRef { get; }
    /// <summary>Returns null when no journal is active on the volume.</summary>
    UsnJournalData? Query();
    UsnJournalData Create(ulong maximumSize, ulong allocationDelta);
    /// <summary>Reads records starting at <paramref name="startUsn"/>. With <paramref name="wait"/> the call blocks until data arrives or <see cref="CancelPendingRead"/>.</summary>
    UsnReadResult Read(long startUsn, ulong journalId, bool wait);
    /// <summary>Enumerates the MFT (FSCTL_ENUM_USN_DATA). Used to build the directory map.</summary>
    IEnumerable<MftEntry> EnumerateMft(bool directoriesOnly, CancellationToken ct);
    void CancelPendingRead();
}

/// <summary>Platform services required by the engine (implemented for Windows, faked in tests).</summary>
public interface IPlatform
{
    bool IsElevated { get; }
    IReadOnlyList<VolumeInfo> GetVolumes();
    /// <summary>Raises <paramref name="onChanged"/> when volumes arrive or disappear. Returns null if unsupported.</summary>
    IDisposable? SubscribeVolumeChanges(Action onChanged);
    IUsnVolume OpenUsnVolume(VolumeInfo volume);
    /// <summary>
    /// Registers for "query remove" of the device so that handles can be released before the user ejects the drive.
    /// </summary>
    IDisposable? RegisterRemovalNotification(VolumeInfo volume, Action onQueryRemove, Action onRemoveFailed, Action onRemoved);
    FileStat? Stat(string fullPath);
    IEnumerable<TreeEntry> EnumerateTree(string root, PathFilter filter, CancellationToken ct);
}

/// <summary>Cross-platform defaults based on System.IO.</summary>
public abstract class PlatformBase : IPlatform
{
    public abstract bool IsElevated { get; }
    public abstract IReadOnlyList<VolumeInfo> GetVolumes();
    public virtual IDisposable? SubscribeVolumeChanges(Action onChanged) => null;
    public virtual IUsnVolume OpenUsnVolume(VolumeInfo volume) => throw new UsnNotSupportedException("USN journal is not supported on this platform.");
    public virtual IDisposable? RegisterRemovalNotification(VolumeInfo volume, Action onQueryRemove, Action onRemoveFailed, Action onRemoved) => null;

    public virtual FileStat? Stat(string fullPath)
    {
        try
        {
            var fi = new FileInfo(fullPath);
            if (fi.Exists) return new FileStat(fi.Length, fi.LastWriteTimeUtc, false, 0);
            var di = new DirectoryInfo(fullPath);
            if (di.Exists) return new FileStat(0, di.LastWriteTimeUtc, true, 0);
        }
        catch (Exception) { }
        return null;
    }

    public virtual IEnumerable<TreeEntry> EnumerateTree(string root, PathFilter filter, CancellationToken ct)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = false,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            ReturnSpecialDirectories = false,
        };
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var dir = stack.Pop();
            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(dir).EnumerateFileSystemInfos("*", options).ToList(); }
            catch (Exception) { continue; }
            foreach (var e in entries)
            {
                var rel = ToRelative(root, e.FullName);
                var isDir = (e.Attributes & FileAttributes.Directory) != 0;
                if (filter.IsExcluded(null, rel, isDir) || PathUtil.IsInRecycleBin(rel)) continue;
                if (isDir)
                {
                    stack.Push(e.FullName);
                    yield return new TreeEntry(rel, 0, e.LastWriteTimeUtc, true);
                }
                else
                {
                    yield return new TreeEntry(rel, ((FileInfo)e).Length, e.LastWriteTimeUtc, false);
                }
            }
        }
    }

    public static string ToRelative(string root, string fullPath)
    {
        var rel = fullPath.Length > root.Length ? fullPath[root.Length..] : string.Empty;
        if (Path.DirectorySeparatorChar != '\\') rel = rel.Replace(Path.DirectorySeparatorChar, '\\');
        return rel.TrimStart('\\');
    }
}

public class UsnException(string message, int errorCode = 0) : Exception(message)
{
    public int ErrorCode { get; } = errorCode;
}

/// <summary>ERROR_JOURNAL_ENTRY_DELETED: the requested USN was purged.</summary>
public sealed class JournalEntryDeletedException(string m) : UsnException(m, 1181);
/// <summary>ERROR_JOURNAL_NOT_ACTIVE.</summary>
public sealed class JournalNotActiveException(string m) : UsnException(m, 1179);
/// <summary>ERROR_JOURNAL_DELETE_IN_PROGRESS.</summary>
public sealed class JournalDeleteInProgressException(string m) : UsnException(m, 1178);
/// <summary>The volume disappeared (device removed / not ready).</summary>
public sealed class VolumeGoneException(string m, int code = 0) : UsnException(m, code);
public sealed class UsnNotSupportedException(string m) : UsnException(m);
public sealed class ReadCancelledException() : UsnException("Read cancelled.");
