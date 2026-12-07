using System.Collections.Concurrent;
using System.Security.Cryptography;
using FileTrace.Core.Logging;
using FileTrace.Data;

namespace FileTrace.Engine;

/// <summary>Optional SHA-256 hashing of small files on a low priority background thread.</summary>
public sealed class HashWorker : IDisposable
{
    private readonly BlockingCollection<(long VolumeId, string FullPath, string? RelPath)> _queue = new(boundedCapacity: 2000);
    private readonly TraceStore _store;
    private readonly ILog _log;
    private readonly Thread _thread;

    public HashWorker(TraceStore store, ILog log)
    {
        _store = store;
        _log = log;
        _thread = new Thread(Run) { IsBackground = true, Name = "FileTrace hash", Priority = ThreadPriority.Lowest };
        _thread.Start();
    }

    public void Enqueue(long volumeId, string fullPath, string? relPath) => _queue.TryAdd((volumeId, fullPath, relPath));

    public static string ComputeHash(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan);
        return Convert.ToHexString(SHA256.HashData(fs));
    }

    private void Run()
    {
        foreach (var (vol, full, rel) in _queue.GetConsumingEnumerable())
        {
            try
            {
                if (rel is null || !File.Exists(full)) continue;
                var id = _store.FindExistingFileId(vol, rel);
                if (id is null) continue;
                _store.SetHash(id.Value, ComputeHash(full));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // File busy or not readable: hashing is best-effort.
            }
            catch (Exception ex)
            {
                _log.Warn("Özet (hash) hesaplanamadı.", ex);
            }
        }
    }

    public void Dispose()
    {
        _queue.CompleteAdding();
        _thread.Join(2000);
    }
}
