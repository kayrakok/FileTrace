using QuickFlow.Core.Clipboard;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Notes;
using QuickFlow.Core.Qr;
using QuickFlow.Core.Search;
using QuickFlow.Core.Timers;

namespace QuickFlow.Core.Commands.Providers;

public sealed class QrProvider : ICommandProvider
{
    public string Id => "qr";

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        if (!ctx.TryKeyword(["qr", "karekod"], out _)) yield break;
        var raw = ctx.Raw.TrimStart();
        var sp = raw.IndexOf(' ');
        var arg = sp < 0 ? "" : raw[(sp + 1)..].Trim();
        var lang = ctx.Language;
        if (arg.Length == 0)
        {
            yield return new SearchResult
            {
                Title = L.T("qr.openStudio", lang),
                Subtitle = L.T("qr.hint", lang),
                Category = ResultCategory.Qr,
                Score = 940,
                Action = new OpenToolAction(ToolId.QrStudio),
                UsageKey = "tool:QrStudio",
            };
            yield break;
        }
        if (arg.Equals("wifi", StringComparison.OrdinalIgnoreCase) || arg.Equals("wi-fi", StringComparison.OrdinalIgnoreCase))
        {
            yield return new SearchResult { Title = L.T("qr.wifi", lang), Category = ResultCategory.Qr, Score = 945, Action = new OpenToolAction(ToolId.QrStudio, "wifi:") };
            yield break;
        }
        var content = UrlSafety.LooksLikeDomain(arg) && !arg.Contains("://") ? QrPayloads.Url(arg) : arg;
        if (!QrRenderer.Fits(content, QrErrorLevel.M))
        {
            yield return new SearchResult { Title = L.T("qr.tooLong", lang), Category = ResultCategory.Info, Score = 940 };
            yield break;
        }
        byte[]? png = null;
        try { png = QrRenderer.RenderPng(content, QrErrorLevel.M, 6); } catch (ArgumentException) { }
        yield return new SearchResult
        {
            Title = L.T("qr.result", lang),
            Subtitle = content,
            Category = ResultCategory.Qr,
            Score = 950,
            PreviewPng = png,
            Action = new OpenToolAction(ToolId.QrStudio, content),
            SecondaryActions = png is null ? [] : [new SecondaryAction(L.T("qr.copyImage", lang), new CopyImageAction(QrRenderer.RenderPng(content, QrErrorLevel.M, 10)))],
        };
    }
}

public sealed class TimerProvider : ICommandProvider
{
    public string Id => "timer";

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var lang = ctx.Language;
        if (ctx.TryKeyword(["stopwatch", "kronometre", "kronom"], out _))
        {
            yield return new SearchResult { Title = L.T("timer.startStopwatch", lang), Category = ResultCategory.Timer, Score = 945, Action = new StartStopwatchAction(), UsageKey = "cmd:stopwatch" };
            yield break;
        }
        if (ctx.TryKeyword(["pomodoro"], out _))
        {
            yield return new SearchResult { Title = L.F("timer.start", lang, "25:00"), Subtitle = L.T("timer.pomodoro", lang), Category = ResultCategory.Timer, Score = 945, Action = new StartTimerAction(TimeSpan.FromMinutes(25), "Pomodoro") };
            yield break;
        }
        if (!ctx.TryKeyword(["timer", "zamanlayıcı", "zamanlayici", "geri", "alarm", "sayım", "hatırlat", "hatirlat", "remind"], out var rest)) yield break;
        if (ctx.Keyword == "geri")
        {
            // "geri sayım 5dk"
            if (!rest.StartsWith("sayım", StringComparison.OrdinalIgnoreCase) && !rest.StartsWith("sayim", StringComparison.OrdinalIgnoreCase)) yield break;
            rest = rest[5..].Trim();
        }
        if (rest.Length == 0)
        {
            var s = 940.0;
            foreach (var p in TimerManager.Presets.Take(6))
                yield return new SearchResult { Title = L.F("timer.start", lang, DurationParser.Format(p)), Subtitle = L.T("timer.preset", lang), Category = ResultCategory.Timer, Score = s--, Action = new StartTimerAction(p, null) };
            yield return new SearchResult { Title = L.T("timer.open", lang), Category = ResultCategory.Timer, Score = s, Action = new OpenToolAction(ToolId.Timer), UsageKey = "tool:Timer" };
            yield break;
        }
        // "timer 15m çay" → duration then optional label
        var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var take = words.Length; take >= 1; take--)
        {
            if (DurationParser.TryParse(string.Join(' ', words.Take(take)), out var d))
            {
                var label = string.Join(' ', words.Skip(take));
                yield return new SearchResult
                {
                    Title = L.F("timer.start", lang, DurationParser.Format(d)),
                    Subtitle = label.Length > 0 ? label : L.F("timer.endsAt", lang, ctx.Now.LocalDateTime.Add(d).ToString("t", L.CultureFor(lang))),
                    Category = ResultCategory.Timer,
                    Score = 955,
                    Action = new StartTimerAction(d, label.Length > 0 ? label : null),
                };
                yield break;
            }
        }
        yield return new SearchResult { Title = L.T("timer.invalid", lang), Subtitle = L.T("timer.hint", lang), Category = ResultCategory.Info, Score = 900 };
    }
}

public sealed class NoteProvider(INoteStore? store) : ICommandProvider
{
    public string Id => "notes";

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var lang = ctx.Language;
        if (ctx.TryKeyword(["not", "note", "nota", "yaz"], out _))
        {
            var raw = ctx.Raw.TrimStart();
            var sp = raw.IndexOf(' ');
            var content = sp < 0 ? "" : raw[(sp + 1)..].Trim();
            if (content.Length == 0)
            {
                yield return new SearchResult { Title = L.T("notes.open", lang), Subtitle = L.T("notes.hint", lang), Category = ResultCategory.Note, Score = 940, Action = new OpenToolAction(ToolId.Notes), UsageKey = "tool:Notes" };
                yield break;
            }
            yield return new SearchResult
            {
                Title = L.F("notes.create", lang, content),
                Subtitle = L.T("notes.createSub", lang),
                Category = ResultCategory.Note,
                Score = 955,
                Action = new CreateNoteAction(content),
            };
            yield break;
        }
        if (ctx.TryKeyword(["notes", "notlar", "notlarım"], out var q))
        {
            if (store is not null && q.Length > 0)
                foreach (var r in Matches(q, lang, 940, 10)) yield return r;
            else
                yield return new SearchResult { Title = L.T("notes.open", lang), Category = ResultCategory.Note, Score = 940, Action = new OpenToolAction(ToolId.Notes), UsageKey = "tool:Notes" };
            yield break;
        }
        // Plain queries: a few matching notes at low priority.
        if (store is not null && ctx.Text.Length >= 3 && !char.IsDigit(ctx.Text[0]))
            foreach (var r in Matches(ctx.Text, lang, 250, 3)) yield return r;
    }

    private IEnumerable<SearchResult> Matches(string q, AppLanguage lang, double score, int limit)
    {
        foreach (var n in store!.Search(q, null, limit))
        {
            yield return new SearchResult
            {
                Title = n.Title,
                Subtitle = L.F("notes.match", lang, n.Category.Length > 0 ? n.Category : L.T("notes.uncategorized", lang), n.UpdatedAt.ToLocalTime().ToString("g", L.CultureFor(lang))),
                Category = ResultCategory.Note,
                Score = score--,
                Action = new OpenToolAction(ToolId.Notes, "id:" + n.Id),
                CopyText = n.Content,
                SecondaryActions = [new SecondaryAction(L.T("action.copy", lang), new CopyTextAction(n.Content))],
            };
        }
    }
}

public sealed class ClipboardProvider(IClipboardStore? store, Func<bool> enabled) : ICommandProvider
{
    public string Id => "clipboard";

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        if (!ctx.TryKeyword(["clip", "pano", "cb", "clipboard", "kopya"], out var q)) yield break;
        var lang = ctx.Language;
        if (!enabled() || store is null)
        {
            yield return new SearchResult { Title = L.T("clip.disabled", lang), Category = ResultCategory.Info, Score = 940, Action = new OpenToolAction(ToolId.Settings, "clipboard") };
            yield break;
        }
        var items = store.Query(q.Length > 0 ? q : null, null, false, 8);
        if (items.Count == 0)
        {
            yield return new SearchResult { Title = L.T("clip.empty", lang), Category = ResultCategory.Info, Score = 940, Action = new OpenToolAction(ToolId.Clipboard) };
            yield break;
        }
        var s = 950.0;
        var c = L.CultureFor(lang);
        foreach (var it in items)
        {
            var title = it.Kind == ClipKind.Image ? L.F("clip.image", lang, it.ImageWidth, it.ImageHeight) : it.Text.Replace("\r", "").Replace('\n', ' ');
            if (title.Length > 120) title = title[..119] + "…";
            yield return new SearchResult
            {
                Title = (it.Pinned ? "📌 " : "") + title,
                Subtitle = L.F("clip.sub", lang, L.T("clip.kind." + it.Kind.ToString().ToLowerInvariant(), lang), it.CreatedAt.ToLocalTime().ToString("g", c), it.SourceApp ?? "—"),
                Category = ResultCategory.Clipboard,
                Score = s--,
                Action = new ClipboardItemAction(it.Id),
                CopyText = it.Kind == ClipKind.Image ? null : it.Text,
            };
        }
        yield return new SearchResult { Title = L.T("clip.openHistory", lang), Category = ResultCategory.Tool, Score = s - 1, Action = new OpenToolAction(ToolId.Clipboard, q) };
    }
}

/// <summary>Opens QuickFlow tool pages by name so users do not have to remember keywords.</summary>
public sealed class ToolsProvider : ICommandProvider
{
    public string Id => "tools";

    private static readonly (ToolId Tool, string[] Names)[] Tools =
    [
        (ToolId.Clipboard, ["clipboard history", "pano geçmişi", "pano", "clipboard", "kopyalama geçmişi"]),
        (ToolId.TextTools, ["text tools", "metin araçları", "metin", "text", "karşılaştır", "compare", "diff", "json formatla", "json formatter", "hash", "base64"]),
        (ToolId.QrStudio, ["qr studio", "qr stüdyosu", "qr kod", "qr code", "karekod"]),
        (ToolId.Notes, ["notes", "notlar", "quick notes", "hızlı notlar"]),
        (ToolId.Timer, ["timer", "zamanlayıcı", "stopwatch", "kronometre", "geri sayım", "countdown"]),
        (ToolId.Files, ["file tools", "dosya işlemleri", "dosya araçları", "batch rename", "toplu yeniden adlandır", "yeniden adlandır", "rename", "file hash", "dosya bilgisi"]),
        (ToolId.Converter, ["converter", "dönüştürücü", "unit converter", "birim çevirici", "birim dönüştürücü", "currency", "döviz", "döviz çevirici", "kur"]),
        (ToolId.Calculator, ["calculator", "hesap makinesi", "hesap"]),
        (ToolId.Home, ["quickflow", "studio", "stüdyo", "ana sayfa", "home"]),
    ];

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        if (ctx.Text.Length < 2) yield break;
        var q = ctx.Normalized;
        foreach (var (tool, names) in Tools)
        {
            var best = names.Max(n => FuzzyMatcher.Score(q, TextNormalizer.Normalize(n)));
            if (best < 55) continue;
            yield return new SearchResult
            {
                Title = L.T("tool." + tool, ctx.Language),
                Subtitle = L.T("tool." + tool + ".desc", ctx.Language),
                Category = ResultCategory.Tool,
                Score = 450 + best * 3.5,
                Action = new OpenToolAction(tool),
                UsageKey = "tool:" + tool,
            };
        }
    }
}
