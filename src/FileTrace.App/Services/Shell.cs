using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace FileTrace.App.Services;

public static class Shell
{
    /// <summary>Opens Explorer with the item selected (or the folder if the item no longer exists).</summary>
    public static bool ShowInExplorer(string path)
    {
        try
        {
            if (File.Exists(path) || Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
                return true;
            }
            var parent = Path.GetDirectoryName(path);
            if (parent is not null && Directory.Exists(parent))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{parent}\"") { UseShellExecute = true });
                return true;
            }
        }
        catch { }
        return false;
    }

    public static void OpenFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch { }
    }

    public static void OpenRecycleBin()
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", "shell:RecycleBinFolder") { UseShellExecute = true }); } catch { }
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    public static void CopyText(string text)
    {
        try { Clipboard.SetText(text); } catch { }
    }

    public static string? PickFolder(string title, string? initial = null)
    {
        var d = new OpenFolderDialog { Title = title };
        if (initial is not null && Directory.Exists(initial)) d.InitialDirectory = initial;
        return d.ShowDialog() == true ? d.FolderName : null;
    }

    public static string? SaveFile(string title, string fileName, string filter)
    {
        var d = new SaveFileDialog { Title = title, FileName = fileName, Filter = filter };
        return d.ShowDialog() == true ? d.FileName : null;
    }

    public static string? OpenFile(string title, string filter, string? initialFolder = null)
    {
        var d = new OpenFileDialog { Title = title, Filter = filter };
        if (initialFolder is not null && Directory.Exists(initialFolder)) d.InitialDirectory = initialFolder;
        return d.ShowDialog() == true ? d.FileName : null;
    }
}

/// <summary>Start with Windows via HKCU Run key (no elevation needed).</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "FileTrace";

    public static bool IsEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(ValueName) is string;
        }
    }

    /// <summary>The Run entry: this exe with --background, so signing in starts FileTrace in the tray without a window.</summary>
    public static string Command(string exePath) => $"\"{exePath}\" --background";

    public static void Set(bool enabled) => Set(enabled, Environment.ProcessPath!);

    public static void Set(bool enabled, string exePath)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) k.SetValue(ValueName, Command(exePath));
        else k.DeleteValue(ValueName, false);
    }

    /// <summary>
    /// First start: turns autostart on unless the user already decided (installer task or Settings).
    /// Later starts: if the entry points to another copy of FileTrace or lacks --background, rewrites it.
    /// </summary>
    public static void EnsureOnStartup(UiSettings ui)
    {
        if (!ui.AutostartChosen)
        {
            Set(true);
            ui.AutostartChosen = true;
            ui.Save();
            return;
        }
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        if (k?.GetValue(ValueName) is string current && !string.Equals(current, Command(Environment.ProcessPath!), StringComparison.OrdinalIgnoreCase))
            Set(true);
    }
}
