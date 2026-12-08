using System.Text;

namespace QuickFlow.Core.Files;

/// <summary>
/// Reads the local target path from a Windows shortcut (.lnk, MS-SHLLINK format) without COM.
/// Returns null for shortcuts without a local path (e.g. installer-advertised or network shortcuts).
/// </summary>
public static class LnkParser
{
    private const uint HasLinkTargetIdList = 0x1;
    private const uint HasLinkInfo = 0x2;

    public static string? TryGetTarget(string lnkPath)
    {
        try
        {
            var fi = new FileInfo(lnkPath);
            if (!fi.Exists || fi.Length > 1_000_000) return null;
            return TryGetTarget(File.ReadAllBytes(lnkPath));
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static string? TryGetTarget(byte[] data)
    {
        if (data.Length < 0x4C || BitConverter.ToUInt32(data, 0) != 0x4C) return null;
        var flags = BitConverter.ToUInt32(data, 0x14);
        var pos = 0x4C;
        if ((flags & HasLinkTargetIdList) != 0)
        {
            if (pos + 2 > data.Length) return null;
            pos += 2 + BitConverter.ToUInt16(data, pos);
        }
        if ((flags & HasLinkInfo) == 0 || pos + 0x1C > data.Length) return null;
        var infoStart = pos;
        var infoSize = BitConverter.ToUInt32(data, infoStart);
        var headerSize = BitConverter.ToUInt32(data, infoStart + 4);
        var infoFlags = BitConverter.ToUInt32(data, infoStart + 8);
        if (infoStart + infoSize > data.Length || (infoFlags & 1) == 0) return null;
        var localOffset = (int)BitConverter.ToUInt32(data, infoStart + 16);
        var suffixOffset = (int)BitConverter.ToUInt32(data, infoStart + 24);
        string? basePath = null, suffix = null;
        if (headerSize >= 0x24 && infoStart + 0x24 <= data.Length)
        {
            var uLocal = (int)BitConverter.ToUInt32(data, infoStart + 28);
            var uSuffix = (int)BitConverter.ToUInt32(data, infoStart + 32);
            if (uLocal > 0) basePath = ReadUnicodeZ(data, infoStart + uLocal);
            if (uSuffix > 0) suffix = ReadUnicodeZ(data, infoStart + uSuffix);
        }
        basePath ??= ReadAnsiZ(data, infoStart + localOffset);
        suffix ??= suffixOffset > 0 ? ReadAnsiZ(data, infoStart + suffixOffset) : "";
        if (string.IsNullOrEmpty(basePath)) return null;
        return basePath + suffix;
    }

    private static string ReadAnsiZ(byte[] d, int start)
    {
        if (start <= 0 || start >= d.Length) return "";
        var end = Array.IndexOf(d, (byte)0, start);
        if (end < 0) end = d.Length;
        return Encoding.Latin1.GetString(d, start, end - start);
    }

    private static string ReadUnicodeZ(byte[] d, int start)
    {
        if (start <= 0 || start >= d.Length) return "";
        var end = start;
        while (end + 1 < d.Length && (d[end] != 0 || d[end + 1] != 0)) end += 2;
        return Encoding.Unicode.GetString(d, start, end - start);
    }
}
