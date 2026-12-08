using System.Windows.Interop;

namespace QuickFlow.App.Infrastructure;

/// <summary>Hidden message-only window that receives WM_HOTKEY and WM_CLIPBOARDUPDATE on the UI thread.</summary>
public sealed class MessageWindow : IDisposable
{
    private readonly HwndSource _source;

    public MessageWindow()
    {
        var p = new HwndSourceParameters("QuickFlowMessageWindow")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ParentWindow = new IntPtr(-3), // HWND_MESSAGE
        };
        _source = new HwndSource(p);
        _source.AddHook(Hook);
    }

    public IntPtr Handle => _source.Handle;

    public event Func<int, IntPtr, IntPtr, bool>? Message;

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (Message is { } m)
            foreach (Func<int, IntPtr, IntPtr, bool> h in m.GetInvocationList())
                if (h(msg, wParam, lParam)) { handled = true; break; }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        _source.RemoveHook(Hook);
        _source.Dispose();
    }
}
