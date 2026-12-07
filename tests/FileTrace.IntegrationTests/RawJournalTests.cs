using FileTrace.Platform.Windows;

namespace FileTrace.IntegrationTests;

/// <summary>Checks the raw Windows journal access layer directly, without the engine.</summary>
public class RawJournalTests(ITestOutputHelper output)
{
    [Fact]
    public void RootReferenceMatchesParentOfTopLevelItems()
    {
        Requires.RealDisks();
        using var disk = VirtualDisk.Create("ntfs", "FTITRAW");
        var info = new WindowsPlatform().GetVolumes().Single(v => v.Label == "FTITRAW");
        output.WriteLine($"volume {info.GuidPath} mount={info.MountPoint} key={info.VolumeKey}");
        using var vol = new WindowsUsnVolume(info);
        var journal = vol.Query() ?? vol.Create(32 * 1024 * 1024, 4 * 1024 * 1024);
        output.WriteLine($"root=0x{vol.RootRef:X16} journal={journal.JournalId} first={journal.FirstUsn} next={journal.NextUsn}");

        Directory.CreateDirectory(disk.Root + "UstKlasor");
        var dirId = WindowsUsnVolume.GetFileId(disk.Root + "UstKlasor");
        output.WriteLine($"UstKlasor id=0x{dirId:X16}");

        var seen = new List<string>();
        var res = vol.Read(journal.NextUsn, journal.JournalId, wait: false);
        foreach (var r in res.Records)
            seen.Add($"usn={r.Usn} frn=0x{r.FileRef:X16} parent=0x{r.ParentRef:X16} {r.Reason} '{r.Name}'");
        foreach (var e in vol.EnumerateMft(directoriesOnly: true, CancellationToken.None).Take(40))
            seen.Add($"mft frn=0x{e.FileRef:X16} parent=0x{e.ParentRef:X16} '{e.Name}'");
        foreach (var s in seen) output.WriteLine(s);

        var rec = res.Records.First(r => r.Name == "UstKlasor");
        Assert.True(rec.ParentRef == vol.RootRef, $"parent 0x{rec.ParentRef:X16} != root 0x{vol.RootRef:X16}\n" + string.Join("\n", seen));
        Assert.Equal(dirId, rec.FileRef);
    }
}
