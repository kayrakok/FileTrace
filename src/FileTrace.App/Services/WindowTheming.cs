using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace FileTrace.App.Services;

/// <summary>Uses the native dark/light title bar (DWMWA_USE_IMMERSIVE_DARK_MODE) to match the app theme.</summary>
public static class WindowTheming
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static bool IsDark { get; set; } = true;

    public static void Apply(Window w)
    {
        try
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            var v = IsDark ? 1 : 0;
            if (DwmSetWindowAttribute(hwnd, 20, ref v, sizeof(int)) != 0)
                DwmSetWindowAttribute(hwnd, 19, ref v, sizeof(int)); // Windows 10 before 20H1
        }
        catch { }
    }
}
