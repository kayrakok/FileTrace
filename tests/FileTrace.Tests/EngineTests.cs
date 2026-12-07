using System.Diagnostics;
using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Core.Settings;
using FileTrace.Data;
using FileTrace.Engine;

namespace FileTrace.Tests;

public sealed class EngineFixture : IDisposable
{
    public string Folder { get; } = Directory.CreateTempSubdirectory("ft-engine").FullName;
    public AppPaths Paths { get; }
    public FakePlatform Platform { get; } = new();
    public FakeNtfsVolume Vol { get; } = new();
    public TraceDatabase Db { get; private set; }
    public TrackingEngine? Engine { get; private set; }
    public ulong Docs { get; }
    public VolumeInfo Info { get; set; }

    public EngineFixture(EngineSettings? settings = null)
    {
        Paths = new AppPaths(Folder);
        (settings ?? new EngineSettings { ExcludedFolders = [], ExcludedExtensions = ["tmp"] }).Save(Paths.SettingsFile);
        Db = TraceDatabase.Open(Paths.DatabasePath);
        Docs = Vol.Preexisting(FakeNtfsVolume.Root, "Belgeler", true);
        Info = FakePlatform.Ntfs(@"D:\", 0xD1);
        Platform.Volumes["D"] = (Info, Vol);
    }

    public TraceQueries Q => new(Db);

    public TrackingEngine StartEngine(TimeSpan? volumePoll = null)
    {
        Engine = new TrackingEngine(Platform, Paths, Db, FileTrace.Core.Logging.NullLog.Instance,
            new EngineOptions { EnableMaintenance = false, WatchDataFolder = false, BatchDelay = TimeSpan.FromMilliseconds(5), VolumePollInterval = volumePoll ?? TimeSpan.Zero });
        Engine.Start();
        Assert.True(Engine.WaitUntilReady(TimeSpan.FromSeconds(10)));
        return Engine;
    }

    public void StopEngine()
    {
        Engine?.Dispose();
        Engine = null;
    }

    public static void WaitFor(Func<bool> condition, int timeoutMs = 10_000)
    {
        var sw = Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("Condition not met in time.");
            Thread.Sleep(20);
        }
    }

    public TrackedFile? FindByName(string name) => Q.Search(new SearchQuery { NameText = name }).Items.FirstOrDefault();

    public void Dispose()
    {
        StopEngine();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(Folder, true); } catch { }
    }
}

public class EngineTests
{
    [Fact]
    public void FirstRunImportsJournalHistoryThenTracksLive()
    {
        using var fx = new EngineFixture();
        // Activity that happened before FileTrace was installed but is still in the journal.
        var arsiv = fx.Vol.Create(fx.Docs, "Arsiv", true);
        var f = fx.Vol.Create(arsiv, "sozlesme.pdf");
        fx.Vol.Rename(arsiv, fx.Docs, "Arsiv2025");
        fx.StartEngine();

        var imported = fx.FindByName("sozlesme.pdf");
        Assert.NotNull(imported);
        Assert.Equal(@"Belgeler\Arsiv2025\sozlesme.pdf", imported.RelativePath);
        var ev = fx.Q.GetEvents(new EventQuery { FileId = imported.Id }).Single(e => e.Kind == FileEventKind.Created);
        Assert.Equal(EventSource.HistoryImport, ev.Source);
        Assert.Equal(@"Belgeler\Arsiv\sozlesme.pdf", ev.NewPath); // path at that time, not today's path

        fx.Vol.Rename(f, fx.Docs, "sozlesme_imzali.pdf");
        EngineFixture.WaitFor(() => fx.FindByName("sozlesme_imzali")?.RelativePath == @"Belgeler\sozlesme_imzali.pdf");
        var live = fx.Q.GetEvents(new EventQuery { FileId = imported.Id }).First();
        Assert.Equal(EventSource.UsnJournal, live.Source);
        Assert.Equal(Confidence.High, live.Confidence);
        var vol = fx.Q.GetVolumes().Single();
        Assert.Equal(VolumeStatus.Tracking, vol.Status);
        Assert.Equal(TrackingMode.UsnJournal, vol.TrackingMode);
        Assert.True(vol.HistoryImported);
        Assert.Empty(fx.Q.GetGaps());
    }

    [Fact]
    public void CursorPersistsAcrossRestartWithoutGapsOrDuplicates()
    {
        using var fx = new EngineFixture();
        fx.StartEngine();
        var a = fx.Vol.Create(fx.Docs, "a.txt");
        EngineFixture.WaitFor(() => fx.FindByName("a.txt") is not null);
        fx.StopEngine();
        var cursor = fx.Q.GetVolumes().Single().NextUsn;
        Assert.NotNull(cursor);

        // Changes while FileTrace is not running are still in the journal.
        fx.Vol.Rename(a, fx.Docs, "b.txt");
        fx.Vol.Create(fx.Docs, "c.txt");
        fx.StartEngine();
        EngineFixture.WaitFor(() => fx.FindByName("c.txt") is not null);
        var b = fx.FindByName("b.txt")!;
        Assert.Equal(@"Belgeler\b.txt", b.RelativePath);
        var events = fx.Q.GetEvents(new EventQuery { FileId = b.Id, Ascending = true });
        Assert.Equal([FileEventKind.Created, FileEventKind.Renamed], events.Select(e => e.Kind));
        Assert.Empty(fx.Q.GetGaps());
        fx.StopEngine();
        // Restart again without new activity: nothing is duplicated.
        var before = fx.Q.GetEvents(new EventQuery { Limit = 1000 }).Count(e => (int)e.Kind < 20);
        fx.StartEngine();
        Thread.Sleep(200);
        Assert.Equal(before, fx.Q.GetEvents(new EventQuery { Limit = 1000 }).Count(e => (int)e.Kind < 20));
    }

    [Fact]
    public void RenameSpanningARestartIsNotLost()
    {
        using var fx = new EngineFixture();
        fx.StartEngine();
        var f = fx.Vol.Create(fx.Docs, "x1.txt");
        EngineFixture.WaitFor(() => fx.FindByName("x1.txt") is not null);
        fx.StopEngine();
        fx.Vol.Rename(f, fx.Docs, "x2.txt");
        fx.StartEngine();
        EngineFixture.WaitFor(() => fx.FindByName("x2.txt")?.RelativePath == @"Belgeler\x2.txt");
    }

    [Fact]
    public void JournalResetIsDetectedAsGapAndTrackingRecovers()
    {
        using var fx = new EngineFixture();
        fx.StartEngine();
        fx.Vol.Create(fx.Docs, "once.txt");
        EngineFixture.WaitFor(() => fx.FindByName("once.txt") is not null);
        fx.StopEngine();
        fx.Vol.ResetJournal(); // e.g. "fsutil usn deletejournal" or a chkdsk
        fx.Vol.Create(fx.Docs, "sonra.txt");
        fx.StartEngine();
        EngineFixture.WaitFor(() => fx.FindByName("sonra.txt") is not null);
        var gap = Assert.Single(fx.Q.GetGaps());
        Assert.Equal("journal_reset", gap.Reason);
        fx.Vol.Create(fx.Docs, "canli.txt");
        EngineFixture.WaitFor(() => fx.FindByName("canli.txt") is not null);
        Assert.Equal(fx.Vol.JournalId, fx.Q.GetVolumes().Single().JournalId);
    }

    [Fact]
    public void JournalWraparoundWhileStoppedIsDetected()
    {
        using var fx = new EngineFixture();
        fx.StartEngine();
        fx.Vol.Create(fx.Docs, "ilk.txt");
        EngineFixture.WaitFor(() => fx.FindByName("ilk.txt") is not null);
        fx.StopEngine();
        fx.Vol.MaxRecords = 30;
        for (var i = 0; i < 40; i++) fx.Vol.Create(fx.Docs, $"toplu{i}.txt");
        fx.StartEngine();
        EngineFixture.WaitFor(() => fx.FindByName("toplu39.txt") is not null);
        Assert.Equal("journal_wrapped", Assert.Single(fx.Q.GetGaps()).Reason);
        Assert.Null(fx.FindByName("toplu0.txt")); // purged before we could read it — honestly missing
    }

    [Fact]
    public void JournalWraparoundWhileRunningIsDetected()
    {
        using var fx = new EngineFixture();
        fx.StartEngine();
        var tracker = (UsnTracker)fx.Engine!.Trackers.Values.Single();
        fx.Vol.MaxRecords = 6;
        // Stop the tracker thread from reading by flooding quickly, then verify a gap appears.
        lock (fx) { for (var i = 0; i < 50; i++) fx.Vol.Create(fx.Docs, $"yogun{i}.txt"); }
        EngineFixture.WaitFor(() => fx.FindByName("yogun49.txt") is not null);
        // Either the reader kept up or a gap was recorded; never silently lost.
        var found = Enumerable.Range(0, 50).Count(i => fx.FindByName($"yogun{i}.txt") is not null);
        var gaps = fx.Q.GetGaps();
        Assert.True(found == 50 || gaps.Any(g => g.Reason == "journal_wrapped"), $"found={found} gaps={string.Join(",", gaps.Select(g => g.Reason))} status={fx.Q.GetVolumes().Single().Status}");
    }

    [Fact]
    public void DriveRemovalAndReconnectWithNewLetterContinues()
    {
        using var fx = new EngineFixture();
        fx.StartEngine();
        var f = fx.Vol.Create(fx.Docs, "usb.txt");
        EngineFixture.WaitFor(() => fx.FindByName("usb.txt") is not null);
        var volId = fx.Q.GetVolumes().Single().Id;

        fx.Platform.Volumes.Remove("D");
        fx.Engine!.Reconcile();
        var v = fx.Q.GetVolumes().Single();
        Assert.False(v.IsConnected);
        Assert.Equal(VolumeStatus.Disconnected, v.Status);
        Assert.Contains(fx.Q.GetEvents(new EventQuery { VolumeId = volId }), e => e.Kind == FileEventKind.VolumeDisconnected);

        // Changed on another computer while unplugged.
        fx.Vol.Rename(f, fx.Docs, "usb_baska_pc.txt");
        fx.Platform.Volumes["E"] = (FakePlatform.Ntfs(@"E:\", 0xD1), fx.Vol);
        fx.Engine.Reconcile();
        Assert.True(fx.Engine.WaitUntilReady(TimeSpan.FromSeconds(10)));
        EngineFixture.WaitFor(() => fx.FindByName("usb_baska_pc") is not null);
        var after = fx.Q.GetVolumes().Single();
        Assert.Equal(volId, after.Id);
        Assert.Equal(@"E:\", after.MountPoint);
        Assert.True(after.IsConnected);
        Assert.Empty(fx.Q.GetGaps());
    }

    [Fact]
    public void LetterChangeWhileConnectedIsNoticedWithoutADeviceNotification()
    {
        using var fx = new EngineFixture();
        fx.StartEngine(volumePoll: TimeSpan.FromMilliseconds(100));
        var f = fx.Vol.Create(fx.Docs, "harf.txt");
        EngineFixture.WaitFor(() => fx.FindByName("harf.txt") is not null);
        var volId = fx.Q.GetVolumes().Single().Id;

        // Same volume, new letter (e.g. changed in Disk Management); no arrival/removal event is raised.
        lock (fx.Platform.Volumes)
        {
            fx.Platform.Volumes.Remove("D");
            fx.Platform.Volumes["K"] = (FakePlatform.Ntfs(@"K:\", 0xD1), fx.Vol);
        }
        EngineFixture.WaitFor(() => fx.Q.GetVolumes().Single().MountPoint == @"K:\");
        Assert.True(fx.Engine!.WaitUntilReady(TimeSpan.FromSeconds(10)));
        var v = fx.Q.GetVolumes().Single();
        Assert.Equal(volId, v.Id);
        Assert.True(v.IsConnected);

        fx.Vol.Rename(f, fx.Docs, "harf2.txt");
        EngineFixture.WaitFor(() => fx.FindByName("harf2.txt") is not null);
        Assert.Empty(fx.Q.GetGaps());
    }

    [Fact]
    public void QueryRemoveReleasesTrackerAndRemoveFailedRestarts()
    {
        using var fx = new EngineFixture();
        Action? queryRemove = null, failed = null;
        var platform = new NotifyingPlatform(fx.Platform, (q, f) => { queryRemove = q; failed = f; });
        var engine = new TrackingEngine(platform, fx.Paths, fx.Db, FileTrace.Core.Logging.NullLog.Instance,
            new EngineOptions { EnableMaintenance = false, WatchDataFolder = false, BatchDelay = TimeSpan.FromMilliseconds(5) });
        engine.Start();
        Assert.True(engine.WaitUntilReady(TimeSpan.FromSeconds(5)));
        Assert.NotNull(queryRemove);
        queryRemove!();
        Assert.Empty(engine.Trackers);
        failed!();
        EngineFixture.WaitFor(() => engine.Trackers.Count == 1);
        engine.Dispose();
    }

    [Fact]
    public void WithoutAdminRightsFallsBackToLimitedWatcher()
    {
        using var fx = new EngineFixture();
        var dir = Directory.CreateTempSubdirectory("ft-root").FullName;
        fx.Platform.Elevated = false;
        fx.Platform.Volumes["D"] = (fx.Info with { MountPoint = dir + Path.DirectorySeparatorChar }, fx.Vol);
        fx.StartEngine();
        EngineFixture.WaitFor(() => fx.Q.GetVolumes().Single().Status == VolumeStatus.Limited);
        var v = fx.Q.GetVolumes().Single();
        Assert.Equal(TrackingMode.Watcher, v.TrackingMode);
        Assert.Equal("admin_required", v.StatusDetail);
        Directory.Delete(dir, true);
    }

    [Fact]
    public void DisabledVolumeIsNotTrackedAndRescanCommandReinitialises()
    {
        using var fx = new EngineFixture();
        fx.StartEngine();
        var v = fx.Q.GetVolumes().Single();
        using (var s = new TraceStore(fx.Db)) s.SetVolumeTrackingEnabled(v.Id, false);
        EngineCommands.Send(fx.Db, fx.Paths, EngineCommands.Reconcile);
        fx.Engine!.ProcessCommands();
        Assert.Empty(fx.Engine.Trackers);
        Assert.Equal(VolumeStatus.Disabled, fx.Q.GetVolumes().Single().Status);

        using (var s = new TraceStore(fx.Db)) s.SetVolumeTrackingEnabled(v.Id, true);
        var cmd = EngineCommands.Send(fx.Db, fx.Paths, EngineCommands.Rescan, v.Id.ToString());
        fx.Engine.ProcessCommands();
        Assert.True(fx.Engine.WaitUntilReady(TimeSpan.FromSeconds(10)));
        Assert.Equal("ok", fx.Q.GetCommand(cmd)!.Value.Result);
        Assert.Single(fx.Engine.Trackers);
    }

    [Fact]
    public void NewVolumesAreNotTrackedWhenAutoDetectionIsOff()
    {
        using var fx = new EngineFixture(new EngineSettings { AutoTrackNewVolumes = false });
        fx.StartEngine();
        Assert.Empty(fx.Engine!.Trackers);
        Assert.False(fx.Q.GetVolumes().Single().TrackingEnabled);
    }

    [Fact]
    public void SettingsReloadAppliesExclusions()
    {
        using var fx = new EngineFixture();
        fx.StartEngine();
        new EngineSettings { ExcludedFolders = [@"D:\Belgeler\Gizli"], ExcludedExtensions = [] }.Save(fx.Paths.SettingsFile);
        fx.Engine!.ReloadSettings();
        var gizli = fx.Vol.Create(fx.Docs, "Gizli", true);
        fx.Vol.Create(gizli, "sir.txt");
        fx.Vol.Create(fx.Docs, "acik.txt");
        EngineFixture.WaitFor(() => fx.FindByName("acik.txt") is not null);
        Assert.Null(fx.FindByName("sir.txt"));
    }

    private sealed class NotifyingPlatform(FakePlatform inner, Action<Action, Action> capture) : PlatformBase
    {
        public override bool IsElevated => inner.IsElevated;
        public override IReadOnlyList<VolumeInfo> GetVolumes() => inner.GetVolumes();
        public override IUsnVolume OpenUsnVolume(VolumeInfo volume) => inner.OpenUsnVolume(volume);
        public override FileStat? Stat(string fullPath) => null;
        public override IDisposable? RegisterRemovalNotification(VolumeInfo volume, Action onQueryRemove, Action onRemoveFailed, Action onRemoved)
        {
            capture(onQueryRemove, onRemoveFailed);
            return null;
        }
    }
}
