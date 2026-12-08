using System.Text.RegularExpressions;

namespace QuickFlow.Core.Clipboard;

public enum SensitiveKind
{
    None,
    Password,
    CreditCard,
    Iban,
    PrivateKey,
    ApiToken,
    Jwt,
    NationalId,
    OneTimeCode,
}

/// <summary>
/// Heuristics that keep likely secrets out of clipboard history. It errs on the side of NOT saving:
/// a missed note is a small loss, a saved password is not.
/// </summary>
public static partial class SensitiveContentDetector
{
    [GeneratedRegex(@"-----BEGIN ([A-Z ]+ )?PRIVATE KEY-----|-----BEGIN OPENSSH PRIVATE KEY-----|-----BEGIN PGP PRIVATE KEY BLOCK-----")]
    private static partial Regex PrivateKeyRx();

    [GeneratedRegex(@"^eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}$")]
    private static partial Regex JwtRx();

    [GeneratedRegex(@"^(AKIA[0-9A-Z]{16}|ASIA[0-9A-Z]{16}|gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,}|sk-[A-Za-z0-9_-]{20,}|sk_(live|test)_[A-Za-z0-9]{16,}|xox[abposr]-[A-Za-z0-9-]{10,}|AIza[0-9A-Za-z_-]{35}|glpat-[A-Za-z0-9_-]{20,}|npm_[A-Za-z0-9]{36})$")]
    private static partial Regex TokenRx();

    [GeneratedRegex(@"(password|passwd|pwd|parola|şifre|sifre|secret|api[_-]?key|token)\s*[:=]\s*\S+", RegexOptions.IgnoreCase)]
    private static partial Regex AssignmentRx();

    [GeneratedRegex(@"^[A-Z]{2}\d{2}[A-Z0-9]{11,30}$")]
    private static partial Regex IbanShapeRx();

    public static SensitiveKind Detect(string? text)
    {
        if (string.IsNullOrEmpty(text)) return SensitiveKind.None;
        var t = text.Trim();
        if (t.Length == 0) return SensitiveKind.None;

        if (PrivateKeyRx().IsMatch(t)) return SensitiveKind.PrivateKey;
        if (t.Length <= 4096 && AssignmentRx().IsMatch(t) && t.Length < 400) return SensitiveKind.Password;

        // Everything below applies to short single tokens only.
        if (t.Length > 512 || t.Contains('\n')) return SensitiveKind.None;

        if (JwtRx().IsMatch(t)) return SensitiveKind.Jwt;
        if (TokenRx().IsMatch(t)) return SensitiveKind.ApiToken;

        var compact = t.Replace(" ", "").Replace("-", "");
        if (compact.Length is >= 13 and <= 19 && compact.All(char.IsAsciiDigit) && Luhn(compact)) return SensitiveKind.CreditCard;
        var ibanCandidate = t.Replace(" ", "").ToUpperInvariant();
        if (IbanShapeRx().IsMatch(ibanCandidate) && IbanValid(ibanCandidate)) return SensitiveKind.Iban;
        if (t.Length == 11 && t.All(char.IsAsciiDigit) && TcKimlikValid(t)) return SensitiveKind.NationalId;
        if (t.Length is 6 or 8 && t.All(char.IsAsciiDigit)) return SensitiveKind.OneTimeCode;

        if (LooksLikePassword(t)) return SensitiveKind.Password;
        return SensitiveKind.None;
    }

    /// <summary>
    /// A single token of 8–64 characters without spaces that mixes at least three character classes and is not a URL,
    /// e-mail address, path or number. Example: "Tr0ub4dor&amp;3".
    /// </summary>
    public static bool LooksLikePassword(string t)
    {
        if (t.Length is < 8 or > 64) return false;
        if (t.Any(char.IsWhiteSpace)) return false;
        if (t.Contains("://", StringComparison.Ordinal) || t.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) return false;
        if (t.Contains('\\') || (t.Contains('/') && t.Count(c => c == '/') > 1)) return false;
        if (t.Contains('@') && t.IndexOf('.', t.IndexOf('@')) > 0) return false; // e-mail
        if (Guid.TryParse(t, out _)) return false;
        if (t.All(c => char.IsAsciiHexDigit(c))) return false; // hashes, colors
        int lower = 0, upper = 0, digit = 0, symbol = 0;
        foreach (var c in t)
        {
            if (char.IsLower(c)) lower = 1;
            else if (char.IsUpper(c)) upper = 1;
            else if (char.IsDigit(c)) digit = 1;
            else symbol = 1;
        }
        var classes = lower + upper + digit + symbol;
        if (classes < 3) return false;
        // Identifiers like "MyClass.Method_1" or "snake_case_Name2" are common clipboard content: require
        // either a symbol other than . _ - or digits mixed inside letters.
        var strongSymbol = t.Any(c => !char.IsLetterOrDigit(c) && c is not '.' and not '_' and not '-');
        var digitsInside = t.Length > 2 && t[1..^1].Any(char.IsDigit) && t.Count(char.IsDigit) >= 1;
        return strongSymbol || (classes >= 3 && digitsInside && !t.Contains('.'));
    }

    public static bool Luhn(string digits)
    {
        var sum = 0;
        var alt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var n = digits[i] - '0';
            if (alt) { n *= 2; if (n > 9) n -= 9; }
            sum += n;
            alt = !alt;
        }
        return sum % 10 == 0;
    }

    public static bool IbanValid(string iban)
    {
        var rearranged = iban[4..] + iban[..4];
        var remainder = 0;
        foreach (var c in rearranged)
        {
            var v = char.IsDigit(c) ? c - '0' : c - 'A' + 10;
            remainder = v >= 10 ? (remainder * 100 + v) % 97 : (remainder * 10 + v) % 97;
        }
        return remainder == 1;
    }

    /// <summary>Turkish national id number checksum.</summary>
    public static bool TcKimlikValid(string s)
    {
        if (s.Length != 11 || s[0] == '0' || !s.All(char.IsAsciiDigit)) return false;
        var d = s.Select(c => c - '0').ToArray();
        var odd = d[0] + d[2] + d[4] + d[6] + d[8];
        var even = d[1] + d[3] + d[5] + d[7];
        var d10 = ((odd * 7 - even) % 10 + 10) % 10;
        if (d10 != d[9]) return false;
        return d.Take(10).Sum() % 10 == d[10];
    }
}
