using System.Text.Json;
using System.Text.Json.Serialization;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Localization;

namespace QuickFlow.Core.Settings;

public enum ThemeMode { System, Dark, Light }

public enum AnimationLevel { Off, Reduced, Full }

public enum WebSearchEngine { Google, Bing, DuckDuckGo, Startpage }

/// <summary>A user-defined launcher entry: keyword → file, folder, application or web address.</summary>
public sealed class CustomCommand
{
    /// <summary>What the user types (one word, e.g. "proje" or "gh").</summary>
    public string Keyword { get; set; } = "";
    public string Title { get; set; } = "";
    /// <summary>Path to a file/folder/program, or an http(s) URL. A URL may contain {query} for the rest of the input.</summary>
    public string Target { get; set; } = "";
}

/// <summary>A shorter word for a built-in command, e.g. "c" → "calc".</summary>
public sealed class CommandAlias
{
    public string Alias { get; set; } = "";
    public string Expansion { get; set; } = "";
}

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    // General
    public string Language { get; set; } = "tr";
    public bool StartWithWindows { get; set; } = true;
    public string Hotkey { get; set; } = "Alt+Space";
    public ThemeMode Theme { get; set; } = ThemeMode.System;
    public AnimationLevel Animations { get; set; } = AnimationLevel.Full;
    public bool ShowTrayIcon { get; set; } = true;
    public bool HideOnFocusLost { get; set; } = true;
    public bool RememberLastQuery { get; set; }
    public bool FirstRunCompleted { get; set; }

    // Search behaviour
    public bool SearchApps { get; set; } = true;
    public bool SearchFiles { get; set; } = true;
    public bool SearchOpenWindows { get; set; } = true;
    public bool ShowWebSearchFallback { get; set; } = true;
    public WebSearchEngine WebSearchEngine { get; set; } = WebSearchEngine.Google;
    public int MaxResults { get; set; } = 8;
    public List<string> FileSearchRoots { get; set; } = [];
    public int FileIndexMaxDepth { get; set; } = 6;
    public bool FileIndexIncludeHidden { get; set; }
    public bool CalculatorAngleDegrees { get; set; } = true;

    // Favorites and personal commands
    public List<ToolId> FavoriteTools { get; set; } = [ToolId.Clipboard, ToolId.Notes, ToolId.Converter, ToolId.TextTools, ToolId.QrStudio, ToolId.Timer];
    public List<CustomCommand> CustomCommands { get; set; } = [];
    public List<CommandAlias> Aliases { get; set; } = [];

    // Clipboard
    public bool ClipboardHistoryEnabled { get; set; } = true;
    public bool ClipboardSkipSensitive { get; set; } = true;
    public bool ClipboardSaveImages { get; set; } = true;
    public int ClipboardRetentionDays { get; set; } = 30;
    public int ClipboardMaxItems { get; set; } = 1000;
    public List<string> ClipboardExcludedApps { get; set; } = [.. Clipboard.ClipboardPolicy.DefaultExcludedApps];
    public bool ClipboardClearOnExit { get; set; }

    // Currency
    public bool CurrencyOnline { get; set; } = true;
    public string DefaultCurrency { get; set; } = "TRY";

    // Notifications & timers
    public bool NotificationsEnabled { get; set; } = true;
    public bool TimerSound { get; set; } = true;

    // Usage learning
    public bool LearnFromUsage { get; set; } = true;

    [JsonIgnore]
    public AppLanguage LanguageEnum => L.FromCode(Language);

    public AppSettings Clone() => JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this, SettingsStore.JsonOptions), SettingsStore.JsonOptions)!;

    /// <summary>Clamps values that came from a hand-edited or old settings file.</summary>
    public void Normalize()
    {
        if (Language is not "tr" and not "en") Language = "tr";
        if (!Hotkeys.HotkeyGesture.TryParse(Hotkey, out _)) Hotkey = Hotkeys.HotkeyGesture.Default.ToString();
        MaxResults = Math.Clamp(MaxResults, 3, 20);
        ClipboardRetentionDays = Math.Clamp(ClipboardRetentionDays, 0, 3650);
        ClipboardMaxItems = Math.Clamp(ClipboardMaxItems, 10, 100_000);
        FileIndexMaxDepth = Math.Clamp(FileIndexMaxDepth, 1, 20);
        FileSearchRoots ??= [];
        FavoriteTools ??= [];
        FavoriteTools = FavoriteTools.Where(t => Enum.IsDefined(t)).Distinct().ToList();
        CustomCommands ??= [];
        CustomCommands = CustomCommands.Where(c => !string.IsNullOrWhiteSpace(c.Keyword) && !string.IsNullOrWhiteSpace(c.Target)).ToList();
        Aliases ??= [];
        Aliases = Aliases.Where(a => !string.IsNullOrWhiteSpace(a.Alias) && !string.IsNullOrWhiteSpace(a.Expansion) && !a.Alias.Contains(' ')).ToList();
        ClipboardExcludedApps ??= [];
        if (DefaultCurrency.Length != 3) DefaultCurrency = "TRY";
    }
}

/// <summary>Reads and writes settings.json atomically (write temp file, then replace).</summary>
public sealed class SettingsStore(string path)
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public string Path { get; } = path;

    /// <summary>Loads settings; a missing or corrupt file gives defaults (a corrupt file is kept as .bak).</summary>
    public AppSettings Load()
    {
        AppSettings? s = null;
        if (File.Exists(Path))
        {
            try
            {
                s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Path), JsonOptions);
            }
            catch (Exception)
            {
                try { File.Copy(Path, Path + ".corrupt.bak", overwrite: true); } catch { }
            }
        }
        s ??= new AppSettings();
        s.Normalize();
        return s;
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
        var tmp = Path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(tmp, Path, overwrite: true);
    }
}
