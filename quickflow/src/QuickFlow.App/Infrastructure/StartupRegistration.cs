using Microsoft.Win32;

namespace QuickFlow.App.Infrastructure;

/// <summary>"Start with Windows" via HKCU\...\Run (per user, no admin rights).</summary>
public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "QuickFlow";

    public static bool IsEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(ValueName) is string s && s.Contains(AppPaths.ExePath, StringComparison.OrdinalIgnoreCase);
    }

    public static void Set(bool enabled)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) k.SetValue(ValueName, $"\"{AppPaths.ExePath}\" --minimized");
            else if (k.GetValue(ValueName) is not null) k.DeleteValue(ValueName);
        }
        catch (Exception ex)
        {
            Log.Warn("Startup registration failed: " + ex.GetType().Name);
        }
    }
}
