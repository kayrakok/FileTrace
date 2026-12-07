using FileTrace.Core;
using FileTrace.Core.Model;
using FileTrace.Core.RecycleBin;
using FileTrace.Core.Settings;
using FileTrace.Engine;

namespace FileTrace.Tests;

public class MiscCoreTests
{
    [Fact]
    public void RecycleBinV2RoundTrip()
    {
        var t = new DateTime(2026, 5, 6, 7, 8, 9, DateTimeKind.Utc);
        var info = RecycleBinInfoParser.Parse(RecycleBinInfoParser.BuildV2(12345, t, @"D:\Fotoğraflar\tatil.jpg"));
        Assert.Equal(2, info.Version);
        Assert.Equal(12345, info.OriginalSize);
        Assert.Equal(t, info.DeletedUtc);
        Assert.Equal(@"D:\Fotoğraflar\tatil.jpg", info.OriginalPath);
    }

    [Fact]
    public void RecycleBinV1()
    {
        var t = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var info = RecycleBinInfoParser.Parse(RecycleBinInfoParser.BuildV1(7, t, @"C:\a\b.txt"));
        Assert.Equal(1, info.Version);
        Assert.Equal(@"C:\a\b.txt", info.OriginalPath);
    }

    [Fact]
    public void RecycleBinRejectsGarbage()
    {
        Assert.Throws<FormatException>(() => RecycleBinInfoParser.Parse(new byte[30]));
    }

    [Theory]
    [InlineData(@"Users\a\b.TXT", "txt")]
    [InlineData(@"Users\a\.gitignore", "")]
    [InlineData(@"arsiv.tar.gz", "gz")]
    [InlineData(@"README", "")]
    public void Extension(string path, string ext) => Assert.Equal(ext, PathUtil.GetExtension(path));

    [Fact]
    public void PathHelpers()
    {
        Assert.Equal((@"D:\", @"Belgeler\Proje"), PathUtil.SplitRoot(@"d:\Belgeler\Proje\"));
        Assert.Equal(((string?)null, @"Belgeler"), PathUtil.SplitRoot(@"\Belgeler"));
        Assert.True(PathUtil.IsUnder(@"A\B\c.txt", @"a\b"));
        Assert.False(PathUtil.IsUnder(@"A\BC\c.txt", @"A\B"));
        Assert.Equal(@"X\Y\c.txt", PathUtil.ReplacePrefix(@"A\B\c.txt", @"A\B", @"X\Y"));
        Assert.True(PathUtil.IsInRecycleBin(@"$RECYCLE.BIN\S-1\$R1.txt"));
        Assert.Equal(@"$Recycle.Bin\S\$IAB.txt", PathUtil.RecycleInfoPathFor(@"$Recycle.Bin\S\$RAB.txt"));
    }

    [Fact]
    public void FilterMatchesFragmentsAbsoluteAndPatterns()
    {
        var f = new PathFilter([@"C:\Windows", @"AppData\Local\Temp"], ["tmp", "~$*"]);
        Assert.True(f.IsExcluded(@"C:\", @"Windows\System32\x.dll"));
        Assert.False(f.IsExcluded(@"D:\", @"Windows\x.dll"));
        Assert.True(f.IsExcluded(@"D:\", @"Users\a\AppData\Local\Temp\x.txt"));
        Assert.True(f.IsExcluded(@"D:\", @"Users\a\file.TMP"));
        Assert.True(f.IsExcluded(@"D:\", @"Users\a\~$rapor.docx"));
        Assert.False(f.IsExcluded(@"D:\", @"Users\a\rapor.docx"));
        Assert.False(f.IsExcluded(@"D:\", @"Users\a\tmp", isDirectory: true));
    }

    [Fact]
    public void SettingsPersistAndSanitize()
    {
        var dir = Directory.CreateTempSubdirectory("ft-settings").FullName;
        var file = Path.Combine(dir, "settings.json");
        var s = new EngineSettings { RetentionDays = -5, HashMaxSizeMb = 99999, ExcludedFolders = [@"C:\X", @"c:\x", " "] };
        s.Sanitize().Save(file);
        var loaded = EngineSettings.Load(file);
        Assert.Equal(0, loaded.RetentionDays);
        Assert.Equal(4096, loaded.HashMaxSizeMb);
        Assert.Single(loaded.ExcludedFolders);
        File.WriteAllText(file, "{bozuk json");
        Assert.Equal(365, EngineSettings.Load(file).RetentionDays);
    }

    [Fact]
    public void SnapshotDiffDetectsMoveRenameDeleteCreateModify()
    {
        var before = new Dictionary<string, (long, long, bool)>(StringComparer.OrdinalIgnoreCase)
        {
            [@"A"] = (0, 1, true),
            [@"A\a.jpg"] = (100, 10, false),
            [@"A\b.jpg"] = (200, 20, false),
            [@"A\c.txt"] = (5, 30, false),
            [@"A\d.txt"] = (6, 40, false),
        };
        var after = new Dictionary<string, (long, long, bool)>(StringComparer.OrdinalIgnoreCase)
        {
            [@"A"] = (0, 1, true),
            [@"B"] = (0, 2, true),
            [@"B\a.jpg"] = (100, 10, false),      // moved
            [@"A\b2.jpg"] = (200, 20, false),     // renamed
            [@"A\d.txt"] = (60, 41, false),       // modified
            [@"A\e.txt"] = (1, 50, false),        // created
        };
        var changes = SnapshotDiff.Compare(1, before, after, DateTime.UtcNow);
        Assert.Contains(changes, c => c.Kind == FileEventKind.Moved && c.OldPath == @"A\a.jpg" && c.NewPath == @"B\a.jpg");
        Assert.Contains(changes, c => c.Kind == FileEventKind.Renamed && c.NewPath == @"A\b2.jpg");
        Assert.Contains(changes, c => c.Kind == FileEventKind.Deleted && c.OldPath == @"A\c.txt");
        Assert.Contains(changes, c => c.Kind == FileEventKind.Created && c.NewPath == @"A\e.txt");
        Assert.Contains(changes, c => c.Kind == FileEventKind.Created && c.NewPath == "B" && c.IsDirectory);
        Assert.Contains(changes, c => c.Kind == FileEventKind.Modified && c.NewPath == @"A\d.txt");
        Assert.All(changes, c => Assert.Equal(Confidence.Medium, c.Confidence));
    }
}
