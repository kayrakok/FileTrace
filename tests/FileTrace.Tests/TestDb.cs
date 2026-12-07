using FileTrace.Core.Model;
using FileTrace.Data;

namespace FileTrace.Tests;

public sealed class TestDb : IDisposable
{
    public string Folder { get; } = Directory.CreateTempSubdirectory("filetrace-test").FullName;
    public TraceDatabase Db { get; }
    public TraceStore Store { get; }
    public TraceQueries Q { get; }

    public TestDb()
    {
        Db = TraceDatabase.Open(Path.Combine(Folder, "t.db"));
        Store = new TraceStore(Db);
        Q = new TraceQueries(Db);
    }

    public VolumeRecord AddVolume(string mount = @"C:\", uint serial = 0xAABBCCDD, string fs = "NTFS") =>
        Store.UpsertVolume(new VolumeInfo
        {
            VolumeKey = VolumeInfo.BuildKey(fs, serial), SerialNumber = serial, FileSystem = fs, MountPoint = mount, Label = "Test", DriveKind = DriveKind.Fixed,
        }, DateTime.UtcNow);

    public void Dispose()
    {
        Store.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(Folder, true); } catch { }
    }
}

public static class Ch
{
    public static DateTime T0 = new(2026, 6, 1, 10, 0, 0, DateTimeKind.Utc);
    public static FileChange Created(long vol, ulong frn, string path, int sec = 0, long? size = null, bool dir = false) =>
        new() { VolumeId = vol, FileRef = frn, Kind = FileEventKind.Created, NewPath = path, TimeUtc = T0.AddSeconds(sec), Size = size, IsDirectory = dir, Source = EventSource.UsnJournal, Usn = 1000 + sec };
    public static FileChange Renamed(long vol, ulong frn, string from, string to, int sec, bool dir = false, FileEventKind kind = FileEventKind.Renamed) =>
        new() { VolumeId = vol, FileRef = frn, Kind = kind, OldPath = from, NewPath = to, TimeUtc = T0.AddSeconds(sec), IsDirectory = dir, Source = EventSource.UsnJournal, Usn = 1000 + sec };
    public static FileChange Deleted(long vol, ulong frn, string path, int sec, long? size = null) =>
        new() { VolumeId = vol, FileRef = frn, Kind = FileEventKind.Deleted, OldPath = path, TimeUtc = T0.AddSeconds(sec), Size = size, Source = EventSource.UsnJournal, Usn = 1000 + sec };
    public static FileChange Modified(long vol, ulong frn, string path, int sec) =>
        new() { VolumeId = vol, FileRef = frn, Kind = FileEventKind.Modified, NewPath = path, TimeUtc = T0.AddSeconds(sec), Source = EventSource.UsnJournal, Usn = 1000 + sec };
}
