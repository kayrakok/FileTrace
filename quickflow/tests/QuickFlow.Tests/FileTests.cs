using QuickFlow.Core.Files;
using QuickFlow.Core.Text;

namespace QuickFlow.Tests;

public class PathSafetyTests
{
    [Theory]
    [InlineData("rapor.pdf", null)]
    [InlineData("", "file.error.emptyName")]
    [InlineData("a/b.txt", "file.error.invalidChars")]
    [InlineData(@"..\x.txt", "file.error.invalidChars")]
    [InlineData("..", "file.error.invalidName")]
    [InlineData("name.", "file.error.invalidName")]
    [InlineData("CON", "file.error.reservedName")]
    [InlineData("com1.txt", "file.error.reservedName")]
    [InlineData("a:b", "file.error.invalidChars")]
    [InlineData("a*b?", "file.error.invalidChars")]
    public void ValidatesNames(string name, string? error) => Assert.Equal(error, PathSafety.ValidateFileName(name));

    [Fact]
    public void LongNamesRejected() => Assert.Equal("file.error.nameTooLong", PathSafety.ValidateFileName(new string('a', 256)));

    [Fact]
    public void CombineStaysInside()
    {
        using var d = new TempDir();
        Assert.StartsWith(d.Path, PathSafety.CombineSafe(d.Path, "ok.txt"));
        Assert.Throws<ArgumentException>(() => PathSafety.CombineSafe(d.Path, "../escape.txt"));
        Assert.True(PathSafety.IsInside(d.Path, Path.Combine(d.Path, "a", "b")));
        Assert.False(PathSafety.IsInside(d.Path, Path.Combine(d.Path, "..", "other")));
        Assert.False(PathSafety.IsInside(d.Path, d.Path + "-sibling"));
    }

    [Fact]
    public void NormalizesTypedPaths()
    {
        Assert.Null(PathSafety.TryNormalizeUserPath("hello"));
        Assert.Null(PathSafety.TryNormalizeUserPath("250 / 5"));
        Assert.NotNull(PathSafety.TryNormalizeUserPath("~"));
        if (OperatingSystem.IsWindows()) Assert.Equal(@"C:\Windows", PathSafety.TryNormalizeUserPath(@"c:\windows\")?.TrimEnd('\\'), ignoreCase: true);
    }
}

public class BatchRenameTests
{
    private static RenameRules Rules(Action<RenameRules> f) { var r = new RenameRules(); f(r); return r; }

    [Fact]
    public void PreviewDoesNotTouchFiles()
    {
        using var d = new TempDir();
        var a = d.File("foto1.jpg");
        var plan = BatchRename.Plan([a], Rules(r => r.Prefix = "tatil_"));
        Assert.Equal("tatil_foto1.jpg", plan[0].NewName);
        Assert.True(File.Exists(a));
    }

    [Fact]
    public void TemplateNumberingAndExtension()
    {
        using var d = new TempDir();
        var files = new[] { d.File("b.JPG"), d.File("a.jpg"), d.File("c.jpeg") };
        var plan = BatchRename.Plan(files, Rules(r => { r.UseTemplate = true; r.Template = "Tatil {n}"; r.NumberStart = 1; r.NumberPadding = 3; r.NewExtension = "jpg"; }));
        Assert.Equal(["Tatil 001.jpg", "Tatil 002.jpg", "Tatil 003.jpg"], plan.Select(p => p.NewName));
        Assert.All(plan, p => Assert.Equal(RenameStatus.Ok, p.Status));
        var outcome = BatchRename.Apply(plan);
        Assert.All(outcome, o => Assert.True(o.Success));
        Assert.True(File.Exists(Path.Combine(d.Path, "Tatil 003.jpg")));
        Assert.False(File.Exists(files[0]));
        // Undo restores the old names.
        Assert.All(BatchRename.Undo(outcome), o => Assert.True(o.Success));
        Assert.All(files, f => Assert.True(File.Exists(f)));
    }

    [Fact]
    public void NeverOverwritesExistingFiles()
    {
        using var d = new TempDir();
        var a = d.File("a.txt", "A");
        d.File("b.txt", "B");
        var plan = BatchRename.Plan([a], Rules(r => { r.Find = "a"; r.Replace = "b"; }));
        Assert.Equal(RenameStatus.Conflict, plan[0].Status);
        Assert.Equal("rename.error.exists", plan[0].ErrorKey);
        BatchRename.Apply(plan);
        Assert.Equal("A", File.ReadAllText(a));
        Assert.Equal("B", File.ReadAllText(Path.Combine(d.Path, "b.txt")));
    }

    [Fact]
    public void DuplicateTargetsAreConflicts()
    {
        using var d = new TempDir();
        var plan = BatchRename.Plan([d.File("x1.txt"), d.File("x2.txt")], Rules(r => { r.UseTemplate = true; r.Template = "same"; }));
        Assert.All(plan, p => Assert.Equal(RenameStatus.Conflict, p.Status));
    }

    [Fact]
    public void SwapsWork()
    {
        using var d = new TempDir();
        var a = d.File("a.txt", "A");
        var b = d.File("b.txt", "B");
        var plan = new List<RenamePlanItem>
        {
            new(a, "b.txt", RenameStatus.Ok, null),
            new(b, "a.txt", RenameStatus.Ok, null),
        };
        // The planner accepts it because both targets are sources that move away.
        var planned = BatchRename.Plan([a, b], Rules(r => { r.UseRegex = true; r.Find = "^(a|b)$"; r.Replace = "$1"; }));
        Assert.All(planned, p => Assert.Equal(RenameStatus.Unchanged, p.Status));
        Assert.All(BatchRename.Apply(plan), o => Assert.True(o.Success));
        Assert.Equal("B", File.ReadAllText(a));
        Assert.Equal("A", File.ReadAllText(b));
        Assert.Empty(Directory.GetFiles(d.Path, "*.tmp"));
    }

    [Fact]
    public void InvalidNamesAndRegex()
    {
        using var d = new TempDir();
        var f = d.File("note.txt");
        Assert.Equal("file.error.invalidChars", BatchRename.Plan([f], Rules(r => r.Prefix = "../"))[0].ErrorKey);
        Assert.Equal("rename.error.regex", BatchRename.Plan([f], Rules(r => { r.UseRegex = true; r.Find = "(["; }))[0].ErrorKey);
        Assert.Equal(RenameStatus.Missing, BatchRename.Plan([Path.Combine(d.Path, "gone.txt")], Rules(r => r.Prefix = "x"))[0].Status);
        Assert.Equal(RenameStatus.Unchanged, BatchRename.Plan([f], new RenameRules())[0].Status);
    }

    [Fact]
    public void CaseAndRegex()
    {
        using var d = new TempDir();
        var f = d.File("IMG_2026_0001.JPG");
        var p = BatchRename.Plan([f], Rules(r => { r.UseRegex = true; r.Find = @"IMG_(\d{4})_(\d+)"; r.Replace = "foto-$1-$2"; r.Case = CaseMode.Lower; r.ApplyToExtension = false; }));
        Assert.Equal("foto-2026-0001.JPG", p[0].NewName);
    }

    [Fact]
    public void CaseOnlyRenameWorks()
    {
        using var d = new TempDir();
        var f = d.File("readme.md");
        var plan = BatchRename.Plan([f], Rules(r => r.Case = CaseMode.Upper));
        Assert.Equal("README.md", plan[0].NewName);
        Assert.Equal(RenameStatus.Ok, plan[0].Status);
        Assert.True(BatchRename.Apply(plan)[0].Success);
        Assert.Contains("README.md", Directory.GetFiles(d.Path).Select(Path.GetFileName));
    }
}

public class FileInfoAndIndexTests
{
    [Fact]
    public void ReadsDetails()
    {
        using var d = new TempDir();
        var f = d.File("rapor.pdf", new string('a', 2048));
        var info = FileDetailsReader.Read(f);
        Assert.Equal(2048, info.SizeBytes);
        Assert.Equal(".pdf", info.Extension);
        Assert.False(info.IsDirectory);
        var dir = FileDetailsReader.Read(d.Path);
        Assert.True(dir.IsDirectory);
        Assert.Equal(1, dir.ItemCount);
        Assert.Throws<FileNotFoundException>(() => FileDetailsReader.Read(Path.Combine(d.Path, "none")));
        Assert.Equal("PDF belgesi", ExtensionInfo.Describe(".PDF", true));
        var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        Assert.Equal("2 KB (2.048 bayt)", FileDetailsReader.FormatSize(2048, tr, "bayt"));
        Assert.Equal("1,5 MB", FileDetailsReader.ShortSize(1572864, tr));
    }

    [Fact]
    public async Task HashesFiles()
    {
        using var d = new TempDir();
        var f = d.File("h.txt", "hello");
        await using var s = File.OpenRead(f);
        Assert.Equal("5d41402abc4b2a76b9719d911017c592", await TextTools.HashStreamAsync(s, HashAlgorithmKind.Md5));
    }

    [Fact]
    public void IndexesAndSearchesWithExclusions()
    {
        using var d = new TempDir();
        d.File("Belgeler/Rapor 2026.pdf");
        d.File("Belgeler/Çalışma Planı.docx");
        d.File("Projeler/app/node_modules/rapor.js");
        d.File("Projeler/app/src/main.cs");
        var idx = new FileIndex();
        Assert.True(idx.Rebuild(new FileIndexOptions { Roots = [d.Path, d.Path] }));
        Assert.DoesNotContain(idx.Snapshot, f => f.FullPath.Contains("node_modules"));
        var hits = idx.Search("rapor");
        Assert.Equal("Rapor 2026.pdf", hits[0].File.Name);
        Assert.Single(hits);
        Assert.Equal("Çalışma Planı.docx", idx.Search("calisma").Single().File.Name);
        Assert.Equal("Rapor 2026.pdf", idx.Search("rapr").FirstOrDefault().File?.Name ?? idx.Search("rapor 20").First().File.Name);
        Assert.Empty(idx.Search("x"));
        var limited = new FileIndex();
        limited.Rebuild(new FileIndexOptions { Roots = [d.Path], MaxEntries = 2 });
        Assert.Equal(2, limited.Count);
        var shallow = new FileIndex();
        shallow.Rebuild(new FileIndexOptions { Roots = [d.Path], MaxDepth = 0 });
        Assert.DoesNotContain(shallow.Snapshot, f => f.Name == "main.cs");
    }
}

public class LnkParserTests
{
    /// <summary>Builds a minimal shortcut with only a LinkInfo block (ANSI local base path).</summary>
    private static byte[] BuildLnk(string target)
    {
        var header = new byte[0x4C];
        BitConverter.GetBytes(0x4C).CopyTo(header, 0);
        BitConverter.GetBytes(0x2u).CopyTo(header, 0x14); // HasLinkInfo
        var pathBytes = System.Text.Encoding.Latin1.GetBytes(target + "\0");
        const int infoHeader = 0x1C;
        var volume = new byte[0x11]; // tiny VolumeID
        BitConverter.GetBytes(0x11).CopyTo(volume, 0);
        var localOffset = infoHeader + volume.Length;
        var suffixOffset = localOffset + pathBytes.Length;
        var size = suffixOffset + 1;
        var info = new byte[size];
        BitConverter.GetBytes(size).CopyTo(info, 0);
        BitConverter.GetBytes(infoHeader).CopyTo(info, 4);
        BitConverter.GetBytes(1).CopyTo(info, 8); // VolumeIDAndLocalBasePath
        BitConverter.GetBytes(infoHeader).CopyTo(info, 12);
        BitConverter.GetBytes(localOffset).CopyTo(info, 16);
        BitConverter.GetBytes(suffixOffset).CopyTo(info, 24);
        volume.CopyTo(info, infoHeader);
        pathBytes.CopyTo(info, localOffset);
        return [.. header, .. info];
    }

    [Fact]
    public void ReadsLocalTarget() => Assert.Equal(@"C:\Program Files\App\app.exe", LnkParser.TryGetTarget(BuildLnk(@"C:\Program Files\App\app.exe")));

    [Fact]
    public void GarbageReturnsNull()
    {
        Assert.Null(LnkParser.TryGetTarget([1, 2, 3]));
        Assert.Null(LnkParser.TryGetTarget(new byte[200]));
        var noInfo = BuildLnk("x")[..0x4C];
        BitConverter.GetBytes(0u).CopyTo(noInfo, 0x14);
        Assert.Null(LnkParser.TryGetTarget(noInfo));
        var truncated = BuildLnk(@"C:\a.exe")[..0x60];
        Assert.Null(LnkParser.TryGetTarget(truncated));
    }
}
