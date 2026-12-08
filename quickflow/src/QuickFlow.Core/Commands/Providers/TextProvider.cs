using QuickFlow.Core.Localization;
using QuickFlow.Core.Text;

namespace QuickFlow.Core.Commands.Providers;

/// <summary>uuid, hash, base64, url, case, count, json, slug, reverse.</summary>
public sealed class TextProvider : ICommandProvider
{
    public string Id => "text";

    private static SearchResult Item(string title, string subtitle, string copy, string? toolArg = null, double score = 945, AppLanguage lang = AppLanguage.Turkish) => new()
    {
        Title = title.Length > 200 ? title[..199] + "…" : title.Replace("\r", " ").Replace("\n", " ⏎ "),
        Subtitle = subtitle,
        Category = ResultCategory.Text,
        Score = score,
        Action = new CopyTextAction(copy),
        CopyText = copy,
        SecondaryActions = toolArg is null ? [] : [new SecondaryAction(L.T("action.openTextTools", lang), new OpenToolAction(ToolId.TextTools, toolArg))],
    };

    public IEnumerable<SearchResult> Query(QueryContext ctx)
    {
        var lang = ctx.Language;
        var c = L.CultureFor(lang);
        // Keep the raw rest (not trimmed inside) for text transforms.
        var raw = ctx.Raw.TrimStart();
        var sp = raw.IndexOf(' ');
        var arg = sp < 0 ? "" : raw[(sp + 1)..];
        var k = ctx.Keyword;

        switch (k)
        {
            case "uuid" or "guid":
                {
                    var v4 = TextTools.NewUuid();
                    yield return Item(v4, L.T("text.uuid.v4", lang), v4, lang: lang, score: 950);
                    var up = v4.ToUpperInvariant();
                    yield return Item(up, L.T("text.uuid.upper", lang), up, lang: lang, score: 949);
                    var v7 = TextTools.NewUuidV7();
                    yield return Item(v7, L.T("text.uuid.v7", lang), v7, lang: lang, score: 948);
                    yield break;
                }
            case "hash" or "md5" or "sha1" or "sha256" or "sha384" or "sha512" or "sha":
                {
                    if (arg.Length == 0) { yield return Hint(L.T("text.hash.hint", lang)); yield break; }
                    var kinds = k is "hash" or "sha"
                        ? new[] { HashAlgorithmKind.Sha256, HashAlgorithmKind.Md5, HashAlgorithmKind.Sha1, HashAlgorithmKind.Sha512 }
                        : [TextTools.ParseHashName(k)!.Value];
                    var s = 950.0;
                    foreach (var kind in kinds)
                    {
                        var h = TextTools.Hash(arg, kind);
                        yield return Item(h, L.F("text.hash.sub", lang, kind.ToString().ToUpperInvariant()), h, "hash:" + arg, s--, lang);
                    }
                    yield break;
                }
            case "base64" or "b64":
                {
                    if (arg.Length == 0) { yield return Hint(L.T("text.base64.hint", lang)); yield break; }
                    var enc = TextTools.Base64Encode(arg);
                    yield return Item(enc, L.T("text.base64.encoded", lang), enc, "base64:" + arg, 950, lang);
                    if (TextTools.TryBase64Decode(arg, out var dec) && dec.Length > 0 && !dec.Any(ch => char.IsControl(ch) && ch is not '\n' and not '\r' and not '\t'))
                        yield return Item(dec, L.T("text.base64.decoded", lang), dec, "base64:" + arg, 949, lang);
                    yield break;
                }
            case "b64d" or "base64d" or "unbase64":
                {
                    if (TextTools.TryBase64Decode(arg, out var dec)) yield return Item(dec, L.T("text.base64.decoded", lang), dec, "base64:" + arg, 950, lang);
                    else if (arg.Length > 0) yield return Hint(L.T("text.base64.invalid", lang));
                    yield break;
                }
            case "url" or "urlencode" or "encode":
                {
                    if (arg.Length == 0) { yield return Hint(L.T("text.url.hint", lang)); yield break; }
                    var enc = TextTools.UrlEncode(arg);
                    yield return Item(enc, L.T("text.url.encoded", lang), enc, "url:" + arg, 950, lang);
                    if (arg.Contains('%') && TextTools.TryUrlDecode(arg, out var dec) && dec != arg)
                        yield return Item(dec, L.T("text.url.decoded", lang), dec, "url:" + arg, 949, lang);
                    yield break;
                }
            case "urldecode" or "decode":
                {
                    if (TextTools.TryUrlDecode(arg, out var dec)) yield return Item(dec, L.T("text.url.decoded", lang), dec, "url:" + arg, 950, lang);
                    yield break;
                }
            case "upper" or "büyük" or "buyuk":
                if (arg.Length > 0) { var v = TextTools.ChangeCase(arg, CaseMode.Upper, c); yield return Item(v, L.T("text.case.upper", lang), v, null, 950, lang); }
                yield break;
            case "lower" or "küçük" or "kucuk":
                if (arg.Length > 0) { var v = TextTools.ChangeCase(arg, CaseMode.Lower, c); yield return Item(v, L.T("text.case.lower", lang), v, null, 950, lang); }
                yield break;
            case "title" or "başlık" or "baslik":
                if (arg.Length > 0) { var v = TextTools.ChangeCase(arg, CaseMode.Title, c); yield return Item(v, L.T("text.case.title", lang), v, null, 950, lang); }
                yield break;
            case "slug":
                if (arg.Length > 0) { var v = TextTools.Slugify(arg); yield return Item(v, L.T("text.slug", lang), v, null, 950, lang); }
                yield break;
            case "reverse" or "ters":
                if (arg.Length > 0) { var v = TextTools.ReverseText(arg); yield return Item(v, L.T("text.reverse", lang), v, null, 950, lang); }
                yield break;
            case "camel" or "snake" or "kebab" or "pascal":
                if (arg.Length > 0)
                {
                    var mode = k switch { "camel" => CaseMode.Camel, "snake" => CaseMode.Snake, "kebab" => CaseMode.Kebab, _ => CaseMode.Pascal };
                    var v = TextTools.ChangeCase(arg, mode, c);
                    yield return Item(v, L.T("text.case." + k, lang), v, null, 950, lang);
                }
                yield break;
            case "count" or "say" or "sayaç" or "kelime" or "words" or "karakter" or "chars":
                {
                    if (arg.Length == 0) { yield return Hint(L.T("text.count.hint", lang)); yield break; }
                    var st = TextTools.Stats(arg);
                    var t = L.F("text.count.title", lang, st.Characters, st.Words);
                    yield return new SearchResult
                    {
                        Title = t,
                        Subtitle = L.F("text.count.sub", lang, st.CharactersNoSpaces, st.Sentences, st.Bytes),
                        Category = ResultCategory.Text,
                        Score = 950,
                        Action = new OpenToolAction(ToolId.TextTools, "count:" + arg),
                        CopyText = t,
                    };
                    yield break;
                }
            case "json":
                {
                    if (arg.Trim().Length == 0) { yield return Hint(L.T("text.json.hint", lang)); yield break; }
                    var r = TextTools.FormatJson(arg);
                    if (r.Valid)
                    {
                        var compact = TextTools.FormatJson(arg, indent: false).Formatted!;
                        yield return new SearchResult
                        {
                            Title = L.T("text.json.valid", lang),
                            Subtitle = compact.Length > 120 ? compact[..119] + "…" : compact,
                            Category = ResultCategory.Text,
                            Score = 950,
                            Action = new CopyTextAction(r.Formatted!),
                            CopyText = r.Formatted,
                            SecondaryActions =
                            [
                                new SecondaryAction(L.T("text.json.copyCompact", lang), new CopyTextAction(compact)),
                                new SecondaryAction(L.T("action.openTextTools", lang), new OpenToolAction(ToolId.TextTools, "json:" + arg)),
                            ],
                        };
                    }
                    else
                    {
                        yield return new SearchResult
                        {
                            Title = L.F("text.json.invalid", lang, r.Line, r.Position),
                            Subtitle = r.Error,
                            Category = ResultCategory.Text,
                            Score = 950,
                            Action = new OpenToolAction(ToolId.TextTools, "json:" + arg),
                        };
                    }
                    yield break;
                }
        }
    }

    private static SearchResult Hint(string text) => new() { Title = text, Category = ResultCategory.Info, Score = 900 };
}
