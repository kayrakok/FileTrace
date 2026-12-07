using System.Security.Principal;
using FileTrace.Core.RecycleBin;

namespace FileTrace.Platform.Windows;

public sealed record RecycleBinItem(string Drive, string InfoFile, string DataPath, bool DataExists, bool IsDirectory, RecycleBinInfo Info);

/// <summary>Reads the current user's Recycle Bin ($Recycle.Bin\&lt;SID&gt;\$I* metadata) on all local drives.</summary>
public static class RecycleBinScanner
{
    public static string CurrentUserSid => WindowsIdentity.GetCurrent().User?.Value ?? "";

    public static List<RecycleBinItem> Scan()
    {
        var sid = CurrentUserSid;
        var items = new List<RecycleBinItem>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady || d.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
                var folder = Path.Combine(d.RootDirectory.FullName, "$Recycle.Bin", sid);
                if (!Directory.Exists(folder)) continue;
                foreach (var info in Directory.EnumerateFiles(folder, "$I*"))
                {
                    try
                    {
                        var parsed = RecycleBinInfoParser.Parse(File.ReadAllBytes(info));
                        var data = Path.Combine(folder, "$R" + Path.GetFileName(info)[2..]);
                        var isDir = Directory.Exists(data);
                        items.Add(new RecycleBinItem(d.RootDirectory.FullName, info, data, isDir || File.Exists(data), isDir, parsed));
                    }
                    catch (Exception) { /* unreadable entry: skip */ }
                }
            }
            catch (Exception) { }
        }
        return items.OrderByDescending(i => i.Info.DeletedUtc).ToList();
    }

    /// <summary>
    /// Copies a recycled item to <paramref name="targetFolder"/> without overwriting anything. The item stays in the
    /// Recycle Bin (non-destructive). Returns the created path.
    /// </summary>
    public static string RecoverCopy(RecycleBinItem item, string targetFolder)
    {
        if (!item.DataExists) throw new FileNotFoundException("Öğenin içeriği Geri Dönüşüm Kutusu'nda bulunamadı.");
        Directory.CreateDirectory(targetFolder);
        var name = Path.GetFileName(item.Info.OriginalPath.TrimEnd('\\'));
        var target = UniquePath(targetFolder, name);
        if (item.IsDirectory) CopyDirectory(item.DataPath, target);
        else File.Copy(item.DataPath, target, overwrite: false);
        return target;
    }

    public static string UniquePath(string folder, string name)
    {
        var target = Path.Combine(folder, name);
        if (!File.Exists(target) && !Directory.Exists(target)) return target;
        var stem = Path.GetFileNameWithoutExtension(name);
        var ext = Path.GetExtension(name);
        for (var i = 1; ; i++)
        {
            target = Path.Combine(folder, $"{stem} (kurtarılan {i}){ext}");
            if (!File.Exists(target) && !Directory.Exists(target)) return target;
        }
    }

    private static void CopyDirectory(string source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (var f in Directory.EnumerateFiles(source)) File.Copy(f, Path.Combine(target, Path.GetFileName(f)), overwrite: false);
        foreach (var d in Directory.EnumerateDirectories(source)) CopyDirectory(d, Path.Combine(target, Path.GetFileName(d)));
    }
}
