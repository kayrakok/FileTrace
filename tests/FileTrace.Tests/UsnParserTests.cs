using FileTrace.Core.Usn;
using System.Buffers.Binary;
using System.Text;

namespace FileTrace.Tests;

public class UsnParserTests
{
    [Fact]
    public void ParsesV2RecordRoundTrip()
    {
        var t = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);
        var rec = new UsnRecord(0x0001000000000123, 0x0005000000000005, 123456, t, UsnReason.RenameNewName | UsnReason.Close, 0x20, "Rapor_ğüşİ.docx");
        var bytes = UsnRecordParser.BuildV2(rec);
        Assert.Equal(0, bytes.Length % 8);
        var parsed = UsnRecordParser.ParseRecord(bytes);
        Assert.Equal(rec, parsed);
    }

    [Fact]
    public void ParsesReadBufferWithMultipleRecords()
    {
        var a = new UsnRecord(1, 5, 100, DateTime.UtcNow.Date, UsnReason.FileCreate, 0x10, "klasör");
        var b = new UsnRecord(2, 1, 200, DateTime.UtcNow.Date, UsnReason.FileDelete | UsnReason.Close, 0x20, "a.txt");
        var ra = UsnRecordParser.BuildV2(a);
        var rb = UsnRecordParser.BuildV2(b);
        var buf = new byte[8 + ra.Length + rb.Length];
        BinaryPrimitives.WriteInt64LittleEndian(buf, 999);
        ra.CopyTo(buf, 8);
        rb.CopyTo(buf, 8 + ra.Length);
        var result = UsnRecordParser.ParseReadBuffer(buf);
        Assert.Equal(999, result.NextUsn);
        Assert.Equal(2, result.Records.Count);
        Assert.True(result.Records[0].IsDirectory);
        Assert.Equal("a.txt", result.Records[1].Name);
        Assert.True(result.Records[1].Has(UsnReason.FileDelete));
    }

    [Fact]
    public void ParsesV3RecordWith64BitIds()
    {
        var name = Encoding.Unicode.GetBytes("x.bin");
        var len = (76 + name.Length + 7) & ~7;
        var b = new byte[len];
        BinaryPrimitives.WriteInt32LittleEndian(b, len);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(4), 3);
        BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(8), 77);
        BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(24), 5);
        BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(40), 4242);
        BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(48), new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).ToFileTimeUtc());
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(56), (uint)UsnReason.Close);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(72), (ushort)name.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(74), 76);
        name.CopyTo(b, 76);
        var r = UsnRecordParser.ParseRecord(b);
        Assert.Equal(77UL, r.FileRef);
        Assert.Equal(5UL, r.ParentRef);
        Assert.Equal(4242, r.Usn);
        Assert.Equal("x.bin", r.Name);
        Assert.Equal(3, r.MajorVersion);
    }

    [Fact]
    public void RejectsCorruptLength()
    {
        var buf = new byte[8 + 16];
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(8), 500);
        Assert.Throws<UsnFormatException>(() => UsnRecordParser.ParseReadBuffer(buf));
    }

    [Fact]
    public void JournalContinuityDetection()
    {
        var data = new UsnJournalData(10, 5000, 9000, 5000, long.MaxValue, 0, 0);
        Assert.Equal(JournalContinuity.FirstRun, JournalStateEvaluator.Evaluate(null, null, data));
        Assert.Equal(JournalContinuity.Continue, JournalStateEvaluator.Evaluate(10, 6000, data));
        Assert.Equal(JournalContinuity.Continue, JournalStateEvaluator.Evaluate(10, 9000, data));
        Assert.Equal(JournalContinuity.JournalReset, JournalStateEvaluator.Evaluate(11, 6000, data));
        Assert.Equal(JournalContinuity.Wrapped, JournalStateEvaluator.Evaluate(10, 4000, data));
        Assert.Equal(JournalContinuity.CursorInvalid, JournalStateEvaluator.Evaluate(10, 9500, data));
    }
}
