using System.Text.RegularExpressions;
using FileTrace.App.Localization;

namespace FileTrace.Tests;

public class LocalizationTests
{
    public static TheoryData<string> LanguageCodes()
    {
        var data = new TheoryData<string>();
        foreach (var (code, _) in Strings.Languages) data.Add(code);
        return data;
    }

    [Fact]
    public void EightLanguagesAreOffered()
    {
        Assert.Equal(["tr", "en", "de", "fr", "es", "pt", "ru", "zh"], Strings.Languages.Select(l => l.Code));
        Assert.All(Strings.Languages, l => Assert.True(Strings.IsSupported(l.Code)));
        Assert.False(Strings.IsSupported("xx"));
        Assert.False(Strings.IsSupported(null));
    }

    [Theory]
    [MemberData(nameof(LanguageCodes))]
    public void EveryLanguageHasEveryKeyWithTheSamePlaceholders(string language)
    {
        var table = Strings.Table(language);
        Assert.Equal(Strings.Keys.OrderBy(k => k, StringComparer.Ordinal), table.Keys.OrderBy(k => k, StringComparer.Ordinal));
        foreach (var key in Strings.Keys)
        {
            var reference = Strings.Get("tr", key);
            var text = table[key];
            Assert.False(string.IsNullOrWhiteSpace(text), $"{language}:{key} is empty");
            Assert.Equal(Placeholders(reference), Placeholders(text));
            Assert.Equal(reference.Count(c => c == '\n'), text.Count(c => c == '\n'));
            // Must not throw for any language: the app formats every string with string.Format.
            _ = string.Format(text, "a", "b", "c", "d");
        }
    }

    [Fact]
    public void UnknownLanguageFallsBackAndUnknownKeyReturnsKey()
    {
        // Unknown languages fall back to English, then Turkish.
        Assert.Equal(Strings.Get("en", "Nav.Find"), Strings.Get("xx", "Nav.Find"));
        Assert.Equal("No.Such.Key", Strings.Get("de", "No.Such.Key"));
        Assert.Equal("Einstellungen", Strings.Get("de", "Nav.Settings"));
        Assert.Equal("设置", Strings.Get("zh", "Nav.Settings"));
    }

    [Fact]
    public void EveryKeyUsedByTheAppExists()
    {
        var root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "FileTrace.slnx"))) root = Path.GetDirectoryName(root);
        Assert.SkipWhen(root is null, "Source tree not available.");
        var app = Path.Combine(root!, "src", "FileTrace.App");
        var pattern = new Regex(@"\{l:T (?<k>[A-Za-z0-9_.]+)\}|Loc\.[TF]\(""(?<k>[A-Za-z0-9_.]+)""");
        var missing = new List<string>();
        var count = 0;
        foreach (var file in Directory.EnumerateFiles(app, "*.*", SearchOption.AllDirectories)
                     .Where(f => (f.EndsWith(".xaml") || f.EndsWith(".cs")) && !f.Contains($"{Path.DirectorySeparatorChar}Localization{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            foreach (Match m in pattern.Matches(File.ReadAllText(file)))
            {
                count++;
                var key = m.Groups["k"].Value;
                if (key.EndsWith('.')) continue; // prefix of a key completed at run time, e.g. "Nav." + page
                if (!Strings.Keys.Contains(key)) missing.Add($"{Path.GetFileName(file)}: {key}");
            }
        }
        Assert.True(count > 100, $"Only {count} key uses found; the scan pattern is probably wrong.");
        Assert.Empty(missing);
    }

    private static string[] Placeholders(string s) =>
        Regex.Matches(s, @"\{\d+\}").Select(m => m.Value).OrderBy(x => x, StringComparer.Ordinal).ToArray();
}
