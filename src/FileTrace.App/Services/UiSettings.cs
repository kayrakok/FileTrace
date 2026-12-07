using System.IO;
using System.Text.Json;
using FileTrace.Core;

namespace FileTrace.App.Services;

/// <summary>Per-user interface preferences (%LOCALAPPDATA%\FileTrace\ui.json).</summary>
public sealed class UiSettings
{
    public string Theme { get; set; } = "Dark";
    public string Language { get; set; } = "tr";
    public bool RunInBackground { get; set; } = true;
    public bool Notifications { get; set; } = true;
    public bool FirstRunCompleted { get; set; }
    public double WindowWidth { get; set; } = 1280;
    public double WindowHeight { get; set; } = 820;
    public bool WindowMaximized { get; set; }

    /// <summary>When set (screenshot runs), changes are never written to disk.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool ReadOnly { get; set; }

    private static string FilePath => Path.Combine(AppPaths.UserUiFolder, "ui.json");

    public static UiSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<UiSettings>(File.ReadAllText(FilePath)) ?? new UiSettings();
        }
        catch { }
        return new UiSettings();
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
