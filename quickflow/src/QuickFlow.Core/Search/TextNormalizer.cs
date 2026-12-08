using System.Globalization;
using System.Text;

namespace QuickFlow.Core.Search;

/// <summary>
/// Folds text for matching: lower case, Turkish-specific letters mapped to ASCII (ı/İ→i, ş→s, ğ→g, ç→c, ö→o, ü→u)
/// and other diacritics removed. "Çalışma" and "calisma" match each other.
/// </summary>
public static class TextNormalizer
{
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
        {
            switch (ch)
            {
                case 'ı': case 'I': case 'İ': case 'i': sb.Append('i'); continue;
                case 'ş': case 'Ş': sb.Append('s'); continue;
                case 'ğ': case 'Ğ': sb.Append('g'); continue;
                case 'ç': case 'Ç': sb.Append('c'); continue;
                case 'ö': case 'Ö': sb.Append('o'); continue;
                case 'ü': case 'Ü': sb.Append('u'); continue;
            }
            if (ch < 128)
            {
                sb.Append(char.ToLowerInvariant(ch));
                continue;
            }
            var decomposed = ch.ToString().Normalize(NormalizationForm.FormD);
            foreach (var d in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(d) != UnicodeCategory.NonSpacingMark)
                    sb.Append(char.ToLowerInvariant(d));
            }
        }
        return sb.ToString();
    }
}
