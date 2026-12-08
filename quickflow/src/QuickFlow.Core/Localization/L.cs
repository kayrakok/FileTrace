using System.Globalization;

namespace QuickFlow.Core.Localization;

public enum AppLanguage
{
    Turkish = 0,
    English = 1,
}

/// <summary>Localized strings. Default language is Turkish. Tables live in <see cref="Strings"/>.</summary>
public static class L
{
    private static AppLanguage _current = AppLanguage.Turkish;

    public static AppLanguage Current
    {
        get => _current;
        set
        {
            if (_current == value) return;
            _current = value;
            LanguageChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    public static event EventHandler? LanguageChanged;

    public static string T(string key) => T(key, _current);

    public static string T(string key, AppLanguage lang)
    {
        if (Strings.Table.TryGetValue(key, out var v))
        {
            var s = v[(int)lang];
            return string.IsNullOrEmpty(s) ? v[0] : s;
        }
        return key; // visible in UI and caught by the localization tests
    }

    public static string F(string key, params object?[] args) => F(key, _current, args);

    public static string F(string key, AppLanguage lang, params object?[] args)
        => string.Format(CultureFor(lang), T(key, lang), args);

    public static CultureInfo CultureFor(AppLanguage lang) =>
        CultureInfo.GetCultureInfo(lang == AppLanguage.Turkish ? "tr-TR" : "en-US");

    public static string Code(AppLanguage lang) => lang == AppLanguage.Turkish ? "tr" : "en";

    public static AppLanguage FromCode(string? code) =>
        code is not null && code.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? AppLanguage.English : AppLanguage.Turkish;
}
