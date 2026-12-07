using FileTrace.Core.Model;
using FileTrace.Core.Usn;
using FileTrace.Data;

namespace FileTrace.Tests;

public class DatabaseTests
{
    [Fact]
    public void FileLifecycleWithNameHistory()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        t.Store.ApplyBatch(v.Id, [
            Ch.Created(v.Id, 10, @"Users\k\Desktop\Rapor.docx"),
            Ch.Renamed(v.Id, 10, @"Users\k\Desktop\Rapor.docx", @"Users\k\Desktop\Rapor_final.docx", 10),
            Ch.Renamed(v.Id, 10, @"Users\k\Desktop\Rapor_final.docx", @"Users\k\Belgeler\Rapor_final.docx", 20, kind: FileEventKind.Moved),
        ]);
        var page = t.Q.Search(new SearchQuery { NameText = "Rapor.docx" });
        var f = Assert.Single(page.Items);
        Assert.Equal(@"Users\k\Belgeler\Rapor_final.docx", f.RelativePath);
        Assert.Equal(FileState.Exists, f.State);
        var history = t.Q.GetNameHistory(f.Id);
        Assert.Equal(3, history.Count);
        Assert.Equal("Rapor.docx", history[0].Name);
        Assert.NotNull(history[0].To);
        Assert.Null(history[2].To);
        var events = t.Q.GetEvents(new EventQuery { FileId = f.Id, Ascending = true });
        Assert.Equal([FileEventKind.Created, FileEventKind.Renamed, FileEventKind.Moved], events.Select(e => e.Kind));
    }

    [Fact]
    public void SearchByOldFolderPartialNameExtensionSizeDateAndVolume()
    {
        using var t = new TestDb();
        var c = t.AddVolume(@"C:\", 1);
        var d = t.AddVolume(@"D:\", 2);
        t.Store.ApplyBatch(c.Id, [
            Ch.Created(c.Id, 1, @"Projeler\Alfa\butce.xlsx", 0, 5000),
            Ch.Created(c.Id, 2, @"Projeler\Alfa\notlar.txt", 1, 10),
            Ch.Renamed(c.Id, 1, @"Projeler\Alfa\butce.xlsx", @"Arsiv\2026\butce.xlsx", 100, kind: FileEventKind.Moved),
        ]);
        t.Store.ApplyBatch(d.Id, [Ch.Created(d.Id, 1, @"Yedek\butce_eski.xlsx", 2, 7000)]);

        // Old folder search finds the moved file.
        var byFolder = t.Q.Search(new SearchQuery { FolderText = @"C:\Projeler\Alfa" });
        Assert.Equal(2, byFolder.TotalCount);
        Assert.Contains(byFolder.Items, f => f.RelativePath == @"Arsiv\2026\butce.xlsx");

        Assert.Equal(2, t.Q.Search(new SearchQuery { NameText = "butce" }).TotalCount);
        Assert.Single(t.Q.Search(new SearchQuery { NameText = "butce", VolumeId = d.Id }).Items);
        Assert.Equal(2, t.Q.Search(new SearchQuery { Extension = ".XLSX" }).TotalCount);
        Assert.Single(t.Q.Search(new SearchQuery { Extension = "xlsx", MinSize = 6000 }).Items);
        Assert.Single(t.Q.Search(new SearchQuery { NameText = "no" }).Items); // short (<3 chars) uses LIKE
        Assert.Empty(t.Q.Search(new SearchQuery { NameText = "butce", To = Ch.T0.AddSeconds(-10) }).Items);
        Assert.Equal(2, t.Q.Search(new SearchQuery { NameText = "BUTCE", From = Ch.T0 }).TotalCount); // case-insensitive
        Assert.Empty(t.Q.Search(new SearchQuery { NameText = "butce", State = StateFilter.Deleted }).Items);
        // Turkish characters and quotes do not break FTS syntax.
        t.Store.ApplyBatch(c.Id, [Ch.Created(c.Id, 3, "Ödev \"şube\" ğİı.pdf", 3)]);
        Assert.Single(t.Q.Search(new SearchQuery { NameText = "\"şube\"" }).Items);
        Assert.Single(t.Q.Search(new SearchQuery { NameText = "Ödev" }).Items);
    }

    [Fact]
    public void FolderMoveRemapsTrackedDescendants()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        t.Store.ApplyBatch(v.Id, [
            Ch.Created(v.Id, 50, @"Belgeler\Tez", 0, dir: true),
            Ch.Created(v.Id, 51, @"Belgeler\Tez\bolum1.docx", 1),
            Ch.Created(v.Id, 52, @"Belgeler\Tez\Ekler\tablo.xlsx", 2),
            Ch.Created(v.Id, 53, @"Belgeler\TezNotlari.txt", 3),
            Ch.Renamed(v.Id, 50, @"Belgeler\Tez", @"Arsiv\Tez2026", 10, dir: true, kind: FileEventKind.RenamedAndMoved),
        ]);
        var tablo = t.Q.Search(new SearchQuery { NameText = "tablo" }).Items.Single();
        Assert.Equal(@"Arsiv\Tez2026\Ekler\tablo.xlsx", tablo.RelativePath);
        Assert.Equal(@"Belgeler\TezNotlari.txt", t.Q.Search(new SearchQuery { NameText = "TezNotlari" }).Items.Single().RelativePath);
        // Old folder still finds the child.
        Assert.Contains(t.Q.Search(new SearchQuery { FolderText = @"Belgeler\Tez\Ekler" }).Items, f => f.Id == tablo.Id);
        var folderEvents = t.Q.GetEvents(new EventQuery { VolumeId = v.Id, Folder = @"Belgeler\Tez" });
        Assert.Contains(folderEvents, e => e.Kind == FileEventKind.RenamedAndMoved && e.IsDirectory);
        Assert.Contains(folderEvents, e => e.Kind == FileEventKind.ParentMoved);
        // Non-recursive folder view only lists direct children.
        var direct = t.Q.GetEvents(new EventQuery { VolumeId = v.Id, Folder = @"Belgeler\Tez", IncludeSubfolders = false });
        Assert.DoesNotContain(direct, e => (e.NewPath ?? "").Contains("tablo"));
    }

    [Fact]
    public void DuplicateEventsFromDifferentSourcesAreMerged()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        var usn = Ch.Renamed(v.Id, 7, @"a\x.txt", @"a\y.txt", 5);
        var watcher = usn with { FileRef = 0, Source = EventSource.FileSystemWatcher, Usn = 0, TimeUtc = usn.TimeUtc.AddSeconds(1) };
        t.Store.ApplyBatch(v.Id, [Ch.Created(v.Id, 7, @"a\x.txt")]);
        var r1 = t.Store.ApplyBatch(v.Id, [usn]);
        var r2 = t.Store.ApplyBatch(v.Id, [watcher]);
        var r3 = t.Store.ApplyBatch(v.Id, [usn]); // replay of the same record
        Assert.Equal(1, r1.EventsWritten);
        Assert.Equal(1, r2.Skipped);
        Assert.Equal(1, r3.Skipped);
        Assert.Equal(2, t.Q.GetEvents(new EventQuery { VolumeId = v.Id }).Count);
    }

    [Fact]
    public void ModifiedEventsAreCoalesced()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        t.Store.ApplyBatch(v.Id, [Ch.Created(v.Id, 1, "log.csv"), Ch.Modified(v.Id, 1, "log.csv", 10), Ch.Modified(v.Id, 1, "log.csv", 60), Ch.Modified(v.Id, 1, "log.csv", 3000)]);
        var ev = t.Q.GetEvents(new EventQuery { VolumeId = v.Id, Ascending = true });
        Assert.Equal([FileEventKind.Created, FileEventKind.Modified, FileEventKind.Modified], ev.Select(e => e.Kind));
        Assert.Equal(Ch.T0.AddSeconds(60), ev[1].Time);
    }

    [Fact]
    public void SameNameRecreatedIsANewFile()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        t.Store.ApplyBatch(v.Id, [Ch.Created(v.Id, 0x0001_0000_0000_0010, @"x\a.txt"), Ch.Deleted(v.Id, 0x0001_0000_0000_0010, @"x\a.txt", 5),
            Ch.Created(v.Id, 0x0002_0000_0000_0010, @"x\a.txt", 10)]);
        var items = t.Q.Search(new SearchQuery { NameText = "a.txt" }).Items;
        Assert.Equal(2, items.Count);
        Assert.Contains(items, f => f.State == FileState.Deleted);
        Assert.Contains(items, f => f.State == FileState.Exists);
    }

    [Fact]
    public void RecycleAndRestoreAndEmpty()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        var bin = @"$Recycle.Bin\S-1\$RABC.jpg";
        t.Store.ApplyBatch(v.Id, [Ch.Created(v.Id, 9, @"F\a.jpg"), Ch.Renamed(v.Id, 9, @"F\a.jpg", bin, 5) with { Kind = FileEventKind.Recycled }]);
        var f = t.Q.Search(new SearchQuery { NameText = "a.jpg" }).Items.Single();
        Assert.Equal(FileState.InRecycleBin, f.State);
        Assert.Equal(@"F\a.jpg", f.RelativePath);
        Assert.Equal(bin, f.RecyclePath);
        Assert.Single(t.Q.GetDeletedFiles(0, 10, onlyRecycleBin: true));
        t.Store.ApplyBatch(v.Id, [Ch.Deleted(v.Id, 9, bin, 10) with { Detail = "recyclebin-emptied" }]);
        f = t.Q.GetFile(f.Id)!;
        Assert.Equal(FileState.Deleted, f.State);
        Assert.Equal(@"F\a.jpg", f.RelativePath); // last known real location kept
    }

    [Fact]
    public void CrossVolumeMoveIsCorrelated()
    {
        using var t = new TestDb();
        var c = t.AddVolume(@"C:\", 1);
        var e = t.AddVolume(@"E:\", 2);
        t.Store.ApplyBatch(c.Id, [Ch.Created(c.Id, 1, @"Desktop\video.mp4", 0, 1_000_000)]);
        t.Store.ApplyBatch(e.Id, [Ch.Created(e.Id, 77, @"Yedek\video.mp4", 100, 1_000_000)]);
        t.Store.ApplyBatch(c.Id, [Ch.Deleted(c.Id, 1, @"Desktop\video.mp4", 101)]);
        var src = t.Q.Search(new SearchQuery { NameText = "video", VolumeId = c.Id }).Items.Single();
        var dst = t.Q.Search(new SearchQuery { NameText = "video", VolumeId = e.Id }).Items.Single();
        Assert.Equal(FileState.MovedToOtherVolume, src.State);
        Assert.Equal(dst.Id, src.LinkedFileId);
        Assert.Equal(LinkKind.MovedFromOtherVolume, dst.LinkKind);
        Assert.Contains(t.Q.GetEvents(new EventQuery { FileId = src.Id }), x => x.Kind == FileEventKind.MovedToOtherVolume);
    }

    [Fact]
    public void PossibleCopyIsLinked()
    {
        using var t = new TestDb();
        var c = t.AddVolume(@"C:\", 1);
        t.Store.ApplyBatch(c.Id, [Ch.Created(c.Id, 1, @"A\x.zip", 0, 500), Ch.Created(c.Id, 2, @"B\x.zip", 10, 500)]);
        var copy = t.Q.Search(new SearchQuery { FolderText = "B" }).Items.Single();
        Assert.Equal(LinkKind.PossibleCopyOf, copy.LinkKind);
    }

    [Fact]
    public void CursorAndDirectoryMapPersistAtomically()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        var map = new DirectoryMap(5);
        map.Set(100, 5, "Users", false);
        t.Store.ReplaceDirectories(v.Id, map, new JournalCursor(42, 1000, 1000));
        map.Set(101, 100, "Yeni", true);
        map.Remove(100);
        t.Store.ApplyBatch(v.Id, [Ch.Created(v.Id, 101, @"?\Yeni", dir: true)], map, new JournalCursor(42, 2000, 1900));
        var rec = t.Store.GetVolume(v.Id)!;
        Assert.Equal(42UL, rec.JournalId);
        Assert.Equal(2000, rec.NextUsn);
        Assert.Equal(1900, rec.ResumeUsn);
        Assert.True(rec.DirsReady);
        var loaded = t.Store.LoadDirectories(v.Id, 5);
        Assert.Equal(1, loaded.Count);
        Assert.True(loaded.TryGet(101, out var e) && e.Name == "Yeni");
        // Large FRN values (sign bit set) survive the round trip.
        var big = new DirectoryMap(5);
        big.Set(0xFFFF_0000_0000_0001, 5, "x", false);
        t.Store.ReplaceDirectories(v.Id, big, new JournalCursor(0xF000_0000_0000_0000, 1, 1));
        Assert.True(t.Store.LoadDirectories(v.Id, 5).Contains(0xFFFF_0000_0000_0001));
        Assert.Equal(0xF000_0000_0000_0000UL, t.Store.GetVolume(v.Id)!.JournalId);
    }

    [Fact]
    public void VolumeRecognisedAfterDriveLetterChange()
    {
        using var t = new TestDb();
        var first = t.AddVolume(@"E:\", 0x1234);
        var again = t.AddVolume(@"F:\", 0x1234);
        Assert.Equal(first.Id, again.Id);
        Assert.Equal(@"F:\", again.MountPoint);
        var other = t.AddVolume(@"E:\", 0x9999);
        Assert.NotEqual(first.Id, other.Id);
        Assert.Equal(2, t.Q.GetVolumes().Count);
    }

    [Fact]
    public void GapsAreStoredAndQueried()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        t.Store.AddGap(v.Id, Ch.T0, Ch.T0.AddHours(2), "journal_reset");
        Assert.Single(t.Q.GetGaps(v.Id));
        Assert.Single(t.Q.GetGapsBetween(v.Id, Ch.T0.AddHours(1), Ch.T0.AddHours(5)));
        Assert.Empty(t.Q.GetGapsBetween(v.Id, Ch.T0.AddHours(3), Ch.T0.AddHours(5)));
    }

    [Fact]
    public void RetentionAndPrivacyDeletion()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        t.Store.ApplyBatch(v.Id, [
            Ch.Created(v.Id, 1, @"Gizli\a.txt") with { TimeUtc = old },
            Ch.Deleted(v.Id, 1, @"Gizli\a.txt", 0) with { TimeUtc = old.AddDays(1) },
            Ch.Created(v.Id, 2, @"Gizli\Alt\b.txt", 1) with { TimeUtc = DateTime.UtcNow },
            Ch.Created(v.Id, 3, @"Acik\c.txt", 2) with { TimeUtc = DateTime.UtcNow },
        ]);
        var m = new TraceMaintenance(t.Db);
        Assert.True(m.ApplyRetention(30) > 0);
        Assert.Empty(t.Q.Search(new SearchQuery { NameText = "a.txt" }).Items);
        Assert.Equal(2, t.Q.Search(new SearchQuery()).TotalCount);
        Assert.Equal(1, m.DeleteHistoryUnder(v.Id, @"Gizli"));
        Assert.Single(t.Q.Search(new SearchQuery()).Items);
        Assert.Empty(t.Q.GetEvents(new EventQuery { VolumeId = v.Id, Folder = "Gizli" }));
        m.DeleteAllHistory();
        Assert.Empty(t.Q.Search(new SearchQuery()).Items);
        Assert.Single(t.Q.GetVolumes());
    }

    [Fact]
    public void ExportProducesCsvAndJson()
    {
        using var t = new TestDb();
        var v = t.AddVolume();
        t.Store.ApplyBatch(v.Id, [Ch.Created(v.Id, 1, @"a;b\ç.txt"), Ch.Renamed(v.Id, 1, @"a;b\ç.txt", @"a;b\d.txt", 5)]);
        var m = new TraceMaintenance(t.Db);
        var csv = Path.Combine(t.Folder, "e.csv");
        Assert.Equal(2, m.ExportEventsCsv(csv));
        var text = File.ReadAllText(csv);
        Assert.Contains("\"C:\\a;b\\ç.txt\"", text);
        var json = Path.Combine(t.Folder, "f.json");
        Assert.Equal(1, m.ExportFilesJson(json));
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(json));
        Assert.Equal(2, doc.RootElement.GetProperty("files")[0].GetProperty("locations").GetArrayLength());
    }

    [Fact]
    public void CommandsQueue()
    {
        using var t = new TestDb();
        var id = t.Store.EnqueueCommand("rescan", "1");
        var pending = t.Store.TakePendingCommands();
        Assert.Single(pending);
        Assert.Empty(t.Store.TakePendingCommands());
        t.Store.CompleteCommand(id, "ok");
        Assert.Equal(("rescan", "ok", true), t.Q.GetCommand(id)!.Value);
    }
}
