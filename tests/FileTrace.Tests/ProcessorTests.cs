using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Core.Usn;

namespace FileTrace.Tests;

public class ProcessorTests
{
    private readonly FakeNtfsVolume _vol = new();
    private readonly ulong _docs, _projects;
    private readonly DirectoryMap _map;

    public ProcessorTests()
    {
        var users = _vol.Preexisting(FakeNtfsVolume.Root, "Users", true);
        _docs = _vol.Preexisting(users, "Belgeler", true);
        _projects = _vol.Preexisting(users, "Projeler", true);
        _map = new DirectoryMap(FakeNtfsVolume.Root);
        foreach (var e in _vol.Enumerate(true)) _map.Set(e.FileRef, e.ParentRef, e.Name, false);
    }

    private List<FileChange> Run(UsnChangeProcessor p)
    {
        var res = _vol.Read(_vol.FirstUsn, _vol.JournalId, false, () => false);
        var list = new List<FileChange>();
        var start = _vol.FirstUsn;
        foreach (var r in res.Records) p.Process(r, list);
        return list;
    }

    [Fact]
    public void CreateEmitsSingleCreatedEventWithFullPath()
    {
        _vol.Create(_docs, "rapor.docx");
        var p = new UsnChangeProcessor(1, _map);
        var changes = Run(p);
        var c = Assert.Single(changes);
        Assert.Equal(FileEventKind.Created, c.Kind);
        Assert.Equal(@"Users\Belgeler\rapor.docx", c.NewPath);
        Assert.Equal(Confidence.High, c.Confidence);
    }

    [Fact]
    public void RenamePairsOldAndNewName()
    {
        var f = _vol.Preexisting(_docs, "eski.txt", false);
        _vol.Rename(f, _docs, "yeni.txt");
        var c = Assert.Single(Run(new UsnChangeProcessor(1, _map)));
        Assert.Equal(FileEventKind.Renamed, c.Kind);
        Assert.Equal(@"Users\Belgeler\eski.txt", c.OldPath);
        Assert.Equal(@"Users\Belgeler\yeni.txt", c.NewPath);
        Assert.Equal(f, c.FileRef);
    }

    [Fact]
    public void MoveAndRenameMoveAreDistinguished()
    {
        var a = _vol.Preexisting(_docs, "a.pdf", false);
        var b = _vol.Preexisting(_docs, "b.pdf", false);
        _vol.Rename(a, _projects, "a.pdf");
        _vol.Rename(b, _projects, "b2.pdf");
        var changes = Run(new UsnChangeProcessor(1, _map));
        Assert.Equal(2, changes.Count);
        Assert.Equal(FileEventKind.Moved, changes[0].Kind);
        Assert.Equal(@"Users\Projeler\a.pdf", changes[0].NewPath);
        Assert.Equal(FileEventKind.RenamedAndMoved, changes[1].Kind);
        Assert.Equal(@"Users\Belgeler\b.pdf", changes[1].OldPath);
    }

    [Fact]
    public void MultipleRenamesInOneSessionProduceChain()
    {
        var f = _vol.Preexisting(_docs, "1.txt", false);
        // Rename twice without CLOSE in between (same open handle). Reasons accumulate.
        var recs = new[]
        {
            new UsnRecord(f, _docs, 1, DateTime.UtcNow, UsnReason.RenameOldName, 0x20, "1.txt"),
            new UsnRecord(f, _docs, 2, DateTime.UtcNow, UsnReason.RenameOldName | UsnReason.RenameNewName, 0x20, "2.txt"),
            new UsnRecord(f, _docs, 3, DateTime.UtcNow, UsnReason.RenameOldName | UsnReason.RenameNewName, 0x20, "2.txt"),
            new UsnRecord(f, _docs, 4, DateTime.UtcNow, UsnReason.RenameOldName | UsnReason.RenameNewName, 0x20, "3.txt"),
            new UsnRecord(f, _docs, 5, DateTime.UtcNow, UsnReason.RenameOldName | UsnReason.RenameNewName | UsnReason.Close, 0x20, "3.txt"),
        };
        var p = new UsnChangeProcessor(1, _map);
        var list = new List<FileChange>();
        foreach (var r in recs) p.Process(r, list);
        Assert.Equal(2, list.Count);
        Assert.EndsWith("1.txt", list[0].OldPath);
        Assert.EndsWith("2.txt", list[0].NewPath);
        Assert.EndsWith("2.txt", list[1].OldPath);
        Assert.EndsWith("3.txt", list[1].NewPath);
    }

    [Fact]
    public void FolderRenameUpdatesChildPaths()
    {
        var sub = _vol.Create(_docs, "Tez", isDir: true);
        _vol.Rename(sub, _projects, "Tez2026");
        var f = _vol.Create(sub, "bolum1.docx");
        var changes = Run(new UsnChangeProcessor(1, _map));
        Assert.Equal(FileEventKind.Created, changes[0].Kind);
        Assert.True(changes[0].IsDirectory);
        Assert.Equal(FileEventKind.RenamedAndMoved, changes[1].Kind);
        Assert.Equal(@"Users\Belgeler\Tez", changes[1].OldPath);
        Assert.Equal(@"Users\Projeler\Tez2026", changes[1].NewPath);
        Assert.Equal(@"Users\Projeler\Tez2026\bolum1.docx", changes[2].NewPath);
        Assert.True(_map.TryResolve(sub, out var p) && p == @"Users\Projeler\Tez2026");
    }

    [Fact]
    public void TransientFilesAreDropped()
    {
        _vol.Transient(_docs, "~$gecici.docx");
        _vol.Transient(_docs, "x.tmp");
        Assert.Empty(Run(new UsnChangeProcessor(1, _map)));
    }

    [Fact]
    public void CreateThenRenameInSameSessionCollapsesToCreatedAtFinalPath()
    {
        var frn = _vol.NewRef();
        var recs = new[]
        {
            new UsnRecord(frn, _docs, 1, DateTime.UtcNow, UsnReason.FileCreate, 0x20, "~WRD0001.tmp"),
            new UsnRecord(frn, _docs, 2, DateTime.UtcNow, UsnReason.FileCreate | UsnReason.DataExtend, 0x20, "~WRD0001.tmp"),
            new UsnRecord(frn, _docs, 3, DateTime.UtcNow, UsnReason.FileCreate | UsnReason.DataExtend | UsnReason.RenameOldName, 0x20, "~WRD0001.tmp"),
            new UsnRecord(frn, _docs, 4, DateTime.UtcNow, UsnReason.FileCreate | UsnReason.DataExtend | UsnReason.RenameOldName | UsnReason.RenameNewName, 0x20, "tez.docx"),
            new UsnRecord(frn, _docs, 5, DateTime.UtcNow, UsnReason.FileCreate | UsnReason.DataExtend | UsnReason.RenameNewName | UsnReason.Close, 0x20, "tez.docx"),
        };
        var p = new UsnChangeProcessor(1, _map);
        var list = new List<FileChange>();
        foreach (var r in recs) p.Process(r, list);
        var c = Assert.Single(list);
        Assert.Equal(FileEventKind.Created, c.Kind);
        Assert.Equal(@"Users\Belgeler\tez.docx", c.NewPath);
    }

    [Fact]
    public void ModifyAndDelete()
    {
        var f = _vol.Preexisting(_docs, "veri.csv", false);
        _vol.Modify(f);
        _vol.Delete(f);
        var changes = Run(new UsnChangeProcessor(1, _map));
        Assert.Equal([FileEventKind.Modified, FileEventKind.Deleted], changes.Select(c => c.Kind));
        Assert.Equal(@"Users\Belgeler\veri.csv", changes[1].OldPath);
    }

    [Fact]
    public void RecycleBinMoveRestoreAndEmpty()
    {
        var bin = _vol.Preexisting(FakeNtfsVolume.Root, "$Recycle.Bin", true);
        var sid = _vol.Preexisting(bin, "S-1-5-21-1", true);
        _map.Set(bin, FakeNtfsVolume.Root, "$Recycle.Bin", false);
        _map.Set(sid, bin, "S-1-5-21-1", false);
        var f = _vol.Preexisting(_docs, "foto.jpg", false);
        var g = _vol.Preexisting(_docs, "liste.txt", false);
        _vol.Rename(f, sid, "$RAB12CD.jpg");
        _vol.Create(sid, "$IAB12CD.jpg");
        _vol.Rename(f, _docs, "foto.jpg");
        _vol.Rename(g, sid, "$RXY.txt");
        _vol.Delete(g);
        var changes = Run(new UsnChangeProcessor(1, _map));
        Assert.Equal([FileEventKind.Recycled, FileEventKind.Restored, FileEventKind.Recycled, FileEventKind.Deleted], changes.Select(c => c.Kind));
        Assert.Equal(@"Users\Belgeler\foto.jpg", changes[0].OldPath);
        Assert.Equal(@"$Recycle.Bin\S-1-5-21-1\$RAB12CD.jpg", changes[0].NewPath);
        Assert.Equal("recyclebin-emptied", changes[3].Detail);
    }

    [Fact]
    public void ExcludedFoldersAreFiltered()
    {
        var win = _vol.Create(FakeNtfsVolume.Root, "Windows", true);
        _vol.Create(win, "x.dll");
        _vol.Create(_docs, "kalsin.txt");
        _vol.Create(_docs, "trace.etl");
        var filter = new PathFilter([@"C:\Windows"], ["etl"]);
        var changes = Run(new UsnChangeProcessor(1, _map, @"C:\", filter));
        Assert.Single(changes);
        Assert.EndsWith("kalsin.txt", changes[0].NewPath);
    }

    [Fact]
    public void UnknownParentGivesLowConfidence()
    {
        var p = new UsnChangeProcessor(1, _map);
        var list = new List<FileChange>();
        p.Process(new UsnRecord(999, 12345, 1, DateTime.UtcNow, UsnReason.FileCreate | UsnReason.Close, 0x20, "x.txt"), list);
        Assert.Equal(Confidence.Low, list[0].Confidence);
        Assert.StartsWith("?", list[0].NewPath);
    }

    [Fact]
    public void HistoryReplayRewindsDirectoryMap()
    {
        // State at window start: Users\Belgeler\Arsiv. In the window: Arsiv renamed to Arsiv2 and a new dir created.
        var arsiv = _vol.Preexisting(_docs, "Arsiv", true);
        var f = _vol.Preexisting(arsiv, "a.txt", false);
        _vol.Rename(f, arsiv, "b.txt");                 // must resolve to ...\Arsiv\a.txt -> ...\Arsiv\b.txt
        _vol.Rename(arsiv, _projects, "Arsiv2");
        var newDir = _vol.Create(_projects, "Yeni", true);
        var records = _vol.Read(_vol.FirstUsn, _vol.JournalId, false, () => false).Records;

        // Map "now" (as an MFT enumeration would return it).
        var map = new DirectoryMap(FakeNtfsVolume.Root);
        foreach (var e in _vol.Enumerate(true)) map.Set(e.FileRef, e.ParentRef, e.Name, false);
        Assert.True(map.Contains(newDir));

        var replay = new HistoryReplay();
        foreach (var r in records) replay.Observe(r);
        replay.Rewind(map);
        Assert.False(map.Contains(newDir));
        Assert.True(map.TryResolve(arsiv, out var p0) && p0 == @"Users\Belgeler\Arsiv");

        var proc = new UsnChangeProcessor(1, map, source: EventSource.HistoryImport, confidence: Confidence.Medium);
        var list = new List<FileChange>();
        foreach (var r in records) proc.Process(r, list);
        Assert.Equal(@"Users\Belgeler\Arsiv\a.txt", list[0].OldPath);
        Assert.Equal(@"Users\Belgeler\Arsiv\b.txt", list[0].NewPath);
        Assert.Equal(@"Users\Projeler\Arsiv2", list[1].NewPath);
        Assert.True(map.TryResolve(arsiv, out var p1) && p1 == @"Users\Projeler\Arsiv2");
        Assert.All(list, c => Assert.Equal(EventSource.HistoryImport, c.Source));
    }

    [Fact]
    public void SuppressionSkipsAlreadyCommittedRecords()
    {
        var f = _vol.Preexisting(_docs, "a.txt", false);
        _vol.Rename(f, _docs, "b.txt");
        var all = _vol.Read(_vol.FirstUsn, _vol.JournalId, false, () => false).Records;
        _vol.Rename(f, _docs, "c.txt");
        var p = new UsnChangeProcessor(1, _map) { SuppressBeforeUsn = all[^1].Usn + 1 };
        var changes = Run(p);
        var c = Assert.Single(changes);
        Assert.EndsWith("c.txt", c.NewPath);
    }
}
