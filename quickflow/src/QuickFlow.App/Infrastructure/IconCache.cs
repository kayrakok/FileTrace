using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QuickFlow.App.Infrastructure;

/// <summary>Shell icons for files, folders and shortcuts, loaded off the UI thread and cached (frozen bitmaps).</summary>
public static class IconCache
{
    private static readonly ConcurrentDictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private const int MaxEntries = 800;

    public static ImageSource? Get(string path)
    {
        // Ordinary documents share an icon per extension; executables and shortcuts have their own.
        var ext = Path.GetExtension(path).ToLowerInvariant();
        var perFile = ext is ".exe" or ".lnk" or ".ico" or ".url" or ".appref-ms" or "" || Directory.Exists(path);
        var key = perFile ? path : "ext:" + ext;
        if (Cache.TryGetValue(key, out var img)) return img;
        img = Load(path, !perFile);
        if (Cache.Count > MaxEntries) Cache.Clear();
        Cache[key] = img;
        return img;
    }

    private static ImageSource? Load(string path, bool byExtension)
    {
        try
        {
            var info = new Native.SHFILEINFO();
            var flags = Native.SHGFI_ICON | Native.SHGFI_LARGEICON;
            if (byExtension) flags |= Native.SHGFI_USEFILEATTRIBUTES;
            var r = Native.SHGetFileInfo(path, 0x80 /* FILE_ATTRIBUTE_NORMAL */, ref info, (uint)Marshal.SizeOf<Native.SHFILEINFO>(), flags);
            if (r == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
            try
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally
            {
                Native.DestroyIcon(info.hIcon);
            }
        }
        catch
        {
            return null;
        }
    }

    public static string? TypeName(string path)
    {
        try
        {
            var info = new Native.SHFILEINFO();
            Native.SHGetFileInfo(path, 0x80, ref info, (uint)Marshal.SizeOf<Native.SHFILEINFO>(), Native.SHGFI_TYPENAME | Native.SHGFI_USEFILEATTRIBUTES);
            return string.IsNullOrWhiteSpace(info.szTypeName) ? null : info.szTypeName;
        }
        catch { return null; }
    }
}
