using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using FileTrace.Core.Model;
using FileTrace.Engine;

namespace FileTrace.Platform.Windows;

/// <summary>Windows implementation of the engine's platform services.</summary>
public sealed class WindowsPlatform : PlatformBase
{
    private static readonly Lazy<bool> Elevated = new(() =>
    {
        using var id = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator) || id.IsSystem;
    });

    static WindowsPlatform()
    {
        // Never show "insert a disk" dialogs for empty card readers.
        Native.SetErrorMode(Native.SEM_FAILCRITICALERRORS);
    }

    public override bool IsElevated => Elevated.Value;

    public static bool IsRunningElevated => Elevated.Value;

    public override IReadOnlyList<VolumeInfo> GetVolumes()
    {
        var list = new List<VolumeInfo>();
        var name = new StringBuilder(260);
        var find = Native.FindFirstVolumeW(name, name.Capacity);
        if (find == new IntPtr(-1)) return FallbackVolumes();
        try
        {
            do
            {
                var guidPath = name.ToString();
                var info = Describe(guidPath);
                if (info is not null) list.Add(info);
                name.Clear();
            } while (Native.FindNextVolumeW(find, name, name.Capacity));
        }
        finally
        {
            Native.FindVolumeClose(find);
        }
        return list;
    }

    private static VolumeInfo? Describe(string guidPath)
    {
        var mount = GetMountPoints(guidPath).FirstOrDefault(m => m.Length == 3 && m[1] == ':');
        var type = Native.GetDriveTypeW(guidPath);
        var kind = type switch
        {
            Native.DRIVE_FIXED => DriveKind.Fixed,
            Native.DRIVE_REMOVABLE => DriveKind.Removable,
            Native.DRIVE_REMOTE => DriveKind.Network,
            Native.DRIVE_CDROM => DriveKind.CdRom,
            Native.DRIVE_RAMDISK => DriveKind.Ram,
            _ => DriveKind.Unknown,
        };
        if (kind is DriveKind.CdRom or DriveKind.Unknown) return null;
        var label = new StringBuilder(261);
        var fs = new StringBuilder(261);
        if (!Native.GetVolumeInformationW(guidPath, label, label.Capacity, out var serial, out _, out _, fs, fs.Capacity))
            return null; // no media / not formatted
        Native.GetDiskFreeSpaceExW(guidPath, out var free, out var total, out _);
        return new VolumeInfo
        {
            VolumeKey = VolumeInfo.BuildKey(fs.ToString(), serial),
            GuidPath = guidPath,
            SerialNumber = serial,
            Label = label.ToString(),
            FileSystem = fs.ToString(),
            MountPoint = mount,
            DriveKind = kind,
            TotalSize = (long)total,
            FreeSpace = (long)free,
        };
    }

    private static List<string> GetMountPoints(string guidPath)
    {
        var buf = new char[1024];
        if (!Native.GetVolumePathNamesForVolumeNameW(guidPath, buf, buf.Length, out var len))
        {
            if (Marshal.GetLastWin32Error() != Native.ERROR_MORE_DATA) return [];
            buf = new char[len];
            if (!Native.GetVolumePathNamesForVolumeNameW(guidPath, buf, buf.Length, out len)) return [];
        }
        return new string(buf, 0, Math.Max(0, len)).Split('\0', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    private static List<VolumeInfo> FallbackVolumes()
    {
        var list = new List<VolumeInfo>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady) continue;
                var kind = d.DriveType switch { DriveType.Fixed => DriveKind.Fixed, DriveType.Removable => DriveKind.Removable, _ => DriveKind.Unknown };
                if (kind == DriveKind.Unknown) continue;
                Native.GetVolumeInformationW(d.RootDirectory.FullName, null, 0, out var serial, out _, out _, null, 0);
                list.Add(new VolumeInfo
                {
                    VolumeKey = VolumeInfo.BuildKey(d.DriveFormat, serial), SerialNumber = serial, Label = d.VolumeLabel, FileSystem = d.DriveFormat,
                    MountPoint = d.RootDirectory.FullName, DriveKind = kind, TotalSize = d.TotalSize, FreeSpace = d.AvailableFreeSpace,
                });
            }
            catch (IOException) { }
        }
        return list;
    }

    public override IDisposable? SubscribeVolumeChanges(Action onChanged)
    {
        try { return new VolumeArrivalNotification(onChanged); }
        catch (Exception) { return null; }
    }

    public override IUsnVolume OpenUsnVolume(VolumeInfo volume) => new WindowsUsnVolume(volume);

    public override IDisposable? RegisterRemovalNotification(VolumeInfo volume, Action onQueryRemove, Action onRemoveFailed, Action onRemoved)
    {
        if (string.IsNullOrEmpty(volume.MountPoint)) return null;
        try { return new VolumeRemovalNotification(volume.MountPoint, onQueryRemove, onRemoveFailed, onRemoved); }
        catch (Exception) { return null; }
    }

    public override FileStat? Stat(string fullPath)
    {
        using var h = Native.CreateFileW(fullPath, Native.FILE_READ_ATTRIBUTES, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE | Native.FILE_SHARE_DELETE,
            IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero);
        if (h.IsInvalid) return null;
        if (!Native.GetFileInformationByHandle(h, out var i)) return null;
        var isDir = (i.FileAttributes & 0x10) != 0;
        return new FileStat(
            isDir ? 0 : ((long)i.FileSizeHigh << 32) | i.FileSizeLow,
            DateTime.FromFileTimeUtc(i.LastWriteTime),
            isDir,
            ((ulong)i.FileIndexHigh << 32) | i.FileIndexLow);
    }
}
