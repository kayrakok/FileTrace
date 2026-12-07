namespace FileTrace.Core;

/// <summary>Resolves data locations for service-mode (machine wide) and portable/per-user mode.</summary>
public sealed class AppPaths
{
    public const string ServiceName = "FileTraceService";
    public const string PortableMarker = "portable.txt";

    public AppPaths(string dataFolder) => DataFolder = dataFolder;

    public string DataFolder { get; }
    public string SettingsFile => Path.Combine(DataFolder, "settings.json");
    public string SignalFile => Path.Combine(DataFolder, "engine.signal");
    public string LogFolder => Path.Combine(DataFolder, "logs");
    public string BackupFolder => Path.Combine(DataFolder, "backups");
    public string DefaultDatabasePath => Path.Combine(DataFolder, "filetrace.db");
    public string DatabaseLocatorFile => Path.Combine(DataFolder, "database.location");

    /// <summary>Current database path (honours the relocation pointer file).</summary>
    public string DatabasePath
    {
        get
        {
            try
            {
                if (File.Exists(DatabaseLocatorFile))
                {
                    var p = File.ReadAllText(DatabaseLocatorFile).Trim();
                    if (p.Length > 0) return p;
                }
            }
            catch { }
            return DefaultDatabasePath;
        }
    }

    public static string MachineDataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "FileTrace");

    public static string UserDataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FileTrace");

    public static string UserUiFolder => UserDataFolder;

    public static string? PortableDataFolder(string appFolder) =>
        File.Exists(Path.Combine(appFolder, PortableMarker)) ? Path.Combine(appFolder, "Data") : null;
}
