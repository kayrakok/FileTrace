using System.ComponentModel;
using System.Runtime.InteropServices;
using FileTrace.Core.Model;
using FileTrace.Core.Usn;
using FileTrace.Engine;
using Microsoft.Win32.SafeHandles;

namespace FileTrace.Platform.Windows;

/// <summary>
/// NTFS USN change journal access through DeviceIoControl. All I/O is overlapped so that a waiting read
/// can be cancelled immediately (service stop, drive eject) without polling.
/// </summary>
public sealed unsafe class WindowsUsnVolume : IUsnVolume
{
    private readonly SafeFileHandle _handle;
    private readonly ManualResetEvent _cancel = new(false);
    private readonly string _mount;
    private const int BufferSize = 256 * 1024;
    private readonly IntPtr _buffer;
    private readonly Lock _ioLock = new();

    public WindowsUsnVolume(VolumeInfo info)
    {
        _mount = info.MountPoint ?? throw new ArgumentException("Volume has no mount point.");
        var device = @"\\.\" + _mount.TrimEnd('\\');
        _handle = Native.CreateFileW(device, Native.GENERIC_READ, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE | Native.FILE_SHARE_DELETE,
            IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
        if (_handle.IsInvalid)
        {
            var err = Marshal.GetLastWin32Error();
            _handle.Dispose();
            throw err switch
            {
                Native.ERROR_ACCESS_DENIED => new UnauthorizedAccessException($"Access to volume {_mount} denied."),
                Native.ERROR_NOT_READY or Native.ERROR_FILE_NOT_FOUND or Native.ERROR_PATH_NOT_FOUND or Native.ERROR_NO_SUCH_DEVICE
                    or Native.ERROR_DEVICE_NOT_CONNECTED => new VolumeGoneException($"Volume {_mount} not available.", err),
                _ => new Win32Exception(err),
            };
        }
        _buffer = Marshal.AllocHGlobal(BufferSize);
        RootRef = GetFileId(_mount) ?? throw new VolumeGoneException($"Root of {_mount} not accessible.");
        if (!string.Equals(info.FileSystem, "NTFS", StringComparison.OrdinalIgnoreCase))
            throw new UsnNotSupportedException("usn_not_supported");
    }

    public ulong RootRef { get; }

    /// <summary>Returns the 64-bit file reference number of a file or directory.</summary>
    public static ulong? GetFileId(string path)
    {
        using var h = Native.CreateFileW(path, Native.FILE_READ_ATTRIBUTES, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE | Native.FILE_SHARE_DELETE,
            IntPtr.Zero, Native.OPEN_EXISTING, Native.FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero);
        if (h.IsInvalid) return null;
        if (!Native.GetFileInformationByHandle(h, out var info)) return null;
        return ((ulong)info.FileIndexHigh << 32) | info.FileIndexLow;
    }

    /// <summary>Performs an overlapped DeviceIoControl and waits for completion or cancellation.</summary>
    private int Ioctl(uint code, void* input, int inputSize, void* output, int outputSize, out int error)
    {
        using var done = new ManualResetEvent(false);
        var ov = new NativeOverlapped { EventHandle = done.SafeWaitHandle.DangerousGetHandle() };
        var pov = (NativeOverlapped*)NativeMemory.AllocZeroed((nuint)sizeof(NativeOverlapped));
        try
        {
            *pov = ov;
            int bytes;
            if (Native.DeviceIoControl(_handle, code, input, inputSize, output, outputSize, out bytes, pov))
            {
                error = 0;
                return bytes;
            }
            error = Marshal.GetLastWin32Error();
            if (error != Native.ERROR_IO_PENDING) return 0;
            var which = WaitHandle.WaitAny([done, _cancel]);
            if (which == 1) Native.CancelIoEx(_handle, pov);
            if (!Native.GetOverlappedResult(_handle, pov, out bytes, true))
            {
                error = Marshal.GetLastWin32Error();
                return 0;
            }
            error = 0;
            return bytes;
        }
        finally
        {
            NativeMemory.Free(pov);
        }
    }

    private static Exception Map(int error, string op) => error switch
    {
        Native.ERROR_JOURNAL_NOT_ACTIVE => new JournalNotActiveException(op),
        Native.ERROR_JOURNAL_DELETE_IN_PROGRESS => new JournalDeleteInProgressException(op),
        Native.ERROR_JOURNAL_ENTRY_DELETED => new JournalEntryDeletedException(op),
        Native.ERROR_OPERATION_ABORTED => new ReadCancelledException(),
        Native.ERROR_ACCESS_DENIED => new UnauthorizedAccessException(op),
        Native.ERROR_INVALID_FUNCTION or Native.ERROR_UNRECOGNIZED_VOLUME => new UsnNotSupportedException("usn_not_supported"),
        Native.ERROR_NOT_READY or Native.ERROR_DEVICE_NOT_CONNECTED or Native.ERROR_NO_SUCH_DEVICE or Native.ERROR_INVALID_HANDLE
            or Native.ERROR_FILE_NOT_FOUND => new VolumeGoneException(op, error),
        _ => new UsnException($"{op} failed with Win32 error {error}.", error),
    };

    public UsnJournalData? Query()
    {
        lock (_ioLock)
        {
            Native.USN_JOURNAL_DATA_V0 data;
            var outBuf = stackalloc byte[128];
            var n = Ioctl(Native.FSCTL_QUERY_USN_JOURNAL, null, 0, outBuf, 128, out var err);
            if (err == Native.ERROR_JOURNAL_NOT_ACTIVE || err == Native.ERROR_JOURNAL_DELETE_IN_PROGRESS) return null;
            if (err != 0) throw Map(err, "FSCTL_QUERY_USN_JOURNAL");
            if (n < sizeof(Native.USN_JOURNAL_DATA_V0)) throw new UsnException("Unexpected journal data size.");
            data = *(Native.USN_JOURNAL_DATA_V0*)outBuf;
            return new UsnJournalData(data.UsnJournalID, data.FirstUsn, data.NextUsn, data.LowestValidUsn, data.MaxUsn, data.MaximumSize, data.AllocationDelta);
        }
    }

    public UsnJournalData Create(ulong maximumSize, ulong allocationDelta)
    {
        lock (_ioLock)
        {
            var input = new Native.CREATE_USN_JOURNAL_DATA { MaximumSize = maximumSize, AllocationDelta = allocationDelta };
            Ioctl(Native.FSCTL_CREATE_USN_JOURNAL, &input, sizeof(Native.CREATE_USN_JOURNAL_DATA), null, 0, out var err);
            if (err != 0) throw Map(err, "FSCTL_CREATE_USN_JOURNAL");
        }
        return Query() ?? throw new JournalNotActiveException("journal not active after creation");
    }

    public UsnReadResult Read(long startUsn, ulong journalId, bool wait)
    {
        lock (_ioLock)
        {
            var input = new Native.READ_USN_JOURNAL_DATA_V0
            {
                StartUsn = startUsn,
                ReasonMask = 0xFFFFFFFF,
                ReturnOnlyOnClose = 0,
                // With BytesToWaitFor the call completes only when new records exist. Timeout bounds the wait (seconds).
                Timeout = wait ? 300UL : 0UL,
                BytesToWaitFor = wait ? 1UL : 0UL,
                UsnJournalID = journalId,
            };
            var n = Ioctl(Native.FSCTL_READ_USN_JOURNAL, &input, sizeof(Native.READ_USN_JOURNAL_DATA_V0), (void*)_buffer, BufferSize, out var err);
            if (err != 0) throw Map(err, "FSCTL_READ_USN_JOURNAL");
            if (n < 8) return new UsnReadResult(startUsn, []);
            return UsnRecordParser.ParseReadBuffer(new ReadOnlySpan<byte>((void*)_buffer, n));
        }
    }

    public IEnumerable<MftEntry> EnumerateMft(bool directoriesOnly, CancellationToken ct)
    {
        var start = 0UL;
        var batch = new List<UsnRecord>(4096);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            batch.Clear();
            if (!ReadMftChunk(start, batch, out var next)) yield break;
            foreach (var r in batch)
            {
                if (directoriesOnly && !r.IsDirectory) continue;
                yield return new MftEntry(r.FileRef, r.ParentRef, r.Name, r.IsDirectory);
            }
            if (next == start) yield break;
            start = next;
        }
    }

    private bool ReadMftChunk(ulong start, List<UsnRecord> batch, out ulong next)
    {
        lock (_ioLock)
        {
            var input = new Native.MFT_ENUM_DATA_V0 { StartFileReferenceNumber = start, LowUsn = 0, HighUsn = long.MaxValue };
            var n = Ioctl(Native.FSCTL_ENUM_USN_DATA, &input, sizeof(Native.MFT_ENUM_DATA_V0), (void*)_buffer, BufferSize, out var err);
            next = start;
            if (err == Native.ERROR_HANDLE_EOF) return false;
            if (err != 0) throw Map(err, "FSCTL_ENUM_USN_DATA");
            if (n <= 8) return false;
            var span = new ReadOnlySpan<byte>((void*)_buffer, n);
            next = System.Buffers.Binary.BinaryPrimitives.ReadUInt64LittleEndian(span);
            UsnRecordParser.ParseRecords(span[8..], batch);
            return true;
        }
    }

    public void CancelPendingRead() => _cancel.Set();

    public void Dispose()
    {
        _cancel.Set();
        lock (_ioLock)
        {
            _handle.Dispose();
            Marshal.FreeHGlobal(_buffer);
        }
        _cancel.Dispose();
    }
}
