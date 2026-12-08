using System.Text.RegularExpressions;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Hotkeys;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Settings;

namespace QuickFlow.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Alt+Space", HotkeyModifiers.Alt, "Space", 0x20)]
    [InlineData("ctrl + alt + q", HotkeyModifiers.Control | HotkeyModifiers.Alt, "Q", 0x51)]
    [InlineData("Win+Shift+Space", HotkeyModifiers.Win | HotkeyModifiers.Shift, "Space", 0x20)]
    [InlineData("F12", HotkeyModifiers.None, "F12", 0x7B)]
    [InlineData("Ctrl+5", HotkeyModifiers.Control, "5", 0x35)]
    public void Parses(string text, HotkeyModifiers mods, string key, int vk)
    {
        Assert.True(HotkeyGesture.TryParse(text, out var g));
        Assert.Equal(mods, g.Modifiers);
        Assert.Equal(key, g.Key);
        Assert.Equal(vk, g.VirtualKey);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Space")] // no modifier
    [InlineData("Alt+")]
    [InlineData("Hyper+Space")]
    [InlineData("Alt+NoSuchKey")]
    public void RejectsInvalid(string text) => Assert.False(HotkeyGesture.TryParse(text, out _));

    [Fact]
    public void RoundTripsAndOffersAlternatives()
    {
        foreach (var g in HotkeyGesture.Alternatives.Append(HotkeyGesture.Default))
        {
            Assert.True(g.IsValid);
            Assert.True(HotkeyGesture.TryParse(g.ToString(), out var back));
            Assert.Equal(g, back);
        }
        Assert.Equal("Alt+Space", HotkeyGesture.Default.ToString());
        Assert.DoesNotContain(HotkeyGesture.Default, HotkeyGesture.Alternatives);
    }
}

public class SettingsTests
{
    [Fact]
    public void DefaultsAreSensible()
    {
        var s = new AppSettings();
        Assert.Equal("tr", s.Language);
        Assert.Equal(AppLanguage.Turkish, s.LanguageEnum);
        Assert.Equal("Alt+Space", s.Hotkey);
        Assert.True(s.ClipboardSkipSensitive);
        Assert.Contains("KeePassXC", s.ClipboardExcludedApps);
    }

    [Fact]
    public void SavesLoadsAndSurvivesCorruption()
    {
        using var d = new TempDir();
        var path = Path.Combine(d.Path, "sub", "settings.json");
        var store = new SettingsStore(path);
        Assert.Equal("tr", store.Load().Language); // missing file → defaults
        var s = new AppSettings { Language = "en", Theme = ThemeMode.Light, Hotkey = "Ctrl+Alt+Q" };
        s.CustomCommands.Add(new CustomCommand { Keyword = "p", Target = @"C:\Projeler" });
        store.Save(s);
        var back = store.Load();
        Assert.Equal("en", back.Language);
        Assert.Equal(ThemeMode.Light, back.Theme);
        Assert.Equal("Ctrl+Alt+Q", back.Hotkey);
        Assert.Single(back.CustomCommands);
        Assert.Contains("\"Light\"", File.ReadAllText(path)); // enums as readable strings

        File.WriteAllText(path, "{ this is not json");
        var recovered = store.Load();
        Assert.Equal("tr", recovered.Language);
        Assert.True(File.Exists(path + ".corrupt.bak"));
    }

    [Fact]
    public void NormalizeClampsBadValues()
    {
        var s = new AppSettings { Language = "xx", Hotkey = "nonsense", MaxResults = 999, ClipboardMaxItems = -5, DefaultCurrency = "TOOLONG" };
        s.CustomCommands.Add(new CustomCommand { Keyword = "", Target = "x" });
        s.Aliases.Add(new CommandAlias { Alias = "two words", Expansion = "x" });
        s.FavoriteTools.Add((ToolId)999);
        s.Normalize();
        Assert.Equal("tr", s.Language);
        Assert.Equal("Alt+Space", s.Hotkey);
        Assert.Equal(20, s.MaxResults);
        Assert.Equal(10, s.ClipboardMaxItems);
        Assert.Equal("TRY", s.DefaultCurrency);
        Assert.Empty(s.CustomCommands);
        Assert.Empty(s.Aliases);
        Assert.DoesNotContain((ToolId)999, s.FavoriteTools);
    }

    [Fact]
    public void CloneIsDeep()
    {
        var s = new AppSettings();
        var c = s.Clone();
        c.FavoriteTools.Clear();
        Assert.NotEmpty(s.FavoriteTools);
    }

    [Fact]
    public void AliasExpansion()
    {
        var aliases = new List<CommandAlias> { new() { Alias = "c", Expansion = "calc" } };
        Assert.Equal("calc 1+1", AliasExpander.Expand("c 1+1", aliases));
        Assert.Equal("calc", AliasExpander.Expand("C", aliases));
        Assert.Equal("cc 1", AliasExpander.Expand("cc 1", aliases));
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("www.example.com", true)]
    [InlineData("mailto:a@b.com", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("file:///C:/Windows/System32/cmd.exe", false)]
    [InlineData("ms-settings:", false)]
    [InlineData("http://exa mple.com", false)]
    public void UrlSafetyAllowlist(string url, bool ok) => Assert.Equal(ok, UrlSafety.TryGetSafeUrl(url, out _));
}

public class LocalizationTests
{
    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "QuickFlow.slnx"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("QuickFlow.slnx not found");
    }

    [Fact]
    public void EveryStringHasBothLanguagesAndMatchingPlaceholders()
    {
        var ph = new Regex(@"\{(\d+)(?:[,:][^}]*)?\}");
        foreach (var (key, v) in Strings.Table)
        {
            Assert.Equal(2, v.Length);
            Assert.False(string.IsNullOrWhiteSpace(v[0]), key + " (tr)");
            Assert.False(string.IsNullOrWhiteSpace(v[1]), key + " (en)");
            var a = ph.Matches(v[0]).Select(m => m.Groups[1].Value).Distinct().Order();
            var b = ph.Matches(v[1]).Select(m => m.Groups[1].Value).Distinct().Order();
            Assert.True(a.SequenceEqual(b), $"{key}: placeholders differ");
        }
    }

    [Fact]
    public void EveryKeyUsedInSourceExists()
    {
        var root = Path.Combine(RepoRoot(), "src");
        var missing = new List<string>();
        var code = new Regex(@"L\.[TF]\(""([A-Za-z0-9_.]+)""");
        var xaml = new Regex(@"\{loc:L(?:oc)?\s+(?:Key=)?([A-Za-z0-9_.]+)\}");
        var keyLiteral = new Regex(@"""((?:calc|file|rename)\.error\.[A-Za-z]+)""");
        foreach (var f in Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".cs") || f.EndsWith(".xaml")))
        {
            if (f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") || f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            var text = File.ReadAllText(f);
            foreach (var rx in new[] { code, xaml, keyLiteral })
                foreach (Match m in rx.Matches(text))
                    if (!m.Groups[1].Value.EndsWith(".") && !Strings.Table.ContainsKey(m.Groups[1].Value)) missing.Add($"{Path.GetFileName(f)}: {m.Groups[1].Value}");
        }
        Assert.True(missing.Count == 0, "Missing keys:\n" + string.Join("\n", missing.Distinct()));
    }

    [Fact]
    public void DynamicKeysExist()
    {
        foreach (var id in Enum.GetValues<SystemCommandId>()) Assert.True(Strings.Table.ContainsKey("sys." + id), id.ToString());
        foreach (var t in Enum.GetValues<ToolId>())
        {
            Assert.True(Strings.Table.ContainsKey("tool." + t), t.ToString());
            Assert.True(Strings.Table.ContainsKey("tool." + t + ".desc"), t + ".desc");
        }
        foreach (var c in Enum.GetValues<QuickFlow.Core.Units.UnitCategory>()) Assert.True(Strings.Table.ContainsKey("unitcat." + c.ToString().ToLowerInvariant()));
        foreach (var k in Enum.GetValues<QuickFlow.Core.Clipboard.ClipKind>()) Assert.True(Strings.Table.ContainsKey("clip.kind." + k.ToString().ToLowerInvariant()));
    }

    [Fact]
    public void LanguageSwitchRaisesEvent()
    {
        var raised = 0;
        EventHandler h = (_, _) => raised++;
        L.LanguageChanged += h;
        try
        {
            L.Current = AppLanguage.English;
            Assert.Equal("Copy", L.T("action.copy"));
            L.Current = AppLanguage.Turkish;
            Assert.Equal("Kopyala", L.T("action.copy"));
            Assert.Equal(2, raised);
            Assert.Equal("no.such.key", L.T("no.such.key"));
        }
        finally
        {
            L.LanguageChanged -= h;
            L.Current = AppLanguage.Turkish;
        }
    }
}
