using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace QuickFlow.Core.Text;

public enum CaseMode { Upper, Lower, Title, Sentence, Toggle, Camel, Pascal, Snake, Kebab, Constant }

public enum HashAlgorithmKind { Md5, Sha1, Sha256, Sha384, Sha512 }

public sealed record TextStats(int Characters, int CharactersNoSpaces, int Words, int Lines, int Sentences, int Paragraphs, int Bytes, TimeSpan ReadingTime);

public sealed record JsonCheck(bool Valid, string? Formatted, string? Error, long? Line, long? Position);

/// <summary>Pure text utilities used by the launcher and the Text Tools page.</summary>
public static partial class TextTools
{
    public const int MaxInput = 20_000_000;

    public static string ChangeCase(string text, CaseMode mode, CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        switch (mode)
        {
            case CaseMode.Upper: return text.ToUpper(culture);
            case CaseMode.Lower: return text.ToLower(culture);
            case CaseMode.Title:
                {
                    // TextInfo.ToTitleCase keeps all-caps words; lower first so "HELLO WORLD" becomes "Hello World".
                    return culture.TextInfo.ToTitleCase(text.ToLower(culture));
                }
            case CaseMode.Sentence:
                {
                    var sb = new StringBuilder(text.ToLower(culture));
                    var capitalize = true;
                    for (var i = 0; i < sb.Length; i++)
                    {
                        var c = sb[i];
                        if (capitalize && char.IsLetter(c)) { sb[i] = char.ToUpper(c, culture); capitalize = false; }
                        else if (c is '.' or '!' or '?' or '\n') capitalize = true;
                    }
                    return sb.ToString();
                }
            case CaseMode.Toggle:
                return new string(text.Select(c => char.IsUpper(c) ? char.ToLower(c, culture) : char.ToUpper(c, culture)).ToArray());
            default:
                {
                    var words = SplitIdentifierWords(text);
                    if (words.Count == 0) return "";
                    return mode switch
                    {
                        CaseMode.Camel => words[0].ToLowerInvariant() + string.Concat(words.Skip(1).Select(Cap)),
                        CaseMode.Pascal => string.Concat(words.Select(Cap)),
                        CaseMode.Snake => string.Join('_', words.Select(w => w.ToLowerInvariant())),
                        CaseMode.Kebab => string.Join('-', words.Select(w => w.ToLowerInvariant())),
                        CaseMode.Constant => string.Join('_', words.Select(w => w.ToUpperInvariant())),
                        _ => text,
                    };
                }
        }
        static string Cap(string w) => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant();
    }

    private static List<string> SplitIdentifierWords(string text)
    {
        var words = new List<string>();
        var sb = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (!char.IsLetterOrDigit(c))
            {
                if (sb.Length > 0) { words.Add(sb.ToString()); sb.Clear(); }
                continue;
            }
            // camelCase boundary: lower→Upper, or "HTTPServer" → "HTTP" "Server".
            if (sb.Length > 0 && char.IsUpper(c) &&
                (char.IsLower(text[i - 1]) || (i + 1 < text.Length && char.IsLower(text[i + 1]) && char.IsUpper(text[i - 1]))))
            {
                words.Add(sb.ToString());
                sb.Clear();
            }
            sb.Append(c);
        }
        if (sb.Length > 0) words.Add(sb.ToString());
        return words;
    }

    [GeneratedRegex(@"[ \t ]+")]
    private static partial Regex MultiSpace();

    /// <summary>Trims each line, collapses runs of spaces/tabs and removes repeated blank lines.</summary>
    public static string CleanWhitespace(string text, bool collapseBlankLines = true)
    {
        var lines = SplitLines(text).Select(l => MultiSpace().Replace(l, " ").Trim());
        var result = new List<string>();
        var lastBlank = false;
        foreach (var l in lines)
        {
            var blank = l.Length == 0;
            if (blank && collapseBlankLines && (lastBlank || result.Count == 0)) continue;
            result.Add(l);
            lastBlank = blank;
        }
        while (result.Count > 0 && result[^1].Length == 0) result.RemoveAt(result.Count - 1);
        return string.Join(Environment.NewLine, result);
    }

    public static string RemoveAllWhitespace(string text) => new(text.Where(c => !char.IsWhiteSpace(c)).ToArray());

    public static string[] SplitLines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    public static string JoinLines(IEnumerable<string> lines) => string.Join(Environment.NewLine, lines);

    public static string SortLines(string text, bool descending = false, bool ignoreCase = true, CultureInfo? culture = null)
    {
        var cmp = StringComparer.Create(culture ?? CultureInfo.CurrentCulture, ignoreCase);
        var lines = SplitLines(text);
        var sorted = descending ? lines.OrderByDescending(l => l, cmp) : lines.OrderBy(l => l, cmp);
        return JoinLines(sorted);
    }

    public static string ReverseLines(string text) => JoinLines(SplitLines(text).Reverse());

    public static string RemoveDuplicateLines(string text, bool ignoreCase = false, bool ignoreWhitespace = true)
    {
        var seen = new HashSet<string>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var l in SplitLines(text))
        {
            var key = ignoreWhitespace ? l.Trim() : l;
            if (seen.Add(key)) result.Add(l);
        }
        return JoinLines(result);
    }

    public static string RemoveEmptyLines(string text) => JoinLines(SplitLines(text).Where(l => l.Trim().Length > 0));

    public static string NumberLines(string text, int start = 1)
    {
        var lines = SplitLines(text);
        var width = (start + lines.Length - 1).ToString(CultureInfo.InvariantCulture).Length;
        return JoinLines(lines.Select((l, i) => (start + i).ToString(CultureInfo.InvariantCulture).PadLeft(width) + ". " + l));
    }

    public static string ShuffleLines(string text, Random? random = null)
    {
        var lines = SplitLines(text);
        (random ?? Random.Shared).Shuffle(lines);
        return JoinLines(lines);
    }

    public static string ReverseText(string text)
    {
        // Reverse by text elements so emoji and combining marks stay intact.
        var elements = new List<string>();
        var e = StringInfo.GetTextElementEnumerator(text);
        while (e.MoveNext()) elements.Add(e.GetTextElement());
        elements.Reverse();
        return string.Concat(elements);
    }

    [GeneratedRegex(@"[\p{L}\p{N}][\p{L}\p{N}'’\-]*")]
    private static partial Regex WordRx();

    [GeneratedRegex(@"[^.!?…]+[.!?…]+|[^.!?…]+$")]
    private static partial Regex SentenceRx();

    public static TextStats Stats(string text)
    {
        var chars = new StringInfo(text).LengthInTextElements;
        var noSpaces = text.Count(c => !char.IsWhiteSpace(c));
        var words = WordRx().Matches(text).Count;
        var lines = text.Length == 0 ? 0 : SplitLines(text).Length;
        var sentences = SentenceRx().Matches(text).Count(m => m.Value.Any(char.IsLetterOrDigit));
        var paragraphs = Regex.Split(text.Replace("\r\n", "\n").Trim(), @"\n\s*\n").Count(p => p.Trim().Length > 0);
        var reading = TimeSpan.FromMinutes(words / 200.0);
        return new TextStats(chars, noSpaces, words, lines, sentences, paragraphs, Encoding.UTF8.GetByteCount(text), reading);
    }

    // ----- Encoding -----

    public static string UrlEncode(string text) => Uri.EscapeDataString(text);

    public static bool TryUrlDecode(string text, out string result)
    {
        try
        {
            result = Uri.UnescapeDataString(text.Replace('+', ' '));
            return true;
        }
        catch (Exception)
        {
            result = "";
            return false;
        }
    }

    public static string Base64Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    public static bool TryBase64Decode(string text, out string result)
    {
        result = "";
        var t = RemoveAllWhitespace(text).Replace('-', '+').Replace('_', '/');
        if (t.Length == 0) return false;
        switch (t.Length % 4)
        {
            case 2: t += "=="; break;
            case 3: t += "="; break;
            case 1: return false;
        }
        var buffer = new byte[t.Length * 3 / 4];
        if (!Convert.TryFromBase64String(t, buffer, out var n)) return false;
        try
        {
            result = new UTF8Encoding(false, true).GetString(buffer, 0, n);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false; // binary data, not text
        }
    }

    public static string HtmlEncode(string text) => HtmlEncoder.Default.Encode(text);
    public static string HtmlDecode(string text) => System.Net.WebUtility.HtmlDecode(text);

    // ----- Hashing -----

    public static string Hash(string text, HashAlgorithmKind kind) => HashBytes(Encoding.UTF8.GetBytes(text), kind);

    public static string HashBytes(ReadOnlySpan<byte> data, HashAlgorithmKind kind)
    {
        var hash = kind switch
        {
            HashAlgorithmKind.Md5 => MD5.HashData(data),
            HashAlgorithmKind.Sha1 => SHA1.HashData(data),
            HashAlgorithmKind.Sha256 => SHA256.HashData(data),
            HashAlgorithmKind.Sha384 => SHA384.HashData(data),
            HashAlgorithmKind.Sha512 => SHA512.HashData(data),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        return Convert.ToHexStringLower(hash);
    }

    public static async Task<string> HashStreamAsync(Stream stream, HashAlgorithmKind kind, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        using var alg = IncrementalHash.CreateHash(kind switch
        {
            HashAlgorithmKind.Md5 => HashAlgorithmName.MD5,
            HashAlgorithmKind.Sha1 => HashAlgorithmName.SHA1,
            HashAlgorithmKind.Sha256 => HashAlgorithmName.SHA256,
            HashAlgorithmKind.Sha384 => HashAlgorithmName.SHA384,
            _ => HashAlgorithmName.SHA512,
        });
        var buffer = new byte[1 << 20];
        long total = 0;
        var length = stream.CanSeek ? stream.Length : -1;
        int read;
        while ((read = await stream.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            alg.AppendData(buffer, 0, read);
            total += read;
            if (length > 0) progress?.Report((double)total / length);
        }
        return Convert.ToHexStringLower(alg.GetHashAndReset());
    }

    public static HashAlgorithmKind? ParseHashName(string name) => name.Trim().ToLowerInvariant().Replace("-", "") switch
    {
        "md5" => HashAlgorithmKind.Md5,
        "sha1" => HashAlgorithmKind.Sha1,
        "sha256" or "hash" or "sha" => HashAlgorithmKind.Sha256,
        "sha384" => HashAlgorithmKind.Sha384,
        "sha512" => HashAlgorithmKind.Sha512,
        _ => null,
    };

    // ----- UUID -----

    public static string NewUuid(bool upper = false, bool braces = false, bool hyphens = true)
    {
        var g = Guid.NewGuid().ToString(hyphens ? "D" : "N");
        if (upper) g = g.ToUpperInvariant();
        return braces ? "{" + g + "}" : g;
    }

    /// <summary>Time-ordered UUID version 7 (sortable, good for database keys).</summary>
    public static string NewUuidV7() => Guid.CreateVersion7().ToString();

    // ----- JSON -----

    public static JsonCheck FormatJson(string text, bool indent = true)
    {
        if (string.IsNullOrWhiteSpace(text)) return new JsonCheck(false, null, "empty", null, null);
        try
        {
            using var doc = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow, MaxDepth = 256 });
            var formatted = JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions
            {
                WriteIndented = indent,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            });
            return new JsonCheck(true, formatted, null, null, null);
        }
        catch (JsonException ex)
        {
            return new JsonCheck(false, null, ex.Message.Split(" Path:", 2)[0], ex.LineNumber + 1, ex.BytePositionInLine + 1);
        }
    }

    // ----- Misc -----

    public static string Slugify(string text)
    {
        var folded = Search.TextNormalizer.Normalize(text);
        var sb = new StringBuilder();
        var dash = false;
        foreach (var c in folded)
        {
            if (char.IsAsciiLetterOrDigit(c)) { sb.Append(c); dash = false; }
            else if (!dash && sb.Length > 0) { sb.Append('-'); dash = true; }
        }
        return sb.ToString().TrimEnd('-');
    }
}
