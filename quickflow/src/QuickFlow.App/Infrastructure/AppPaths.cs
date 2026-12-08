using System.IO;
using System.Text.Json;

namespace QuickFlow.App.Infrastructure;

/// <summary>
/// Where QuickFlow keeps its data. Order: --data-dir argument, portable mode (portable.txt next to the exe → .\Data),
/// a user-chosen folder recorded in %LOCALAPPDATA%\QuickFlow\location.json, then %LOCALAPPDATA%\QuickFlow.
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string dataDir, bool portable)
    {
        DataDir = Path.GetFullPath(dataDir);
        IsPortable = portable;
        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(LogDir);
    }

    public string DataDir { get; }
    public bool IsPortable { get; }
    public string DatabasePath => Path.Combine(DataDir, "quickflow.db");
    public string SettingsPath => Path.Combine(DataDir, "settings.json");
    public string LogDir => Path.Combine(DataDir, "logs");
    public string BackupDir => Path.Combine(DataDir, "backups");

    public static string ExeDir => AppContext.BaseDirectory;
    public static string ExePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "QuickFlow.exe");
    public static string DefaultDataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickFlow");
    public static string LocationFile => Path.Combine(DefaultDataDir, "location.json");

    private sealed record Location(string DataDir);

    public static AppPaths Resolve(string? overrideDir)
    {
        if (!string.IsNullOrWhiteSpace(overrideDir)) return new AppPaths(overrideDir, false);
        if (File.Exists(Path.Combine(ExeDir, "portable.txt"))) return new AppPaths(Path.Combine(ExeDir, "Data"), true);
        try
        {
            if (File.Exists(LocationFile))
            {
                var loc = JsonSerializer.Deserialize<Location>(File.ReadAllText(LocationFile));
                if (loc is not null && Path.IsPathFullyQualified(loc.DataDir)) return new AppPaths(loc.DataDir, false);
            }
        }
        catch (Exception) { /* fall back to default */ }
        return new AppPaths(DefaultDataDir, false);
    }

    /// <summary>Records a new data folder (takes effect after restart). Null resets to the default.</summary>
    public static void SetCustomLocation(string? dataDir)
    {
        Directory.CreateDirectory(DefaultDataDir);
        if (dataDir is null)
        {
            if (File.Exists(LocationFile)) File.Delete(LocationFile);
            return;
        }
        File.WriteAllText(LocationFile, JsonSerializer.Serialize(new Location(Path.GetFullPath(dataDir))));
    }
}
