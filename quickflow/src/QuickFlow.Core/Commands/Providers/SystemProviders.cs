using QuickFlow.Core.Files;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Search;
using QuickFlow.Core.Settings;

namespace QuickFlow.Core.Commands.Providers;

public sealed class AppProvider(AppCatalog catalog, Func<AppSettings> settings) : ICommandProvider
{
    public string Id => "apps";

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var s = settings();
        var forced = ctx.TryKeyword(["app", "uygulama", "apps", "run", "aç", "ac", "open", "başlat", "baslat"], out var rest);
        var q = forced ? TextNormalizer.Normalize(rest) : ctx.Normalized;
        if (!forced && (!s.SearchApps || q.Length < 1)) yield break;
        var lang = ctx.Language;

        if (forced && q.Length == 0)
        {
            yield return new SearchResult { Title = L.T("apps.typeName", lang), Category = ResultCategory.Info, Score = 900 };
            yield break;
        }

        foreach (var (app, score) in catalog.Search(q, forced ? 10 : 6))
        {
            // Single letters only match app names starting with that letter strongly.
            if (q.Length == 1 && score < 90) continue;
            yield return new SearchResult
            {
                Title = app.Name,
                Subtitle = app.IsPackaged ? L.T("apps.storeApp", lang) : (app.Description ?? L.T("apps.application", lang)),
                Category = ResultCategory.Application,
                Score = (forced ? 700 : 560) + score * 3,
                Action = new LaunchAppAction(app.Id, app.Target, app.IsPackaged),
                UsageKey = "app:" + app.Id,
                IconPath = app.IconPath ?? (app.IsPackaged ? null : app.Target),
                SecondaryActions = app.IsPackaged ? [] :
                [
                    new SecondaryAction(L.T("action.reveal", lang), new RevealInFolderAction(app.Target)),
                    new SecondaryAction(L.T("action.copyPath", lang), new CopyTextAction(app.Target)),
                ],
            };
        }

        if (!s.SearchOpenWindows || q.Length < 2) yield break;
        IReadOnlyList<OpenWindowEntry> windows;
        try { windows = catalog.Source.GetOpenWindows(); } catch { windows = []; }
        var count = 0;
        foreach (var w in windows)
        {
            var sc = Math.Max(FuzzyMatcher.Score(q, TextNormalizer.Normalize(w.Title)), FuzzyMatcher.Score(q, TextNormalizer.Normalize(w.ProcessName)));
            if (sc < 50) continue;
            yield return new SearchResult
            {
                Title = w.Title,
                Subtitle = L.F("apps.switchTo", lang, w.ProcessName),
                Category = ResultCategory.Window,
                Score = 520 + sc * 3,
                Action = new SwitchWindowAction(w.Handle, w.Title),
                IconPath = w.ExePath,
            };
            if (++count >= 4) break;
        }
    }
}

public sealed class FileProvider(FileIndex index, Func<AppSettings> settings) : ICommandProvider
{
    public string Id => "files";

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var lang = ctx.Language;
        // A typed path: "C:\Users\me\Desktop", "%APPDATA%", "~\Downloads".
        var path = Files.PathSafety.TryNormalizeUserPath(ctx.Text);
        if (path is not null)
        {
            var isDir = Directory.Exists(path);
            if (isDir || File.Exists(path))
            {
                yield return PathResult(path, isDir, 965, lang);
                yield break;
            }
        }

        var forced = ctx.TryKeyword(["file", "dosya", "f", "folder", "klasör", "klasor", "find", "bul", "ara"], out var rest);
        var foldersOnly = ctx.Keyword is "folder" or "klasör" or "klasor";
        var q = forced ? TextNormalizer.Normalize(rest) : ctx.Normalized;
        if (!forced && (!settings().SearchFiles || q.Length < 3)) yield break;
        if (forced && q.Length < 2)
        {
            yield return new SearchResult
            {
                Title = index.Count == 0 && index.IsBuilding ? L.T("files.indexing", lang) : L.T("files.typeName", lang),
                Subtitle = L.F("files.indexed", lang, index.Count.ToString("N0", L.CultureFor(lang))),
                Category = ResultCategory.Info, Score = 900,
            };
            yield break;
        }
        var matches = index.Search(q, forced ? 12 : 4, ctx.Cancellation);
        foreach (var (f, score) in matches)
        {
            if (foldersOnly && !f.IsDirectory) continue;
            yield return PathResult(f.FullPath, f.IsDirectory, (forced ? 700 : 300) + score * 2, lang);
        }
        if (forced && matches.Count == 0)
            yield return new SearchResult
            {
                Title = index.IsBuilding ? L.T("files.indexing", lang) : L.T("files.none", lang),
                Subtitle = L.F("files.indexed", lang, index.Count.ToString("N0", L.CultureFor(lang))),
                Category = ResultCategory.Info, Score = 890,
                Action = new OpenToolAction(ToolId.Settings, "search"),
            };
    }

    private static SearchResult PathResult(string path, bool isDir, double score, AppLanguage lang) => new()
    {
        Title = Path.GetFileName(path.TrimEnd('\\', '/')) is { Length: > 0 } n ? n : path,
        Subtitle = path,
        Category = isDir ? ResultCategory.Folder : ResultCategory.File,
        Score = score,
        Action = new OpenPathAction(path),
        UsageKey = "file:" + path.ToLowerInvariant(),
        CopyText = path,
        IconPath = path,
        SecondaryActions =
        [
            new SecondaryAction(L.T("action.reveal", lang), new RevealInFolderAction(path)),
            new SecondaryAction(L.T("action.copyPath", lang), new CopyTextAction(path)),
            new SecondaryAction(L.T("action.fileDetails", lang), new OpenToolAction(ToolId.Files, path)),
        ],
    };
}

public sealed class SystemCommandProvider : ICommandProvider
{
    public string Id => "system";

    private static readonly (SystemCommandId Id, string[] Names)[] Commands =
    [
        (SystemCommandId.Lock, ["lock", "kilitle", "ekranı kilitle", "lock screen", "bilgisayarı kilitle"]),
        (SystemCommandId.Sleep, ["sleep", "uyku", "uyku modu", "bilgisayarı uyut"]),
        (SystemCommandId.Restart, ["restart", "reboot", "yeniden başlat", "bilgisayarı yeniden başlat"]),
        (SystemCommandId.Shutdown, ["shutdown", "shut down", "kapat", "bilgisayarı kapat", "power off"]),
        (SystemCommandId.SignOut, ["sign out", "log off", "logout", "oturumu kapat", "çıkış yap"]),
        (SystemCommandId.EmptyRecycleBin, ["empty recycle bin", "geri dönüşüm kutusunu boşalt", "çöpü boşalt", "empty trash"]),
        (SystemCommandId.OpenRecycleBin, ["recycle bin", "geri dönüşüm kutusu", "çöp kutusu", "trash"]),
        (SystemCommandId.TaskManager, ["task manager", "görev yöneticisi", "taskmgr"]),
        (SystemCommandId.WindowsSettings, ["windows settings", "windows ayarları", "sistem ayarları", "ms settings"]),
        (SystemCommandId.ControlPanel, ["control panel", "denetim masası"]),
        (SystemCommandId.FileExplorer, ["file explorer", "dosya gezgini", "explorer", "bu bilgisayar", "this pc"]),
        (SystemCommandId.QuickFlowSettings, ["settings", "ayarlar", "quickflow settings", "quickflow ayarları", "preferences", "tercihler"]),
        (SystemCommandId.QuickFlowQuit, ["quit quickflow", "quickflow kapat", "quickflow çık", "exit quickflow", "quickflow'dan çık"]),
    ];

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var q = ctx.Normalized;
        if (q.Length < 3) yield break;
        foreach (var (id, names) in Commands)
        {
            var best = names.Max(n => FuzzyMatcher.Score(q, TextNormalizer.Normalize(n)));
            if (best < 60) continue;
            yield return new SearchResult
            {
                Title = L.T("sys." + id, ctx.Language),
                Subtitle = SystemCommands.RequiresConfirmation(id) ? L.T("sys.confirmNote", ctx.Language) : L.T("sys.command", ctx.Language),
                Category = ResultCategory.Command,
                Score = 430 + best * 3.6,
                Action = new SystemCommandAction(id),
                UsageKey = "sys:" + id,
            };
        }
    }
}

/// <summary>User-defined keywords from settings.</summary>
public sealed class CustomCommandProvider(Func<AppSettings> settings) : ICommandProvider
{
    public string Id => "custom";

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        if (ctx.IsEmpty) yield break;
        var lang = ctx.Language;
        foreach (var cmd in settings().CustomCommands)
        {
            var kw = cmd.Keyword.Trim().ToLowerInvariant();
            var exact = ctx.Keyword == kw;
            var score = exact ? 100 : FuzzyMatcher.Score(ctx.Normalized, TextNormalizer.Normalize(kw + " " + cmd.Title));
            if (!exact && score < 70) continue;
            var target = cmd.Target.Trim();
            QfAction? action;
            string subtitle;
            if (target.Contains("://", StringComparison.Ordinal))
            {
                var url = target.Replace("{query}", Uri.EscapeDataString(exact ? ctx.Rest : ""), StringComparison.OrdinalIgnoreCase);
                if (!UrlSafety.TryGetSafeUrl(url, out var safe)) continue;
                action = new OpenUrlAction(safe);
                subtitle = safe;
            }
            else
            {
                var full = Files.PathSafety.TryNormalizeUserPath(target) ?? target;
                action = new OpenPathAction(full);
                subtitle = full;
            }
            yield return new SearchResult
            {
                Title = string.IsNullOrWhiteSpace(cmd.Title) ? cmd.Keyword : cmd.Title,
                Subtitle = L.F("custom.sub", lang, cmd.Keyword, subtitle),
                Category = ResultCategory.Command,
                Score = exact ? 975 : 500 + score * 3,
                Action = action,
                UsageKey = "custom:" + kw,
            };
        }
    }
}

public sealed class WebProvider(Func<AppSettings> settings) : ICommandProvider
{
    public string Id => "web";

    public static string SearchUrl(WebSearchEngine engine, string q)
    {
        var e = Uri.EscapeDataString(q);
        return engine switch
        {
            WebSearchEngine.Bing => "https://www.bing.com/search?q=" + e,
            WebSearchEngine.DuckDuckGo => "https://duckduckgo.com/?q=" + e,
            WebSearchEngine.Startpage => "https://www.startpage.com/do/search?q=" + e,
            _ => "https://www.google.com/search?q=" + e,
        };
    }

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        if (ctx.IsEmpty) yield break;
        var lang = ctx.Language;
        var t = ctx.Text;
        if ((t.Contains("://") || t.StartsWith("www.", StringComparison.OrdinalIgnoreCase) || UrlSafety.LooksLikeDomain(t))
            && UrlSafety.TryGetSafeUrl(t.Contains("://") ? t : "https://" + t, out var url))
        {
            yield return new SearchResult
            {
                Title = L.F("web.open", lang, url),
                Category = ResultCategory.Web,
                Score = 940,
                Action = new OpenUrlAction(url),
                CopyText = url,
                SecondaryActions = [new SecondaryAction(L.T("qr.make", lang), new OpenToolAction(ToolId.QrStudio, url))],
            };
            yield break;
        }
        var s = settings();
        if (!s.ShowWebSearchFallback) yield break;
        var forced = ctx.TryKeyword(["web", "google", "ara", "search", "g"], out var rest) && rest.Length > 0;
        var q = forced ? rest : t;
        yield return new SearchResult
        {
            Title = L.F("web.search", lang, q, s.WebSearchEngine),
            Category = ResultCategory.Web,
            Score = forced ? 935 : 5,
            Action = new OpenUrlAction(SearchUrl(s.WebSearchEngine, q)),
        };
    }
}
