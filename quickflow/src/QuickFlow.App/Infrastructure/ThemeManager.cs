using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using QuickFlow.Core.Settings;

namespace QuickFlow.App.Infrastructure;

/// <summary>Switches the color dictionary (dark/light) and follows the Windows app theme when set to System.</summary>
public sealed class ThemeManager
{
    private ThemeMode _mode = ThemeMode.System;
    private ResourceDictionary? _current;

    public bool IsDark { get; private set; } = true;
    public event EventHandler? Changed;

    public ThemeManager()
    {
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && _mode == ThemeMode.System)
                Application.Current?.Dispatcher.BeginInvoke(() => Apply(_mode));
        };
    }

    public static bool SystemUsesLightTheme()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 1;
        }
        catch { return false; }
    }

    public void Apply(ThemeMode mode)
    {
        _mode = mode;
        var dark = mode switch { ThemeMode.Dark => true, ThemeMode.Light => false, _ => !SystemUsesLightTheme() };
        if (_current is not null && dark == IsDark) return;
        IsDark = dark;
        var dict = new ResourceDictionary { Source = new Uri($"pack://application:,,,/QuickFlow;component/Themes/Colors.{(dark ? "Dark" : "Light")}.xaml") };
        var merged = Application.Current.Resources.MergedDictionaries;
        // Remove every color dictionary, including the one App.xaml loads at startup: with merged
        // dictionaries the last one wins, so a leftover dark dictionary would hide the light one.
        foreach (var old in merged.Where(IsColorDictionary).ToList()) merged.Remove(old);
        merged.Insert(0, dict);
        _current = dict;
        foreach (Window w in Application.Current.Windows) ApplyToWindow(w);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal static bool IsColorDictionary(ResourceDictionary d) => IsColorSource(d.Source);

    internal static bool IsColorSource(Uri? source) =>
        source?.OriginalString.Contains("Themes/Colors.", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Rounded corners and dark title bar on Windows 11; harmless no-ops on Windows 10.</summary>
    public void ApplyToWindow(Window w)
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero) return;
        var dark = IsDark ? 1 : 0;
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        var round = 2; // DWMWCP_ROUND
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
    }
}
