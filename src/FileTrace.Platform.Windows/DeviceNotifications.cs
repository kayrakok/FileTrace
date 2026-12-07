using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FileTrace.Platform.Windows;

/// <summary>Notifies about volume interface arrival/removal (USB drives, VHDs, ...) via CM_Register_Notification.</summary>
internal sealed class VolumeArrivalNotification : IDisposable
{
    private readonly Native.CmNotifyCallback _callback;
    private readonly Action _onChanged;
    private IntPtr _handle;
    private Timer? _followUp;

    public VolumeArrivalNotification(Action onChanged)
    {
        _onChanged = onChanged;
        _callback = Callback;
        var filter = Marshal.AllocHGlobal(Native.CM_NOTIFY_FILTER_SIZE);
        try
        {
            unsafe { NativeMemoryClear(filter, Native.CM_NOTIFY_FILTER_SIZE); }
            Marshal.WriteInt32(filter, 0, Native.CM_NOTIFY_FILTER_SIZE);
            Marshal.WriteInt32(filter, 4, 0);
            Marshal.WriteInt32(filter, 8, Native.CM_NOTIFY_FILTER_TYPE_DEVICEINTERFACE);
            Marshal.StructureToPtr(Native.GUID_DEVINTERFACE_VOLUME, filter + 16, false);
            var cr = Native.CM_Register_Notification(filter, IntPtr.Zero, _callback, out _handle);
            if (cr != 0) throw new InvalidOperationException($"CM_Register_Notification failed: {cr}");
        }
        finally
        {
            Marshal.FreeHGlobal(filter);
        }
    }

    internal static unsafe void NativeMemoryClear(IntPtr p, int size) => NativeMemory.Clear((void*)p, (nuint)size);

    private int Callback(IntPtr hNotify, IntPtr context, int action, IntPtr eventData, int size)
    {
        if (action is Native.CM_NOTIFY_ACTION_DEVICEINTERFACEARRIVAL or Native.CM_NOTIFY_ACTION_DEVICEINTERFACEREMOVAL)
        {
            ThreadPool.QueueUserWorkItem(_ => _onChanged());
            // Drive letters are assigned shortly after the interface arrives: check again a little later.
            _followUp?.Dispose();
            _followUp = new Timer(_ => _onChanged(), null, 5000, Timeout.Infinite);
        }
        return 0;
    }

    public void Dispose()
    {
        if (_handle != IntPtr.Zero)
        {
            Native.CM_Unregister_Notification(_handle);
            _handle = IntPtr.Zero;
        }
        _followUp?.Dispose();
        GC.KeepAlive(_callback);
    }
}

/// <summary>
/// Watches a volume handle for query-remove so that all handles can be closed before the user ejects the drive
/// (otherwise Windows reports "this device is currently in use").
/// </summary>
internal sealed class VolumeRemovalNotification : IDisposable
{
    private readonly string _mount;
    private readonly Action _onQueryRemove, _onRemoveFailed, _onRemoved;
    private readonly Native.CmNotifyCallback _callback;
    private SafeFileHandle? _deviceHandle;
    private IntPtr _registration;
    private volatile bool _disposed;
    private readonly Lock _lock = new();

    public VolumeRemovalNotification(string mount, Action onQueryRemove, Action onRemoveFailed, Action onRemoved)
    {
        _mount = mount;
        _onQueryRemove = onQueryRemove;
        _onRemoveFailed = onRemoveFailed;
        _onRemoved = onRemoved;
        _callback = Callback;
        Register();
    }

    private void Register()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _deviceHandle = Native.CreateFileW(@"\\.\" + _mount.TrimEnd('\\'), 0, Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE | Native.FILE_SHARE_DELETE,
                IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
            if (_deviceHandle.IsInvalid) { _deviceHandle.Dispose(); _deviceHandle = null; return; }
            var filter = Marshal.AllocHGlobal(Native.CM_NOTIFY_FILTER_SIZE);
            try
            {
                VolumeArrivalNotification.NativeMemoryClear(filter, Native.CM_NOTIFY_FILTER_SIZE);
                Marshal.WriteInt32(filter, 0, Native.CM_NOTIFY_FILTER_SIZE);
                Marshal.WriteInt32(filter, 8, Native.CM_NOTIFY_FILTER_TYPE_DEVICEHANDLE);
                Marshal.WriteIntPtr(filter, 16, _deviceHandle.DangerousGetHandle());
                if (Native.CM_Register_Notification(filter, IntPtr.Zero, _callback, out _registration) != 0)
                {
                    _registration = IntPtr.Zero;
                    _deviceHandle.Dispose();
                    _deviceHandle = null;
                }
            }
            finally { Marshal.FreeHGlobal(filter); }
        }
    }

    private int Callback(IntPtr hNotify, IntPtr context, int action, IntPtr eventData, int size)
    {
        switch (action)
        {
            case Native.CM_NOTIFY_ACTION_DEVICEQUERYREMOVE:
                try { _onQueryRemove(); } catch { }
                lock (_lock) { _deviceHandle?.Dispose(); _deviceHandle = null; }
                break;
            case Native.CM_NOTIFY_ACTION_DEVICEQUERYREMOVEFAILED:
                // Re-register on another thread (unregistering inside the callback deadlocks).
                ThreadPool.QueueUserWorkItem(_ => { Unregister(); Register(); _onRemoveFailed(); });
                break;
            case Native.CM_NOTIFY_ACTION_DEVICEREMOVEPENDING:
            case Native.CM_NOTIFY_ACTION_DEVICEREMOVECOMPLETE:
                lock (_lock) { _deviceHandle?.Dispose(); _deviceHandle = null; }
                ThreadPool.QueueUserWorkItem(_ => { Unregister(); _onRemoved(); });
                break;
        }
        return 0;
    }

    private void Unregister()
    {
        IntPtr reg;
        lock (_lock) { reg = _registration; _registration = IntPtr.Zero; }
        if (reg != IntPtr.Zero) Native.CM_Unregister_Notification(reg);
        lock (_lock) { _deviceHandle?.Dispose(); _deviceHandle = null; }
    }

    public void Dispose()
    {
        _disposed = true;
        Unregister();
        GC.KeepAlive(_callback);
    }
}
