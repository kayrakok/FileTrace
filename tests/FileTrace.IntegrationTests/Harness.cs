using System.Diagnostics;
using System.Runtime.InteropServices;
using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Core.Settings;
using FileTrace.Data;
using FileTrace.Engine;
using FileTrace.Platform.Windows;

namespace FileTrace.IntegrationTests;

public static class Requires
{
    /// <summary>Skips unless running elevated on Windows with FILETRACE_IT=1.</summary>
    public static void RealDisks()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows only");
        Assert.SkipUnless(Environment.GetEnvironmentVariable("FILETRACE_IT") == "1", "Set FILETRACE_IT=1 to run real-disk tests");
        Assert.SkipUnless(WindowsPlatform.IsRunningElevated, "Needs an elevated process");
    }
}

/// <summary>A tracking engine with its own data folder, restricted to volumes whose label starts with the given prefix.</summary>
public sealed class EngineHost : IDisposable
{
    public string DataFolder { get; }
    public AppPaths Paths { get; }
    public TraceDatabase Db { get; }
    public TrackingEngine? Engine { get; private set; }
    private readonly string _labelPrefix;
    private readonly bool _keep;

    public EngineHost(string labelPrefix, EngineSettings? settings = null, string? dataFolder = null)
    {
        _labelPrefix = labelPrefix;
        _keep = dataFolder is not null;
        DataFolder = dataFolder ?? Directory.CreateTempSubdirectory("ft-it-data").FullName;
        Directory.CreateDirectory(DataFolder);
        Paths = new AppPaths(DataFolder);
        (settings ?? new EngineSettings()).Save(Paths.SettingsFile);
        Db = TraceDatabase.Open(Paths.DatabasePath);
        Current = this;
    }

    public TraceQueries Q => new(Db);

    public TrackingEngine Start(bool waitReady = true)
    {
        Engine = new TrackingEngine(new WindowsPlatform(), Paths, Db,
            new FileTrace.Core.Logging.FileLog(Paths.LogFolder, "it", FileTrace.Core.Logging.LogLevel.Debug, redactPaths: false),
            new EngineOptions
            {
                HostKind = "test",
                VolumeFilter = v => v.Label.StartsWith(_labelPrefix, StringComparison.OrdinalIgnoreCase),
                EnableMaintenance = false,
                WatchDataFolder = false,
                BatchDelay = TimeSpan.FromMilliseconds(100),
            });
        Engine.Start();
        if (waitReady) Assert.True(Engine.WaitUntilReady(TimeSpan.FromSeconds(90)), "engine did not become ready");
        return Engine;
    }

    public void Stop()
    {
        Engine?.Dispose();
        Engine = null;
    }

    public VolumeRecord Volume(string label) =>
        Q.GetVolumes().Single(v => string.Equals(v.Label, label, StringComparison.OrdinalIgnoreCase));

    public TrackedFile File(string label, string relPath)
    {
        var v = Volume(label);
        return Q.FindByPath(v.Id, relPath) ?? throw new Xunit.Sdk.XunitException($"No record for {relPath}");
    }

    public List<FileEventRecord> Events(long fileId) => Q.GetEvents(new EventQuery { FileId = fileId, Limit = 500, Ascending = true });

    public static EngineHost? Current { get; private set; }

    /// <summary>Everything needed to understand a failure on a CI machine.</summary>
    public string Diagnostics()
    {
        var sb = new System.Text.StringBuilder();
        try
        {
            foreach (var v in Q.GetVolumes())
                sb.AppendLine($"VOL {v.Id} {v.MountPoint} '{v.Label}' {v.FileSystem} conn={v.IsConnected} mode={v.TrackingMode} status={v.Status} detail={v.StatusDetail} journal={v.JournalId} next={v.NextUsn} dirs={v.DirsReady}");
            foreach (var e in Q.GetEvents(new EventQuery { Limit = 40 }))
                sb.AppendLine($"EV {e.Time:HH:mm:ss.fff} {e.Kind} {e.Source} old={e.OldPath} new={e.NewPath} file={e.FileId}");
            foreach (var f in Q.Search(new SearchQuery { Limit = 40 }).Items)
                sb.AppendLine($"FILE {f.Id} {f.RelativePath} {f.State}");
            foreach (var g in Q.GetGaps(limit: 20)) sb.AppendLine($"GAP {g.VolumeId} {g.Reason} {g.Detail}");
        }
        catch (Exception ex) { sb.AppendLine("query failed: " + ex.Message); }
        try
        {
            foreach (var log in Directory.GetFiles(Paths.LogFolder))
            {
                using var fs = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                var lines = new StreamReader(fs).ReadToEnd().Split('\n');
                sb.AppendLine("LOG " + Path.GetFileName(log));
                foreach (var l in lines.TakeLast(60)) sb.AppendLine("  " + l.TrimEnd());
            }
        }
        catch (Exception ex) { sb.AppendLine("log read failed: " + ex.Message); }
        return sb.ToString();
    }

    public static void WaitFor(Func<bool> condition, int timeoutMs = 20_000, string what = "condition")
    {
        var sw = Stopwatch.StartNew();
        Exception? last = null;
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            try { if (condition()) return; } catch (Exception ex) { last = ex; }
            Thread.Sleep(100);
        }
        Thread.Sleep(1000); // let the log writer flush
        throw new TimeoutException($"Timed out waiting for {what}" + (last is null ? "" : $": {last.Message}") +
            Environment.NewLine + Current?.Diagnostics());
    }

    public void Dispose()
    {
        if (Current == this) Current = null;
        Stop();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (!_keep) try { Directory.Delete(DataFolder, true); } catch { }
    }
}

public static class ShellOps
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        public int fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

    /// <summary>Sends a file or folder to the Recycle Bin exactly like Explorer's Delete key.</summary>
    public static void Recycle(string path)
    {
        const uint FO_DELETE = 3;
        const ushort FOF_SILENT = 0x4, FOF_NOCONFIRMATION = 0x10, FOF_ALLOWUNDO = 0x40, FOF_NOERRORUI = 0x400;
        var op = new SHFILEOPSTRUCT
        {
            wFunc = FO_DELETE,
            pFrom = path + "\0\0",
            fFlags = FOF_SILENT | FOF_NOCONFIRMATION | FOF_ALLOWUNDO | FOF_NOERRORUI,
        };
        var r = SHFileOperation(ref op);
        if (r != 0) throw new IOException($"SHFileOperation failed: 0x{r:X}");
    }
}
