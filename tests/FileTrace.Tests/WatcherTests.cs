using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Core.Settings;
using FileTrace.Data;
using FileTrace.Engine;

namespace FileTrace.Tests;

/// <summary>Uses the real FileSystemWatcher on a temporary folder treated as a non-NTFS volume.</summary>
public class WatcherTests
{
    private static VolumeInfo Fat(string root, uint serial = 0xFA7) => new()
    {
        VolumeKey = VolumeInfo.BuildKey("exFAT", serial), FileSystem = "exFAT", MountPoint = root, DriveKind = DriveKind.Removable, Label = "USB",
    };

    [Fact]
    public void TracksCreateRenameMoveDeleteLive()
    {
        using var fx = new EngineFixture(new EngineSettings { ExcludedFolders = [], ExcludedExtensions = [] });
        var root = Directory.CreateTempSubdirectory("ft-fat").FullName + Path.DirectorySeparatorChar;
        fx.Platform.Volumes.Clear();
        fx.Platform.Volumes["U"] = (Fat(root), null);
        fx.StartEngine();
        Directory.CreateDirectory(Path.Combine(root, "A"));
        Directory.CreateDirectory(Path.Combine(root, "B"));
        Thread.Sleep(300); // inotify adds watches for new sub-directories asynchronously (Linux only)
        File.WriteAllText(Path.Combine(root, "A", "not.txt"), "x");
        EngineFixture.WaitFor(() => fx.FindByName("not.txt") is not null);
        File.Move(Path.Combine(root, "A", "not.txt"), Path.Combine(root, "A", "not2.txt"));
        EngineFixture.WaitFor(() => fx.FindByName("not2.txt") is not null);
        File.Move(Path.Combine(root, "A", "not2.txt"), Path.Combine(root, "B", "not2.txt"));
        EngineFixture.WaitFor(() => fx.FindByName("not2.txt")?.RelativePath == @"B\not2.txt");
        File.Delete(Path.Combine(root, "B", "not2.txt"));
        EngineFixture.WaitFor(() => fx.FindByName("not2.txt")?.State == FileState.Deleted);
        var f = fx.FindByName("not2.txt")!;
        var kinds = fx.Q.GetEvents(new EventQuery { FileId = f.Id, Ascending = true }).Select(e => e.Kind).ToList();
        Assert.Equal(FileEventKind.Created, kinds[0]);
        Assert.Contains(FileEventKind.Renamed, kinds);
        Assert.Equal(FileEventKind.Deleted, kinds[^1]);
        Assert.Equal(VolumeStatus.Tracking, fx.Q.GetVolumes().Single().Status);
        Assert.Equal("no_journal", fx.Q.GetVolumes().Single().StatusDetail);
        fx.StopEngine();
        Directory.Delete(root, true);
    }

    [Fact]
    public void OfflineChangesAreFoundBySnapshotComparisonAndGapRecorded()
    {
        using var fx = new EngineFixture(new EngineSettings { ExcludedFolders = [], ExcludedExtensions = [] });
        var root = Directory.CreateTempSubdirectory("ft-fat").FullName + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(Path.Combine(root, "Foto"));
        File.WriteAllText(Path.Combine(root, "Foto", "a.jpg"), new string('a', 100));
        File.WriteAllText(Path.Combine(root, "sil.txt"), "x");
        fx.Platform.Volumes.Clear();
        fx.Platform.Volumes["U"] = (Fat(root), null);
        fx.StartEngine();
        fx.StopEngine();
        // Simulate the stick being used elsewhere.
        using (var s = new TraceStore(fx.Db))
            s.SetVolumeState(fx.Q.GetVolumes().Single().Id, lastSeen: DateTime.UtcNow.AddHours(-3));
        Directory.CreateDirectory(Path.Combine(root, "Yedek"));
        File.Move(Path.Combine(root, "Foto", "a.jpg"), Path.Combine(root, "Yedek", "a.jpg"));
        File.Delete(Path.Combine(root, "sil.txt"));
        fx.StartEngine();
        var moved = fx.FindByName("a.jpg");
        Assert.NotNull(moved);
        Assert.Equal(@"Yedek\a.jpg", moved.RelativePath);
        Assert.Equal(FileState.Deleted, fx.FindByName("sil.txt")!.State);
        Assert.Contains(fx.Q.GetGaps(), g => g.Reason == "not_observed" && g.Detail == "snapshot_compared");
        fx.StopEngine();
        Directory.Delete(root, true);
    }
}
