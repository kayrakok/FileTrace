using System.Text.Json;
using System.Text.Json.Serialization;

namespace FileTrace.Core.Settings;

/// <summary>
/// Settings used by the tracking engine (shared between UI and service through settings.json in the data folder).
/// </summary>
public sealed class EngineSettings
{
    public bool AutoTrackNewVolumes { get; set; } = true;
    public bool TrackRemovableDrives { get; set; } = true;
    public bool CreateJournalIfMissing { get; set; } = true;
    public bool ImportJournalHistory { get; set; } = true;
    public bool SnapshotNonNtfsDrives { get; set; } = true;
    public int RetentionDays { get; set; } = 365;
    public bool HashEnabled { get; set; }
    public int HashMaxSizeMb { get; set; } = 64;
    public bool RedactPathsInLogs { get; set; } = true;
    public string LogLevel { get; set; } = "Information";
    /// <summary>Custom database file path; null means default location inside the data folder.</summary>
    public string? DatabasePath { get; set; }

    public List<string> ExcludedFolders { get; set; } = DefaultExcludedFolders();
    public List<string> ExcludedExtensions { get; set; } = DefaultExcludedExtensions();

    public static List<string> DefaultExcludedFolders() =>
    [
        @"C:\Windows",
        @"C:\ProgramData\Microsoft",
        @"C:\$WinREAgent",
        @"C:\Windows.old",
        @"System Volume Information",
        @"$Extend",
        @"AppData\Local\Temp",
        @"AppData\Local\Microsoft",
        @"AppData\Local\Packages",
        @"AppData\Local\Google\Chrome\User Data",
        @"AppData\Local\Microsoft\Edge\User Data",
        @"AppData\Roaming\Mozilla\Firefox\Profiles",
        @"AppData\Local\Mozilla\Firefox\Profiles",
        @"AppData\Local\D3DSCache",
        @"AppData\Local\NVIDIA",
        @"AppData\Local\CrashDumps",
        @"ProgramData\FileTrace",
        @"FileTrace\Data",
        @"node_modules\.cache",
        @".git\objects",
    ];

    public static List<string> DefaultExcludedExtensions() =>
        ["tmp", "temp", "etl", "evtx", "pf", "lock", "~*", "~$*", "db-journal", "db-wal", "db-shm", "log"];

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static EngineSettings Load(string file)
    {
        try
        {
            if (File.Exists(file))
            {
                var json = File.ReadAllText(file);
                var s = JsonSerializer.Deserialize<EngineSettings>(json, JsonOptions);
                if (s is not null) return s.Sanitize();
            }
        }
        catch (Exception) { /* fall back to defaults; a corrupt file must never stop tracking */ }
        return new EngineSettings();
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var tmp = file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(tmp, file, overwrite: true);
    }

    public EngineSettings Sanitize()
    {
        RetentionDays = Math.Clamp(RetentionDays, 0, 36500);
        HashMaxSizeMb = Math.Clamp(HashMaxSizeMb, 1, 4096);
        ExcludedFolders ??= [];
        ExcludedExtensions ??= [];
        ExcludedFolders = ExcludedFolders.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        ExcludedExtensions = ExcludedExtensions.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (LogLevel is not ("Debug" or "Information" or "Warning" or "Error")) LogLevel = "Information";
        return this;
    }

    public PathFilter CreateFilter() => new(ExcludedFolders, ExcludedExtensions);

    public EngineSettings Clone() => JsonSerializer.Deserialize<EngineSettings>(JsonSerializer.Serialize(this, JsonOptions), JsonOptions)!;
}
