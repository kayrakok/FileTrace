using System.IO.Compression;
using Microsoft.Data.Sqlite;
using QuickFlow.Core.Clipboard;
using QuickFlow.Core.Currency;
using QuickFlow.Data;

namespace QuickFlow.Tests;

public class DatabaseTests
{
    [Fact]
    public void CreatesSchemaAndReopens()
    {
        using var d = new TempDir();
        var db = d.NewDb();
        using (var c = db.Open())
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = "PRAGMA user_version;";
            Assert.Equal(1L, (long)cmd.ExecuteScalar()!);
            cmd.CommandText = "PRAGMA journal_mode;";
            Assert.Equal("wal", (string)cmd.ExecuteScalar()!);
        }
        _ = new Database(db.Path); // migrations are idempotent
    }

    [Fact]
    public void RefusesNewerSchema()
    {
        using var d = new TempDir();
        var db = d.NewDb();
        using (var c = db.Open())
        {
            using var cmd = c.CreateCommand();
            cmd.CommandText = "PRAGMA user_version = 99;";
            cmd.ExecuteNonQuery();
        }
        Database.ReleasePools();
        Assert.Throws<InvalidOperationException>(() => new Database(db.Path));
    }
}

public class ClipboardStoreTests
{
    private static ClipItem Text(string s, DateTimeOffset? at = null) => new() { Kind = ClipItem.ClassifyText(s), Text = s, CreatedAt = at ?? DateTimeOffset.UtcNow, SourceApp = "notepad" };

    [Fact]
    public void StoresDeduplicatesAndOrders()
    {
        using var d = new TempDir();
        var s = new ClipboardStore(d.NewDb());
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-10);
        var id1 = s.Upsert(Text("first", t0));
        s.Upsert(Text("https://example.com", t0.AddMinutes(1)));
        var again = s.Upsert(Text("first", t0.AddMinutes(2)));
        Assert.Equal(id1, again);
        Assert.Equal(2, s.Count());
        var list = s.Query(null, null, false, 10);
        Assert.Equal("first", list[0].Text); // moved to top
        Assert.Equal(ClipKind.Link, s.Query(null, ClipKind.Link, false, 10).Single().Kind);
    }

    [Fact]
    public void SearchIsSafeAgainstWildcardsAndInjection()
    {
        using var d = new TempDir();
        var s = new ClipboardStore(d.NewDb());
        s.Upsert(Text("100% doğru"));
        s.Upsert(Text("a_b"));
        s.Upsert(Text("axb"));
        s.Upsert(Text("'; DROP TABLE clip_items; --"));
        Assert.Single(s.Query("100%", null, false, 10));
        Assert.Equal("a_b", s.Query("a_b", null, false, 10).Single().Text);
        Assert.Single(s.Query("drop table", null, false, 10));
        Assert.Single(s.Query("'; DROP", null, false, 10));
        Assert.Equal(4, s.Count());
        Assert.Single(s.Query("DOĞRU".ToLowerInvariant(), null, false, 10));
    }

    [Fact]
    public void PinningAndCleanup()
    {
        using var d = new TempDir();
        var s = new ClipboardStore(d.NewDb());
        var now = DateTimeOffset.UtcNow;
        var old = s.Upsert(Text("old", now.AddDays(-40)));
        var pinnedOld = s.Upsert(Text("pinned old", now.AddDays(-50)));
        s.SetPinned(pinnedOld, true);
        for (var i = 0; i < 5; i++) s.Upsert(Text("new " + i, now.AddMinutes(-i)));
        Assert.Equal(1, s.Cleanup(TimeSpan.FromDays(30), 0));
        Assert.Null(s.Get(old));
        Assert.Equal(2, s.Cleanup(null, 3));
        Assert.Equal(4, s.Count()); // 3 newest + pinned
        Assert.True(s.Query(null, null, true, 10).Single().Pinned);
        Assert.Equal(3, s.DeleteAll(keepPinned: true));
        Assert.Equal(1, s.Count());
        Assert.Equal(1, s.DeleteAll(keepPinned: false));
    }

    [Fact]
    public void ImagesRoundTrip()
    {
        using var d = new TempDir();
        var s = new ClipboardStore(d.NewDb());
        var png = QuickFlow.Core.Qr.QrRenderer.RenderPng("img", QuickFlow.Core.Qr.QrErrorLevel.L, 2);
        var id = s.Upsert(new ClipItem { Kind = ClipKind.Image, Text = "Image 10x10", ImagePng = png, ThumbnailPng = png, ImageWidth = 10, ImageHeight = 10 });
        Assert.Null(s.Query(null, ClipKind.Image, false, 5).Single().ImagePng); // list does not load full images
        Assert.Equal(png, s.Get(id)!.ImagePng);
        s.MarkUsed(id);
        Assert.Equal(1, s.Get(id, false)!.UseCount);
        s.Delete(id);
        Assert.Equal(0, s.Count());
    }

    [Fact]
    public void LargeHistoryStaysFast()
    {
        using var d = new TempDir();
        var db = d.NewDb();
        var s = new ClipboardStore(db);
        using (var c = db.Open())
        using (var tx = c.BeginTransaction())
        {
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT INTO clip_items (kind, text, text_lower, hash, created_at, last_used_at) VALUES (0, $t, $t, $h, $c, $c);";
            var pt = cmd.Parameters.Add("$t", SqliteType.Text);
            var ph = cmd.Parameters.Add("$h", SqliteType.Text);
            var pc = cmd.Parameters.Add("$c", SqliteType.Integer);
            for (var i = 0; i < 20_000; i++)
            {
                pt.Value = $"clipboard entry number {i} lorem ipsum dolor sit amet";
                ph.Value = "h" + i;
                pc.Value = i;
                cmd.ExecuteNonQuery();
            }
            tx.Commit();
        }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(50, s.Query(null, null, false, 50).Count);
            Assert.NotEmpty(s.Query("number 1999", null, false, 50));
        }
        Assert.True(sw.ElapsedMilliseconds < 3000, $"20 query pairs took {sw.ElapsedMilliseconds} ms");
        Assert.Equal(19_000, s.Cleanup(null, 1000));
    }
}

public class NoteAndUsageStoreTests
{
    [Fact]
    public void NotesCrud()
    {
        using var d = new TempDir();
        var s = new NoteStore(d.NewDb());
        var n = s.Create("Toplantı notları\nSalı 14:00 bütçe", "İş");
        s.Create("Alışveriş listesi\nsüt, ekmek", "Ev");
        Assert.Equal("Toplantı notları", n.Title);
        Assert.Equal("Salı 14:00 bütçe", n.Preview);
        Assert.Single(s.Search("bütçe salı", null));
        Assert.Single(s.Search(null, "Ev"));
        Assert.Equal(["Ev", "İş"], s.Categories());
        n.Content = "Güncellendi";
        s.Update(n);
        Assert.Equal("Güncellendi", s.Get(n.Id)!.Content);
        var other = s.Search("alışveriş", null).Single();
        s.SetPinned(other.Id, true);
        Assert.Equal(other.Id, s.Search(null, null)[0].Id);
        s.Delete(n.Id);
        Assert.Null(s.Get(n.Id));
        Assert.Empty(s.Search("%", null));
    }

    [Fact]
    public void UsageBoostsFrequentAndRecent()
    {
        using var d = new TempDir();
        var time = new FakeTime(new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero));
        var db = d.NewDb();
        var u = new UsageStore(db, time);
        Assert.Equal(0, u.GetBoost("app:chrome"));
        for (var i = 0; i < 10; i++) u.Record("app:chrome", "Chrome", null);
        time.Advance(TimeSpan.FromMinutes(1));
        u.Record("app:edge", "Edge", null);
        Assert.True(u.GetBoost("app:chrome") > u.GetBoost("app:edge"));
        var before = u.GetBoost("app:chrome");
        time.Advance(TimeSpan.FromDays(30));
        Assert.True(u.GetBoost("app:chrome") < before);
        Assert.Equal("app:edge", u.Recent(1)[0].Key);
        // Reloaded from disk.
        Assert.True(new UsageStore(db, time).GetBoost("app:chrome") > 0);
        u.Enabled = false;
        Assert.Equal(0, u.GetBoost("app:chrome"));
        u.Clear();
        Assert.Empty(u.Recent(5));
    }

    [Fact]
    public void RateCacheRoundTrip()
    {
        using var d = new TempDir();
        var c = new RateCache(d.NewDb());
        Assert.Null(c.Load());
        var snap = new RateSnapshot("EUR", new Dictionary<string, decimal> { ["TRY"] = 36.5m, ["USD"] = 1.05m }, new DateOnly(2026, 12, 7), DateTimeOffset.FromUnixTimeMilliseconds(1796650000000), "Test");
        c.Save(snap);
        c.Save(snap with { Source = "Test2" });
        var back = c.Load()!;
        Assert.Equal("Test2", back.Source);
        Assert.Equal(36.5m, back.Rates["try"]);
        Assert.Equal(snap.FetchedAt, back.FetchedAt);
        Assert.Equal(snap.RateDate, back.RateDate);
    }
}

public class BackupTests
{
    [Fact]
    public void BackupAndRestoreRoundTrip()
    {
        using var d = new TempDir();
        var db = d.NewDb("live.db");
        var settings = d.File("settings.json", "{\"Language\":\"en\"}");
        new NoteStore(db).Create("yedeklenecek not");
        var zip = Path.Combine(d.Path, "backup.zip");
        BackupService.Create(db, settings, zip, "1.0.0");

        new NoteStore(db).Create("sonradan eklenen");
        File.WriteAllText(settings, "{\"Language\":\"tr\"}");

        var (staging, manifest) = BackupService.Validate(zip);
        Assert.Equal("1.0.0", manifest.Version);
        BackupService.ApplyStaged(staging, db.Path, settings);
        var restored = new NoteStore(new Database(db.Path)).Search(null, null);
        Assert.Equal("yedeklenecek not", restored.Single().Content);
        Assert.Contains("en", File.ReadAllText(settings));
        Assert.True(File.Exists(db.Path + ".before-restore"));
        Assert.False(Directory.Exists(staging));
    }

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("sub/quickflow.db")]
    [InlineData(@"..\..\evil.dll")]
    public void RejectsZipSlipEntries(string entry)
    {
        using var d = new TempDir();
        var zip = Path.Combine(d.Path, "bad.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            using var w = new StreamWriter(z.CreateEntry(entry).Open());
            w.Write("x");
        }
        Assert.Throws<InvalidDataException>(() => BackupService.Validate(zip));
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "evil.txt")));
    }

    [Fact]
    public void RejectsForeignOrDamagedFiles()
    {
        using var d = new TempDir();
        var zip = Path.Combine(d.Path, "x.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            using (var w = new StreamWriter(z.CreateEntry("manifest.json").Open())) w.Write("{\"App\":\"QuickFlow\",\"Version\":\"1\",\"CreatedAt\":\"2026-01-01T00:00:00Z\",\"SchemaVersion\":1}");
            using (var w = new StreamWriter(z.CreateEntry("quickflow.db").Open())) w.Write("not a database");
        }
        Assert.Throws<InvalidDataException>(() => BackupService.Validate(zip));
        var notZip = d.File("plain.zip", "hello");
        Assert.Throws<InvalidDataException>(() => BackupService.Validate(notZip));
    }
}
