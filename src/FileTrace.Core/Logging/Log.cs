using System.Collections.Concurrent;
using System.Text;

namespace FileTrace.Core.Logging;

public enum LogLevel { Debug = 0, Information = 1, Warning = 2, Error = 3 }

public interface ILog
{
    void Write(LogLevel level, string message, Exception? ex = null);
    bool RedactPaths { get; }
}

public static class LogExtensions
{
    public static void Debug(this ILog log, string m) => log.Write(LogLevel.Debug, m);
    public static void Info(this ILog log, string m) => log.Write(LogLevel.Information, m);
    public static void Warn(this ILog log, string m, Exception? ex = null) => log.Write(LogLevel.Warning, m, ex);
    public static void Error(this ILog log, string m, Exception? ex = null) => log.Write(LogLevel.Error, m, ex);

    /// <summary>Returns the path or a redacted placeholder (privacy setting).</summary>
    public static string P(this ILog log, string? path)
    {
        if (path is null) return "<null>";
        if (!log.RedactPaths) return path;
        return $"<path:{(uint)StringComparer.OrdinalIgnoreCase.GetHashCode(path):X8}>";
    }
}

public sealed class NullLog : ILog
{
    public static readonly NullLog Instance = new();
    public void Write(LogLevel level, string message, Exception? ex = null) { }
    public bool RedactPaths => true;
}

/// <summary>Small rolling file logger (one file per day, keeps the last N days). Thread-safe, non-blocking.</summary>
public sealed class FileLog : ILog, IDisposable
{
    private readonly string _folder;
    private readonly string _prefix;
    private readonly BlockingCollection<string> _queue = new(new ConcurrentQueue<string>(), 10_000);
    private readonly Thread _writer;
    private readonly int _keepDays;

    public FileLog(string folder, string prefix, LogLevel minLevel = LogLevel.Information, bool redactPaths = true, int keepDays = 14)
    {
        _folder = folder;
        _prefix = prefix;
        _keepDays = keepDays;
        MinLevel = minLevel;
        RedactPaths = redactPaths;
        Directory.CreateDirectory(folder);
        _writer = new Thread(WriterLoop) { IsBackground = true, Name = "FileTrace log writer", Priority = ThreadPriority.BelowNormal };
        _writer.Start();
        Cleanup();
    }

    public LogLevel MinLevel { get; set; }
    public bool RedactPaths { get; set; }
    public string Folder => _folder;

    public void Write(LogLevel level, string message, Exception? ex = null)
    {
        if (level < MinLevel) return;
        var sb = new StringBuilder();
        sb.Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append(" [").Append(level.ToString().ToUpperInvariant()[..4]).Append("] ").Append(message);
        if (ex is not null) sb.Append(" | ").Append(ex.GetType().Name).Append(": ").Append(ex.Message);
        if (ex is not null && level >= LogLevel.Error) sb.AppendLine().Append(ex.StackTrace);
        _queue.TryAdd(sb.ToString());
    }

    private void WriterLoop()
    {
        foreach (var line in _queue.GetConsumingEnumerable())
        {
            try
            {
                var file = Path.Combine(_folder, $"{_prefix}-{DateTime.Now:yyyyMMdd}.log");
                File.AppendAllText(file, line + Environment.NewLine, Encoding.UTF8);
            }
            catch { /* logging must never crash the app */ }
        }
    }

    private void Cleanup()
    {
        try
        {
            foreach (var f in Directory.GetFiles(_folder, _prefix + "-*.log"))
                if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-_keepDays)) File.Delete(f);
        }
        catch { }
    }

    public void Dispose()
    {
        _queue.CompleteAdding();
        _writer.Join(2000);
    }
}
