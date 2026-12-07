using System.Buffers.Binary;
using System.Text;

namespace FileTrace.Core.Usn;

/// <summary>
/// Parses raw output buffers of FSCTL_READ_USN_JOURNAL / FSCTL_ENUM_USN_DATA.
/// Layout follows USN_RECORD_V2 and USN_RECORD_V3 from winioctl.h.
/// </summary>
public static class UsnRecordParser
{
    /// <summary>
    /// Parses a READ_USN_JOURNAL output buffer: the first 8 bytes contain the next USN, followed by records.
    /// </summary>
    public static UsnReadResult ParseReadBuffer(ReadOnlySpan<byte> buffer)
    {
        if (buffer.Length < 8) throw new UsnFormatException("Buffer too small for next USN.");
        var next = BinaryPrimitives.ReadInt64LittleEndian(buffer);
        var records = new List<UsnRecord>();
        ParseRecords(buffer[8..], records);
        return new UsnReadResult(next, records);
    }

    /// <summary>Parses a sequence of records (no leading USN).</summary>
    public static void ParseRecords(ReadOnlySpan<byte> data, List<UsnRecord> output)
    {
        var offset = 0;
        while (offset + 8 <= data.Length)
        {
            var length = BinaryPrimitives.ReadInt32LittleEndian(data[offset..]);
            if (length == 0) break;
            if (length < 8 || offset + length > data.Length)
                throw new UsnFormatException($"Invalid record length {length} at offset {offset}.");
            output.Add(ParseRecord(data.Slice(offset, length)));
            // Records are 8 byte aligned; RecordLength already includes padding.
            offset += length;
        }
    }

    public static UsnRecord ParseRecord(ReadOnlySpan<byte> r)
    {
        var major = BinaryPrimitives.ReadUInt16LittleEndian(r[4..]);
        switch (major)
        {
            case 2:
            {
                // RecordLength(4) Major(2) Minor(2) FRN(8) ParentFRN(8) Usn(8) TimeStamp(8) Reason(4)
                // SourceInfo(4) SecurityId(4) FileAttributes(4) FileNameLength(2) FileNameOffset(2) FileName
                if (r.Length < 60) throw new UsnFormatException("V2 record too short.");
                var frn = BinaryPrimitives.ReadUInt64LittleEndian(r[8..]);
                var parent = BinaryPrimitives.ReadUInt64LittleEndian(r[16..]);
                var usn = BinaryPrimitives.ReadInt64LittleEndian(r[24..]);
                var ts = BinaryPrimitives.ReadInt64LittleEndian(r[32..]);
                var reason = BinaryPrimitives.ReadUInt32LittleEndian(r[40..]);
                var attrs = BinaryPrimitives.ReadUInt32LittleEndian(r[52..]);
                var nameLen = BinaryPrimitives.ReadUInt16LittleEndian(r[56..]);
                var nameOff = BinaryPrimitives.ReadUInt16LittleEndian(r[58..]);
                var name = ReadName(r, nameOff, nameLen);
                return new UsnRecord(frn, parent, usn, FromFileTime(ts), (UsnReason)reason, attrs, name, 2);
            }
            case 3:
            {
                // RecordLength(4) Major(2) Minor(2) FRN(16) ParentFRN(16) Usn(8) TimeStamp(8) Reason(4)
                // SourceInfo(4) SecurityId(4) FileAttributes(4) FileNameLength(2) FileNameOffset(2) FileName
                if (r.Length < 76) throw new UsnFormatException("V3 record too short.");
                var frnLow = BinaryPrimitives.ReadUInt64LittleEndian(r[8..]);
                var frnHigh = BinaryPrimitives.ReadUInt64LittleEndian(r[16..]);
                var parentLow = BinaryPrimitives.ReadUInt64LittleEndian(r[24..]);
                var parentHigh = BinaryPrimitives.ReadUInt64LittleEndian(r[32..]);
                if (frnHigh != 0 || parentHigh != 0)
                    throw new UsnFormatException("128-bit file identifiers are not supported (ReFS).");
                var usn = BinaryPrimitives.ReadInt64LittleEndian(r[40..]);
                var ts = BinaryPrimitives.ReadInt64LittleEndian(r[48..]);
                var reason = BinaryPrimitives.ReadUInt32LittleEndian(r[56..]);
                var attrs = BinaryPrimitives.ReadUInt32LittleEndian(r[68..]);
                var nameLen = BinaryPrimitives.ReadUInt16LittleEndian(r[72..]);
                var nameOff = BinaryPrimitives.ReadUInt16LittleEndian(r[74..]);
                var name = ReadName(r, nameOff, nameLen);
                return new UsnRecord(frnLow, parentLow, usn, FromFileTime(ts), (UsnReason)reason, attrs, name, 3);
            }
            default:
                throw new UsnFormatException($"Unsupported USN record version {major}.");
        }
    }

    private static string ReadName(ReadOnlySpan<byte> r, int offset, int length)
    {
        if (offset + length > r.Length || (length & 1) != 0)
            throw new UsnFormatException("File name exceeds record.");
        return Encoding.Unicode.GetString(r.Slice(offset, length));
    }

    public static DateTime FromFileTime(long fileTime)
    {
        if (fileTime <= 0) return DateTime.MinValue;
        try { return DateTime.FromFileTimeUtc(fileTime); }
        catch (ArgumentOutOfRangeException) { return DateTime.MinValue; }
    }

    /// <summary>Builds a V2 record (used by tests and by fake journals).</summary>
    public static byte[] BuildV2(UsnRecord rec)
    {
        var nameBytes = Encoding.Unicode.GetBytes(rec.Name);
        var len = 60 + nameBytes.Length;
        len = (len + 7) & ~7;
        var b = new byte[len];
        var s = b.AsSpan();
        BinaryPrimitives.WriteInt32LittleEndian(s, len);
        BinaryPrimitives.WriteUInt16LittleEndian(s[4..], 2);
        BinaryPrimitives.WriteUInt16LittleEndian(s[6..], 0);
        BinaryPrimitives.WriteUInt64LittleEndian(s[8..], rec.FileRef);
        BinaryPrimitives.WriteUInt64LittleEndian(s[16..], rec.ParentRef);
        BinaryPrimitives.WriteInt64LittleEndian(s[24..], rec.Usn);
        BinaryPrimitives.WriteInt64LittleEndian(s[32..], rec.TimeUtc == DateTime.MinValue ? 0 : rec.TimeUtc.ToFileTimeUtc());
        BinaryPrimitives.WriteUInt32LittleEndian(s[40..], (uint)rec.Reason);
        BinaryPrimitives.WriteUInt32LittleEndian(s[52..], rec.Attributes);
        BinaryPrimitives.WriteUInt16LittleEndian(s[56..], (ushort)nameBytes.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(s[58..], 60);
        nameBytes.CopyTo(s[60..]);
        return b;
    }
}

public sealed class UsnFormatException(string message) : Exception(message);
