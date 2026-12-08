using System.IO;

namespace QuickFlow.App.Infrastructure;

/// <summary>
/// Minimal local log for diagnosing problems. Never receives clipboard contents, notes, queries or file contents:
/// only event names, exception types/messages and timings. Rotates at 1 MB.
/// </summary>
public static class Log
{
    private static readonly object Gate = new();
    private static string? _path;

    public static void Init(string dir)
    {
        _path = Path.Combine(dir, "quickflow.log");
        try
        {
            if (File.Exists(_path) && new FileInfo(_path).Length > 1_000_000)
                File.Move(_path, Path.Combine(dir, "quickflow.old.log"), overwrite: true);
        }
        catch { }
    }

    public static void Info(string message) => Write("INFO", message);
    public static void Warn(string message) => Write("WARN", message);
    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message}: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");

    private static void Write(string level, string message)
    {
        if (_path is null) return;
        try
        {
            lock (Gate) File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
        }
        catch { }
    }
}
