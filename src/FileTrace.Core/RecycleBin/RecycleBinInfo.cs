using System.Buffers.Binary;
using System.Text;

namespace FileTrace.Core.RecycleBin;

/// <summary>Content of a Recycle Bin "$I" metadata file.</summary>
public sealed record RecycleBinInfo(int Version, long OriginalSize, DateTime DeletedUtc, string OriginalPath);

/// <summary>Parser for $I files (Windows Vista+ v1 and Windows 10+ v2 format).</summary>
public static class RecycleBinInfoParser
{
    public static RecycleBinInfo Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 24) throw new FormatException("$I file too short.");
        var version = BinaryPrimitives.ReadInt64LittleEndian(data);
        var size = BinaryPrimitives.ReadInt64LittleEndian(data[8..]);
        var ft = BinaryPrimitives.ReadInt64LittleEndian(data[16..]);
        var deleted = ft > 0 ? DateTime.FromFileTimeUtc(ft) : DateTime.MinValue;
        string path;
        switch (version)
        {
            case 1:
            {
                var raw = data[24..];
                if (raw.Length > 520) raw = raw[..520];
                path = ReadNullTerminated(raw);
                break;
            }
            case 2:
            {
                if (data.Length < 28) throw new FormatException("$I v2 file too short.");
                var chars = BinaryPrimitives.ReadInt32LittleEndian(data[24..]);
                if (chars < 0 || 28 + chars * 2L > data.Length) throw new FormatException("$I v2 path length invalid.");
                path = ReadNullTerminated(data.Slice(28, chars * 2));
                break;
            }
            default:
                throw new FormatException($"Unknown $I version {version}.");
        }
        return new RecycleBinInfo((int)version, size, deleted, path);
    }

    private static string ReadNullTerminated(ReadOnlySpan<byte> raw)
    {
        var s = Encoding.Unicode.GetString(raw);
        var nul = s.IndexOf('\0');
        return nul >= 0 ? s[..nul] : s;
    }

    public static byte[] BuildV2(long size, DateTime deletedUtc, string path)
    {
        var chars = path.Length + 1;
        var b = new byte[28 + chars * 2];
        BinaryPrimitives.WriteInt64LittleEndian(b, 2);
        BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(8), size);
        BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(16), deletedUtc.ToFileTimeUtc());
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(24), chars);
        Encoding.Unicode.GetBytes(path).CopyTo(b, 28);
        return b;
    }

    public static byte[] BuildV1(long size, DateTime deletedUtc, string path)
    {
        var b = new byte[24 + 520];
        BinaryPrimitives.WriteInt64LittleEndian(b, 1);
        BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(8), size);
        BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(16), deletedUtc.ToFileTimeUtc());
        var p = Encoding.Unicode.GetBytes(path);
        p.AsSpan(0, Math.Min(p.Length, 518)).CopyTo(b.AsSpan(24));
        return b;
    }
}
