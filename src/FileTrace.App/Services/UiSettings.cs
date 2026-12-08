using System.IO;
using System.Text.Json;
using FileTrace.Core;

namespace FileTrace.App.Services;

/// <summary>Per-user interface preferences (%LOCALAPPDATA%\FileTrace\ui.json).</summary>
public sealed class UiSettings
{
    public string Theme { get; set; } = "Dark";
    /// <summary>Interface language code; empty until first run, when it follows the Windows display language.</summary>
    public string Language { get; set; } = "";
    public bool RunInBackground { get; set; } = true;
    public bool Notifications { get; set; } = true;
    public bool FirstRunCompleted { get; set; }
    /// <summary>Set once autostart was turned on or off (by the installer, the first start or Settings).</summary>
    public bool AutostartChosen { get; set; }
    public double WindowWidth { get; set; } = 1280;
    public double WindowHeight { get; set; } = 820;
    public bool WindowMaximized { get; set; }

    /// <summary>When set (screenshot runs), changes are never written to disk.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool ReadOnly { get; set; }

    private static string FilePath => Path.Combine(AppPaths.UserUiFolder, "ui.json");

    public static UiSettings Load()
    {
        UiSettings? s = null;
        try
        {
            if (File.Exists(FilePath))
                s = JsonSerializer.Deserialize<UiSettings>(File.ReadAllText(FilePath));
        }
        catch { }
        s ??= new UiSettings();
        if (!Localization.Strings.IsSupported(s.Language)) s.Language = DefaultLanguage();
        return s;
    }

    /// <summary>The Windows display language when FileTrace has it, otherwise English (Turkish for Turkish Windows).</summary>
    public static string DefaultLanguage()
    {
        var code = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Localization.Strings.IsSupported(code) ? code : "en";
    }

    public void Save()
    {
        if (ReadOnly) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }
}
