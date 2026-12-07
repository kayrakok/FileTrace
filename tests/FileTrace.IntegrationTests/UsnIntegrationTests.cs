using System.Diagnostics;
using FileTrace.Core.Model;
using FileTrace.Core.Settings;
using FileTrace.Data;
using FileTrace.Platform.Windows;

namespace FileTrace.IntegrationTests;

/// <summary>Real NTFS change-journal tracking on a freshly formatted virtual disk.</summary>
public class UsnIntegrationTests
{
    private const string Label = "FTITNTFS";

    [Fact]
    public void TracksCreateRenameMoveModifyDeleteAndFolderMoves()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("ntfs", Label);
        using var host = new EngineHost(Label);
        host.Start();
        EngineHost.WaitFor(() => host.Volume(Label).Status == VolumeStatus.Tracking, what: "tracking status");
        Assert.Equal(TrackingMode.UsnJournal, host.Volume(Label).TrackingMode);

        var r = disk.Root;
        Directory.CreateDirectory(r + @"Projeler\Teklifler");
        Directory.CreateDirectory(r + "Arsiv");
        File.WriteAllText(r + @"Projeler\Teklifler\teklif.docx", new string('x', 5000));
        EngineHost.WaitFor(() => host.File(Label, @"Projeler\Teklifler\teklif.docx") is not null, what: "created file");
        var id = host.File(Label, @"Projeler\Teklifler\teklif.docx").Id;

        // Rename
        File.Move(r + @"Projeler\Teklifler\teklif.docx", r + @"Projeler\Teklifler\teklif_son.docx");
        EngineHost.WaitFor(() => host.Q.GetFile(id)!.Name == "teklif_son.docx", what: "rename");

        // Move to another folder
        File.Move(r + @"Projeler\Teklifler\teklif_son.docx", r + @"Arsiv\teklif_son.docx");
        EngineHost.WaitFor(() => host.Q.GetFile(id)!.RelativePath == @"Arsiv\teklif_son.docx", what: "move");

        // Modify
        File.AppendAllText(r + @"Arsiv\teklif_son.docx", "more");
        EngineHost.WaitFor(() => host.Events(id).Any(e => e.Kind == FileEventKind.Modified), what: "modify");

        // Folder move: children must follow.
        File.WriteAllText(r + @"Projeler\Teklifler\fiyat.xlsx", "1");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, @"Projeler\Teklifler\fiyat.xlsx") is not null, what: "child created");
        var child = host.File(Label, @"Projeler\Teklifler\fiyat.xlsx").Id;
        Directory.Move(r + @"Projeler\Teklifler", r + @"Arsiv\Teklifler2024");
        EngineHost.WaitFor(() => host.Q.GetFile(child)!.RelativePath == @"Arsiv\Teklifler2024\fiyat.xlsx", what: "child path after folder move");

        // Permanent delete
        File.Delete(r + @"Arsiv\teklif_son.docx");
        EngineHost.WaitFor(() => host.Q.GetFile(id)!.State == FileState.Deleted, what: "delete");

        // Old name is still searchable and history is complete and in order.
        var found = host.Q.Search(new SearchQuery { NameText = "teklif.docx" }).Items;
        Assert.Contains(found, f => f.Id == id);
        var kinds = host.Events(id).Select(e => e.Kind).ToList();
        Assert.Equal(FileEventKind.Created, kinds[0]);
        Assert.Contains(FileEventKind.Renamed, kinds);
        Assert.Contains(FileEventKind.Moved, kinds);
        Assert.Equal(FileEventKind.Deleted, kinds[^1]);
        Assert.All(host.Events(id), e => Assert.Equal(EventSource.UsnJournal, e.Source));
        Assert.Empty(host.Q.GetGaps(host.Volume(Label).Id));
    }

    [Fact]
    public void SameNameRecreatedIsANewFileAndCopyIsDetected()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("ntfs", Label);
        using var host = new EngineHost(Label, new EngineSettings { HashEnabled = true });
        host.Start();
        var r = disk.Root;
        File.WriteAllText(r + "rapor.txt", "ilk");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, "rapor.txt") is not null);
        var first = host.File(Label, "rapor.txt").Id;
        File.Delete(r + "rapor.txt");
        EngineHost.WaitFor(() => host.Q.GetFile(first)!.State == FileState.Deleted, what: "first deleted");
        File.WriteAllText(r + "rapor.txt", "ikinci");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, "rapor.txt") is { } f && f.Id != first, what: "recreated");
        Assert.Equal(FileState.Deleted, host.Q.GetFile(first)!.State);

        Directory.CreateDirectory(r + "Kopya");
        File.Copy(r + "rapor.txt", r + @"Kopya\rapor.txt");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, @"Kopya\rapor.txt") is { LinkKind: LinkKind.PossibleCopyOf }, what: "copy link");
    }

    [Fact]
    public void RecycleBinIsDistinguishedAndRecoveryMakesACopy()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("ntfs", Label);
        using var host = new EngineHost(Label);
        host.Start();
        var r = disk.Root;
        File.WriteAllText(r + "butce.xlsx", "veri");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, "butce.xlsx") is not null);
        var id = host.File(Label, "butce.xlsx").Id;

        ShellOps.Recycle(r + "butce.xlsx");
        EngineHost.WaitFor(() => host.Q.GetFile(id)!.State == FileState.InRecycleBin, what: "recycled");
        Assert.Contains(host.Events(id), e => e.Kind == FileEventKind.Recycled);

        var item = RecycleBinScanner.Scan().Single(i => i.Info.OriginalPath.Equals(r + "butce.xlsx", StringComparison.OrdinalIgnoreCase));
        Assert.True(item.DataExists);
        var target = Directory.CreateTempSubdirectory("ft-recover").FullName;
        File.WriteAllText(Path.Combine(target, "butce.xlsx"), "baska dosya");
        var copy = RecycleBinScanner.RecoverCopy(item, target);
        Assert.NotEqual(Path.Combine(target, "butce.xlsx"), copy);           // never overwrites
        Assert.Equal("baska dosya", File.ReadAllText(Path.Combine(target, "butce.xlsx")));
        Assert.Equal("veri", File.ReadAllText(copy));
        Assert.True(File.Exists(item.DataPath));                              // original item untouched
        Directory.Delete(target, true);
    }

    [Fact]
    public void ChangesWhileStoppedAreRecoveredFromTheJournalWithoutGap()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("ntfs", Label);
        using var host = new EngineHost(Label);
        host.Start();
        var r = disk.Root;
        File.WriteAllText(r + "a.txt", "1");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, "a.txt") is not null);
        var id = host.File(Label, "a.txt").Id;
        host.Stop();

        File.Move(r + "a.txt", r + "b.txt");
        File.WriteAllText(r + "c.txt", "new while stopped");

        host.Start();
        EngineHost.WaitFor(() => host.Q.GetFile(id)!.Name == "b.txt", what: "offline rename");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, "c.txt") is not null, what: "offline create");
        Assert.Empty(host.Q.GetGaps(host.Volume(Label).Id));
        // No duplicate events after restart.
        Assert.Single(host.Events(id), e => e.Kind == FileEventKind.Created);
    }

    [Fact]
    public void JournalResetCreatesAGapAndTrackingContinues()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("ntfs", Label);
        using var host = new EngineHost(Label);
        host.Start();
        var r = disk.Root;
        File.WriteAllText(r + "once.txt", "1");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, "once.txt") is not null);
        host.Stop();

        VirtualDisk.Run("fsutil.exe", $"usn deletejournal /d {disk.Letter}:");
        VirtualDisk.Run("fsutil.exe", $"usn createjournal m=0x2000000 a=0x400000 {disk.Letter}:");
        File.WriteAllText(r + "sonra.txt", "2");

        host.Start();
        var vol = host.Volume(Label).Id;
        EngineHost.WaitFor(() => host.Q.GetGaps(vol).Any(g => g.Reason == "journal_reset"), what: "journal_reset gap");
        EngineHost.WaitFor(() => host.Q.FindByPath(vol, "sonra.txt") is not null, what: "file after reset");
        File.WriteAllText(r + "canli.txt", "3");
        EngineHost.WaitFor(() => host.Q.FindByPath(vol, "canli.txt") is not null, what: "live after reset");
    }

    [Fact]
    public void JournalWrapWhileStoppedCreatesAGap()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("ntfs", Label, sizeMb: 512);
        // Smallest practical journal so a few thousand operations overwrite the start.
        VirtualDisk.Run("fsutil.exe", $"usn createjournal m=0x100000 a=0x80000 {disk.Letter}:");
        using var host = new EngineHost(Label);
        host.Start();
        var r = disk.Root;
        File.WriteAllText(r + "baslangic.txt", "1");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, "baslangic.txt") is not null);
        host.Stop();
        var cursor = host.Volume(Label).NextUsn ?? throw new InvalidOperationException("the engine saved no journal cursor");

        // Churn until Windows has really dropped the records after the saved cursor. How much is needed
        // varies: NTFS trims the journal in allocation-sized steps, so a fixed count is not reliable.
        Directory.CreateDirectory(r + "Yuk");
        var n = 0;
        while (VirtualDisk.FirstUsn(disk.Letter) <= cursor)
        {
            Assert.True(n < 60_000, $"journal did not wrap after {n} operations (cursor {cursor}, first {VirtualDisk.FirstUsn(disk.Letter)})");
            for (var i = 0; i < 2000; i++, n++)
            {
                var p = Path.Combine(r, "Yuk", $"dosya-{n:D5}-uzun-bir-ad-ile.txt");
                File.WriteAllText(p, "x");
                File.Delete(p);
            }
        }

        host.Start();
        var vol = host.Volume(Label).Id;
        EngineHost.WaitFor(() => host.Q.GetGaps(vol).Any(g => g.Reason == "journal_wrapped"), what: "journal_wrapped gap");
        File.WriteAllText(r + "sonra.txt", "2");
        EngineHost.WaitFor(() => host.Q.FindByPath(vol, "sonra.txt") is not null, what: "live after wrap");
    }

    [Fact]
    public void DriveDetachReattachWithNewLetterKeepsIdentityAndHistory()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("ntfs", Label);
        using var host = new EngineHost(Label);
        host.Start();
        File.WriteAllText(disk.Root + "usb.txt", "1");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, "usb.txt") is not null);
        var volId = host.Volume(Label).Id;
        var fileId = host.File(Label, "usb.txt").Id;

        disk.Detach();
        EngineHost.WaitFor(() => !host.Volume(Label).IsConnected, 30_000, "disconnect detected");
        Assert.Contains(host.Q.GetEvents(new EventQuery { VolumeId = volId, Limit = 50 }), e => e.Kind == FileEventKind.VolumeDisconnected);

        var newLetter = VirtualDisk.FreeLetter(disk.Letter);
        disk.Attach(newLetter);
        // Windows may give the old letter back first; the engine must follow the change to the new letter.
        EngineHost.WaitFor(() => host.Volume(Label) is { IsConnected: true, Status: VolumeStatus.Tracking } v1
                                 && v1.MountPoint == $"{newLetter}:\\", 60_000, "reconnect with the new letter");
        var v = host.Volume(Label);
        Assert.Equal(volId, v.Id);
        Assert.Equal($"{newLetter}:\\", v.MountPoint);
        File.Move(disk.Root + "usb.txt", disk.Root + "usb2.txt");
        EngineHost.WaitFor(() => host.Q.GetFile(fileId)!.Name == "usb2.txt", what: "tracking after new letter");
    }

    [Fact]
    public void IdleEngineDoesNotSpinAndStopsPromptly()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("ntfs", Label);
        using var host = new EngineHost(Label);
        host.Start();
        var proc = Process.GetCurrentProcess();
        proc.Refresh();
        var cpuBefore = proc.TotalProcessorTime;
        Thread.Sleep(10_000);
        proc.Refresh();
        var cpu = proc.TotalProcessorTime - cpuBefore;
        Assert.True(cpu < TimeSpan.FromSeconds(1.5), $"Idle CPU too high: {cpu.TotalMilliseconds} ms in 10 s");

        var sw = Stopwatch.StartNew();
        host.Stop();
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), $"Stop took {sw.Elapsed}");
    }
}

/// <summary>Non-NTFS drives fall back to live watching plus snapshot comparison.</summary>
public class Fat32IntegrationTests
{
    private const string Label = "FTITFAT";

    [Fact]
    public void Fat32UsesWatcherAndFindsOfflineChangesBySnapshot()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("fat32", Label);
        using var host = new EngineHost(Label);
        host.Start();
        EngineHost.WaitFor(() => host.Volume(Label).Status is VolumeStatus.Limited or VolumeStatus.Tracking, what: "fat32 status");
        Assert.Equal(TrackingMode.Watcher, host.Volume(Label).TrackingMode);

        var r = disk.Root;
        File.WriteAllText(r + "foto.jpg", "img");
        EngineHost.WaitFor(() => host.Q.FindByPath(host.Volume(Label).Id, "foto.jpg") is not null, what: "watcher create");
        var id = host.File(Label, "foto.jpg").Id;
        File.Move(r + "foto.jpg", r + "tatil.jpg");
        EngineHost.WaitFor(() => host.Q.GetFile(id)!.Name == "tatil.jpg", what: "watcher rename");
        Assert.All(host.Events(id), e => Assert.Equal(EventSource.FileSystemWatcher, e.Source));

        host.Stop();
        File.Delete(r + "tatil.jpg");
        File.WriteAllText(r + "yeni.txt", "offline");
        host.Start();
        var vol = host.Volume(Label).Id;
        EngineHost.WaitFor(() => host.Q.GetFile(id)!.State == FileState.Deleted, what: "snapshot delete");
        EngineHost.WaitFor(() => host.Q.FindByPath(vol, "yeni.txt") is { } f && host.Events(f.Id).Any(e => e.Source == EventSource.Snapshot), what: "snapshot create");
    }
}
