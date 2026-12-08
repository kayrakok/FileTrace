using QuickFlow.Core.Commands;
using QuickFlow.Core.Currency;
using QuickFlow.Core.Files;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Search;
using QuickFlow.Core.Settings;
using QuickFlow.Data;

namespace QuickFlow.Tests;

public sealed class FakeAppSource : IAppSource
{
    public IReadOnlyList<AppEntry> ScanApps(CancellationToken ct) =>
    [
        new("chrome", "Google Chrome", @"C:\Program Files\Google\Chrome\Application\chrome.exe", false, null, null) { NormalizedExe = "chrome" },
        new("code", "Visual Studio Code", @"C:\Users\u\AppData\Local\Programs\Microsoft VS Code\Code.exe", false, null, null) { NormalizedExe = "code" },
        new("calc", "Hesap Makinesi", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", true, null, null),
        new("word", "Word", @"C:\Program Files\Microsoft Office\root\Office16\WINWORD.EXE", false, null, null) { NormalizedExe = "winword" },
        new("notepad", "Not Defteri", @"C:\Windows\notepad.exe", false, null, null) { NormalizedExe = "notepad" },
    ];

    public IReadOnlyList<OpenWindowEntry> GetOpenWindows() => [new(42, "Gelen Kutusu - Google Chrome", "chrome", null)];
}

public sealed class LauncherFixture : IDisposable
{
    public readonly TempDir Dir = new();
    public readonly AppSettings Settings = new();
    public readonly CommandEngine Engine;
    public readonly NoteStore Notes;
    public readonly ClipboardStore Clipboard;

    public LauncherFixture()
    {
        var db = Dir.NewDb();
        Notes = new NoteStore(db);
        Clipboard = new ClipboardStore(db);
        var cache = new RateCache(db);
        cache.Save(new RateSnapshot("EUR", new Dictionary<string, decimal> { ["USD"] = 1.05m, ["TRY"] = 36.75m, ["GBP"] = 0.83m }, DateOnly.FromDateTime(DateTime.UtcNow), DateTimeOffset.UtcNow, "Test"));
        var currency = new CurrencyService([], cache) { OnlineEnabled = false };
        var apps = new AppCatalog(new FakeAppSource());
        apps.Refresh();
        Dir.File("Belgeler/rapor.pdf");
        var files = new FileIndex();
        files.Rebuild(new FileIndexOptions { Roots = [Dir.Path] });
        Engine = new CommandEngine(DefaultProviders.Create(new ProviderDependencies(() => Settings, currency, apps, files, Notes, Clipboard)),
            onProviderError: (id, ex) => throw new Exception($"provider {id} failed", ex));
    }

    public IReadOnlyList<SearchResult> Search(string q, AppLanguage lang = AppLanguage.Turkish) =>
        Engine.Search(new QueryContext(AliasExpander.Expand(q, Settings.Aliases), lang, DateTimeOffset.Now));

    public void Dispose() => Dir.Dispose();
}

public class CommandEngineTests : IClassFixture<LauncherFixture>
{
    private readonly LauncherFixture _f;
    public CommandEngineTests(LauncherFixture f) => _f = f;

    private SearchResult Top(string q, AppLanguage lang = AppLanguage.Turkish)
    {
        var r = _f.Search(q, lang);
        Assert.NotEmpty(r);
        return r[0];
    }

    // The examples from the product brief, each must land on the right feature first.
    [Theory]
    [InlineData("250 / 5", ResultCategory.Calculation, "= 50")]
    [InlineData("100 usd try", ResultCategory.Currency, "3.500,00 TRY")]
    [InlineData("10 km mile", ResultCategory.Conversion, "6,213712 mil")]
    [InlineData("qr https://example.com", ResultCategory.Qr, null)]
    [InlineData("timer 15m", ResultCategory.Timer, "15:00 zamanlayıcı başlat")]
    [InlineData("uuid", ResultCategory.Text, null)]
    [InlineData("hash hello", ResultCategory.Text, "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824")]
    [InlineData("json {\"a\": 1}", ResultCategory.Text, null)]
    [InlineData("not yeni fikir", ResultCategory.Note, "Not oluştur: yeni fikir")]
    [InlineData("app chrome", ResultCategory.Application, "Google Chrome")]
    [InlineData("file rapor.pdf", ResultCategory.File, "rapor.pdf")]
    public void BriefExamples(string q, ResultCategory cat, string? title)
    {
        var top = Top(q);
        Assert.Equal(cat, top.Category);
        if (title is not null) Assert.Equal(title, top.Title);
        Assert.NotNull(top.Action);
    }

    [Theory]
    [InlineData("chrome", "Google Chrome")]
    [InlineData("chrom", "Google Chrome")]
    [InlineData("chrme", "Google Chrome")]
    [InlineData("vsc", "Visual Studio Code")]
    [InlineData("code", "Visual Studio Code")]
    [InlineData("hesap mak", "Hesap Makinesi")]
    [InlineData("winword", "Word")]
    [InlineData("not defteri", "Not Defteri")]
    public void FindsAppsWithTypos(string q, string app) => Assert.Equal(app, _f.Search(q).First(r => r.Category == ResultCategory.Application).Title);

    [Fact]
    public void OpenWindowsAreOffered() => Assert.Contains(_f.Search("gelen kutusu"), r => r.Category == ResultCategory.Window && r.Action is SwitchWindowAction { Handle: 42 });

    [Fact]
    public void NormalWordsFindToolsWithoutKeywords()
    {
        Assert.Equal(ToolId.Clipboard, Assert.IsType<OpenToolAction>(_f.Search("pano geçmişi").First(r => r.Category == ResultCategory.Tool).Action).Tool);
        Assert.Equal(ToolId.Files, Assert.IsType<OpenToolAction>(Top("toplu yeniden adlandır").Action).Tool);
        Assert.Equal(SystemCommandId.Lock, Assert.IsType<SystemCommandAction>(Top("kilitle").Action).Command);
        Assert.Equal(SystemCommandId.QuickFlowSettings, Assert.IsType<SystemCommandAction>(Top("ayarlar").Action).Command);
        Assert.True(Assert.IsType<SystemCommandAction>(Top("bilgisayarı kapat").Action).RequiresConfirmation);
    }

    [Fact]
    public void CalculatorDoesNotHijackOtherInput()
    {
        Assert.DoesNotContain(_f.Search("2026-12-08"), r => r.Title.StartsWith('='));
        Assert.DoesNotContain(_f.Search("42"), r => r.Category == ResultCategory.Calculation);
        Assert.Equal(ResultCategory.Calculation, Top("= 42").Category);
        Assert.Equal("Sıfıra bölme tanımsız", Top("= 1/0").Title);
    }

    [Fact]
    public void DatesAndFinanceFromLauncher()
    {
        Assert.Equal("364 gün", Top("2026-12-31 - 2026-01-01").Title);
        Assert.StartsWith("Aylık taksit:", Top("kredi 100000 %3,5 12").Title);
        Assert.StartsWith("KDV dahil: 1.200,00", Top("kdv 1000").Title);
        Assert.Equal("212,50", Top("indirim 250 %15").Title);
    }

    [Fact]
    public void EnglishLanguage()
    {
        Assert.Equal("Start a 15:00 timer", Top("timer 15m", AppLanguage.English).Title);
        Assert.Equal("= 1,234.5", Top("1234 + 0.5", AppLanguage.English).Title);
    }

    [Fact]
    public void UrlAndWebFallback()
    {
        Assert.IsType<OpenUrlAction>(Top("github.com").Action);
        var last = _f.Search("asdkjh qweiu").Last();
        Assert.Equal(ResultCategory.Web, last.Category);
        Assert.StartsWith("https://www.google.com/search?q=asdkjh%20qweiu", ((OpenUrlAction)last.Action!).Url);
    }

    [Fact]
    public void TypedPathOpensDirectly()
    {
        var top = Top(_f.Dir.Path);
        Assert.Equal(ResultCategory.Folder, top.Category);
    }

    [Fact]
    public void NotesAndClipboardAreSearchable()
    {
        _f.Notes.Create("Proje toplantısı perşembe");
        _f.Clipboard.Upsert(new QuickFlow.Core.Clipboard.ClipItem { Kind = QuickFlow.Core.Clipboard.ClipKind.Text, Text = "kopyalanan metin" });
        Assert.Contains(_f.Search("toplantısı"), r => r.Category == ResultCategory.Note);
        var clip = Top("pano kopyalanan");
        Assert.Equal(ResultCategory.Clipboard, clip.Category);
        Assert.IsType<ClipboardItemAction>(clip.Action);
    }

    [Fact]
    public void CustomCommandsAndAliases()
    {
        _f.Settings.CustomCommands.Add(new CustomCommand { Keyword = "gh", Title = "GitHub arama", Target = "https://github.com/search?q={query}" });
        _f.Settings.CustomCommands.Add(new CustomCommand { Keyword = "evil", Title = "Bad", Target = "javascript:alert(1)//{query}://" });
        _f.Settings.Aliases.Add(new CommandAlias { Alias = "z", Expansion = "timer" });
        try
        {
            var gh = Top("gh quick flow");
            Assert.Equal("https://github.com/search?q=quick%20flow", Assert.IsType<OpenUrlAction>(gh.Action).Url);
            Assert.DoesNotContain(_f.Search("evil x"), r => r.Action is OpenUrlAction u && u.Url.StartsWith("javascript", StringComparison.OrdinalIgnoreCase));
            Assert.Equal("5:00".PadLeft(5, '0') + " zamanlayıcı başlat", Top("z 5m").Title);
        }
        finally
        {
            _f.Settings.CustomCommands.Clear();
            _f.Settings.Aliases.Clear();
        }
    }

    [Fact]
    public void DisabledSearchSourcesAreRespected()
    {
        _f.Settings.SearchApps = false;
        _f.Settings.SearchFiles = false;
        _f.Settings.ShowWebSearchFallback = false;
        try
        {
            Assert.DoesNotContain(_f.Search("chrome"), r => r.Category == ResultCategory.Application);
            Assert.DoesNotContain(_f.Search("rapor"), r => r.Category == ResultCategory.File);
            Assert.Contains(_f.Search("app chrome"), r => r.Category == ResultCategory.Application); // explicit keyword still works
            Assert.DoesNotContain(_f.Search("zzzz qqqq"), r => r.Category == ResultCategory.Web);
        }
        finally
        {
            _f.Settings.SearchApps = _f.Settings.SearchFiles = _f.Settings.ShowWebSearchFallback = true;
        }
    }

    [Fact]
    public void EveryResultHasATitleAndQueriesAreFast()
    {
        string[] queries = ["a", "ab", "c", "chrome", "1+1", "100 usd", "10 km", "timer", "qr", "not", "pano", "dosya", "uuid", "hash", "kur", "= ", "%%%", "'\"", new string('x', 5000)];
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var q in queries)
            foreach (var r in _f.Search(q))
                Assert.False(string.IsNullOrWhiteSpace(r.Title), q);
        Assert.True(sw.ElapsedMilliseconds < 2000, $"{sw.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void BrokenProviderDoesNotBreakSearch()
    {
        var errors = new List<string>();
        var engine = new CommandEngine([new Throwing(), new QuickFlow.Core.Commands.Providers.TextProvider()], onProviderError: (id, _) => errors.Add(id));
        var r = engine.Search(new QueryContext("uuid", AppLanguage.Turkish, DateTimeOffset.Now));
        Assert.NotEmpty(r);
        Assert.Equal(["boom"], errors);
    }

    [Fact]
    public void UsageLearningReordersButNeverBeatsAnswers()
    {
        var usage = new FixedUsage("app:word", 1.0);
        var engine = new CommandEngine(_f.Engine.Providers, usage);
        var r = engine.Search(new QueryContext("w", AppLanguage.Turkish, DateTimeOffset.Now));
        Assert.Equal("Word", r[0].Title);
        Assert.True(r[0].Score <= 890);
    }

    private sealed class Throwing : ICommandProvider
    {
        public string Id => "boom";
        public IEnumerable<SearchResult> Query(QueryContext context) => throw new InvalidOperationException();
    }

    private sealed class FixedUsage(string key, double boost) : IUsageRanking
    {
        public double GetBoost(string usageKey) => usageKey == key ? boost : 0;
    }
}

public class FuzzyMatcherTests
{
    [Theory]
    [InlineData("chrome", "google chrome")]
    [InlineData("gc", "google chrome")]
    [InlineData("calisma", "calisma plani")]
    [InlineData("chrme", "chrome")]
    [InlineData("vscode", "vscode")]
    public void Matches(string q, string c) => Assert.True(FuzzyMatcher.Score(q, c) > 0);

    [Fact]
    public void RanksExactAbovePrefixAboveSubstring()
    {
        Assert.True(FuzzyMatcher.Score("word", "word") > FuzzyMatcher.Score("word", "wordpad"));
        Assert.True(FuzzyMatcher.Score("word", "wordpad") > FuzzyMatcher.Score("word", "microsoft word"));
        Assert.True(FuzzyMatcher.Score("word", "microsoft word") > FuzzyMatcher.Score("ord", "microsoft word"));
        Assert.Equal(0, FuzzyMatcher.Score("xyz", "chrome"));
    }

    [Fact]
    public void NormalizesTurkish() => Assert.Equal("cicek sogus igdir istanbul", TextNormalizer.Normalize("Çiçek SOĞUŞ Iğdır İstanbul"));
}
