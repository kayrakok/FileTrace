using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using FileTrace.App.Hosting;
using FileTrace.App.Localization;
using FileTrace.Core;
using Microsoft.Win32;

namespace FileTrace.App.Services;

/// <summary>
/// FileTrace installs and uninstalls itself: the downloaded FileTrace-x.y.z-win-x64.exe is the app, and the same file
/// is the background service (<c>--service</c>). There is no separate setup, uninstaller or service program, because
/// Smart App Control blocks unknown unsigned helpers one by one, while it lets this single file run.
/// <para>
/// The interactive part (questions, starting the app) runs as the signed-in user. Only the machine-wide part runs
/// elevated, in a second copy of this exe started through UAC with <c>--install-machine</c> or
/// <c>--uninstall-machine</c>: C:\Program Files\FileTrace\FileTrace.exe, the service, %ProgramData%\FileTrace, the Start
/// menu shortcut for all users and the entry in Settings → Apps, whose uninstall command is
/// <c>FileTrace.exe --uninstall</c>.
/// </para>
/// </summary>
public static class Installer
{
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\FileTrace";
    /// <summary>Uninstall entry of the Inno Setup installer used up to 1.0.1.</summary>
    private const string LegacyUninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F1E3C2A-8B4D-4E7A-9C15-3D2F7A9B0E41}_is1";
    private const int ErrorCancelled = 1223;

    public static string InstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FileTrace");
    public static string InstalledExe => Path.Combine(InstallDir, "FileTrace.exe");
    private static string StartMenuLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "FileTrace.lnk");
    private static string CommonDesktopLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), "FileTrace.lnk");
    private static string LogFile => Path.Combine(Path.GetTempPath(), "filetrace-setup.log");
    private static string ExePath => Environment.ProcessPath!;
    public static string Version => typeof(Installer).Assembly.GetName().Version?.ToString(3) ?? "";

    public static bool IsRunningInstalled => SamePath(ExePath, InstalledExe);

    /// <summary>Command-line switches that make FileTrace.exe a setup or uninstall program instead of the app.</summary>
    public static bool IsSetupCommand(string[] args) =>
        args.Contains("--install") || args.Contains("--uninstall") || args.Contains("--install-machine") || args.Contains("--uninstall-machine");

    /// <summary>
    /// A plain start from anywhere but the install folder (typically Downloads): this copy is the setup.
    /// Portable copies (portable.txt next to the exe), development and test runs never offer it.
    /// </summary>
    public static bool ShouldOfferSetup(string[] args, string exeDir, bool isInstalledCopy) =>
        args.Length == 0 && !isInstalledCopy && !Debugger.IsAttached
        && !File.Exists(Path.Combine(exeDir, AppPaths.PortableMarker))
        && !File.Exists(Path.Combine(exeDir, "FileTrace.dll")); // a development build (bin\Debug), not a single-file release

    public static string? InstalledVersion()
    {
        try
        {
            if (!File.Exists(InstalledExe)) return null;
            using var k = Registry.LocalMachine.OpenSubKey(UninstallKey) ?? Registry.LocalMachine.OpenSubKey(LegacyUninstallKey);
            return k?.GetValue("DisplayVersion") as string ?? FileVersionInfo.GetVersionInfo(InstalledExe).ProductVersion ?? "?";
        }
        catch { return null; }
    }

    /// <summary>Runs a setup command line (see <see cref="IsSetupCommand"/>). Returns the process exit code.</summary>
    public static int Run(string[] args)
    {
        var silent = args.Contains("--silent");
        var removeData = args.Contains("--remove-data");
        var i = Array.IndexOf(args, "--parent");
        var parent = i >= 0 && i + 1 < args.Length && int.TryParse(args[i + 1], out var pid) ? pid : 0;
        try
        {
            if (args.Contains("--install-machine")) { InstallMachine(ExePath, parent); return 0; }
            if (args.Contains("--uninstall-machine")) { UninstallMachine(removeData, parent); return 0; }
        }
        catch (Exception ex)
        {
            Log("Failed: " + ex);
            return 2;
        }
        return args.Contains("--uninstall") ? RunUninstall(silent, removeData) : RunSetup(silent);
    }

    /// <summary>Interactive or silent setup, as the signed-in user.</summary>
    private static int RunSetup(bool silent)
    {
        var installed = InstalledVersion();
        if (!silent)
        {
            var body = installed is null ? Loc.T("Setup.Body") : Loc.F("Setup.BodyUpdate", installed, Version);
            if (!Dialogs.Confirm(Loc.F("Setup.Title", Version), body, Loc.T(installed is null ? "Setup.Install" : "Setup.Update")))
                return 1;
        }
        var code = RunMachineStep("--install-machine", silent);
        if (code != 0)
        {
            if (code != 1 && !silent) Dialogs.Error("FileTrace", Loc.F("Setup.Failed", LogFile));
            return code;
        }
        // Per-user part: start with Windows in the tray, as the user chose before or by default.
        try
        {
            var ui = UiSettings.Load();
            if (!ui.AutostartChosen || Autostart.IsEnabled)
            {
                Autostart.Set(true, InstalledExe);
                ui.AutostartChosen = true;
                ui.Save();
            }
        }
        catch (Exception ex) { Log("Autostart: " + ex.Message); }
        if (!silent)
        {
            try { Process.Start(new ProcessStartInfo(InstalledExe) { UseShellExecute = false, WorkingDirectory = InstallDir }); }
            catch (Exception ex) { Log("Start after install: " + ex.Message); }
        }
        return 0;
    }

    /// <summary>Interactive or silent uninstall, as the signed-in user (Settings → Apps runs it this way).</summary>
    private static int RunUninstall(bool silent, bool removeData)
    {
        if (!silent)
        {
            var answer = Dialogs.ConfirmWithOption(Loc.T("Uninstall.Title"), Loc.T("Uninstall.Body"), Loc.T("Uninstall.Ok"),
                Loc.T("Uninstall.RemoveData"), danger: true);
            if (answer is null) return 1;
            removeData = answer.Value;
        }
        var code = RunMachineStep(removeData ? "--uninstall-machine --remove-data" : "--uninstall-machine", silent);
        if (code != 0)
        {
            if (code != 1 && !silent) Dialogs.Error("FileTrace", Loc.F("Uninstall.Failed", LogFile));
            return code;
        }
        try
        {
            Autostart.Set(false);
            if (removeData && Directory.Exists(AppPaths.UserDataFolder)) Directory.Delete(AppPaths.UserDataFolder, true);
        }
        catch (Exception ex) { Log("User cleanup: " + ex.Message); }
        if (!silent) Dialogs.Info("FileTrace", Loc.T("Uninstall.Done"));
        return 0;
    }

    /// <summary>
    /// Runs the machine-wide step in this process when it is already elevated (scripts, CI), otherwise in an elevated
    /// copy of this exe (UAC prompt). Returns 0 on success, 1 when the user declined the prompt, 2 on failure.
    /// </summary>
    private static int RunMachineStep(string arguments, bool silent)
    {
        if (IsElevated) return Run([.. arguments.Split(' '), "--parent", "0"]);
        try
        {
            using var p = Process.Start(new ProcessStartInfo(ExePath, $"{arguments} --parent {Environment.ProcessId}")
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Path.GetTempPath(),
            })!;
            p.WaitForExit();
            return p.ExitCode == 0 ? 0 : 2;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return 1;
        }
        catch (Exception ex)
        {
            Log("Elevation: " + ex.Message);
            return 2;
        }
    }

    private static bool IsElevated
    {
        get
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    /// <summary>Elevated: copies <paramref name="sourceExe"/> to Program Files and registers it with Windows.</summary>
    public static void InstallMachine(string sourceExe, int parentPid)
    {
        Log($"Installing {Version} from {sourceExe}");
        StopEverything(parentPid);
        Directory.CreateDirectory(InstallDir);
        // Up to 1.0.1 FileTrace was installed by Inno Setup as many files, a separate FileTrace.Service.exe and an
        // uninstaller. The folder is FileTrace's own, so everything in it belongs to FileTrace: remove it all.
        foreach (var dir in Directory.GetDirectories(InstallDir)) Retry(() => Directory.Delete(dir, true));
        foreach (var file in Directory.GetFiles(InstallDir))
            if (!SamePath(file, sourceExe)) Retry(() => File.Delete(file));
        if (!SamePath(sourceExe, InstalledExe)) Retry(() => File.Copy(sourceExe, InstalledExe, true));
        Registry.LocalMachine.DeleteSubKeyTree(LegacyUninstallKey, false);

        CreateDataFolder();
        ServiceInstaller.Install(InstalledExe, Loc.T("Setup.ServiceDescription"));
        CreateShortcut(StartMenuLink, InstalledExe);

        using var k = Registry.LocalMachine.CreateSubKey(UninstallKey);
        k.SetValue("DisplayName", "FileTrace");
        k.SetValue("DisplayVersion", Version);
        k.SetValue("Publisher", "kayrakok");
        k.SetValue("DisplayIcon", $"\"{InstalledExe}\",0");
        k.SetValue("InstallLocation", InstallDir);
        k.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
        k.SetValue("QuietUninstallString", $"\"{InstalledExe}\" --uninstall --silent");
        k.SetValue("URLInfoAbout", "https://github.com/kayrakok/FileTrace");
        k.SetValue("NoModify", 1, RegistryValueKind.DWord);
        k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        k.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
        Log($"Installed {Version} to {InstallDir}");
    }

    /// <summary>Elevated: removes the service, the program folder and the registrations.</summary>
    public static void UninstallMachine(bool removeData, int parentPid)
    {
        Log("Uninstalling");
        StopEverything(parentPid);
        ServiceInstaller.Uninstall();
        foreach (var link in new[] { StartMenuLink, CommonDesktopLink })
            if (File.Exists(link)) File.Delete(link);
        Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);
        Registry.LocalMachine.DeleteSubKeyTree(LegacyUninstallKey, false);
        if (removeData && Directory.Exists(AppPaths.MachineDataFolder)) Retry(() => Directory.Delete(AppPaths.MachineDataFolder, true));
        RemoveInstallFolder();
        Log("Uninstalled");
    }

    /// <summary>The service writes %ProgramData%\FileTrace; the app, running as the user, reads it and queues commands.</summary>
    private static void CreateDataFolder()
    {
        var dir = Directory.CreateDirectory(AppPaths.MachineDataFolder);
        var acl = dir.GetAccessControl();
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null),
            FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None, AccessControlType.Allow));
        dir.SetAccessControl(acl);
    }

    /// <summary>Stops the service and every other FileTrace process started from the program folder.</summary>
    private static void StopEverything(int parentPid)
    {
        try
        {
            using var sc = new ServiceController(AppPaths.ServiceName);
            if (sc.Status != ServiceControllerStatus.Stopped)
            {
                Log("Stopping the service");
                sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(60));
            }
        }
        catch (InvalidOperationException) { /* not installed */ }
        catch (System.ServiceProcess.TimeoutException) { Log("The service did not stop in time"); }

        foreach (var name in new[] { "FileTrace", "FileTrace.Service" })
        foreach (var p in Process.GetProcessesByName(name))
        {
            using (p)
            {
                if (p.Id == Environment.ProcessId || p.Id == parentPid) continue;
                try
                {
                    var path = p.MainModule?.FileName;
                    if (path is null || !SamePath(Path.GetDirectoryName(path)!, InstallDir)) continue;
                    Log($"Closing {name} ({p.Id})");
                    p.Kill();
                    p.WaitForExit(10000);
                }
                catch (Exception ex) { Log($"Could not close {p.Id}: {ex.Message}"); }
            }
        }
    }

    /// <summary>
    /// Deletes the program folder. The exe that runs the uninstall lives there, so what cannot be deleted now is removed
    /// by a hidden cmd.exe once those processes have exited (cmd is part of Windows, so Smart App Control allows it).
    /// </summary>
    private static void RemoveInstallFolder()
    {
        if (!Directory.Exists(InstallDir)) return;
        foreach (var file in Directory.GetFiles(InstallDir))
            try { File.Delete(file); } catch { /* running */ }
        foreach (var dir in Directory.GetDirectories(InstallDir))
            try { Directory.Delete(dir, true); } catch { }
        try { Directory.Delete(InstallDir); return; } catch { /* still in use */ }
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetTempPath(),
            Arguments = $"/c for /l %i in (1,1,60) do (ping -n 2 127.0.0.1 >nul & rmdir /s /q \"{InstallDir}\" 2>nul & if not exist \"{InstallDir}\" exit /b 0)",
        });
    }

    private static void CreateShortcut(string link, string target)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(link)!);
            var shellType = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("WScript.Shell");
            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic lnk = shell.CreateShortcut(link);
            lnk.TargetPath = target;
            lnk.WorkingDirectory = Path.GetDirectoryName(target);
            lnk.IconLocation = target + ",0";
            lnk.Description = "FileTrace";
            lnk.Save();
        }
        catch (Exception ex) { Log("Shortcut failed: " + ex.Message); }
    }

    /// <summary>Files can stay locked for a moment after their process has exited.</summary>
    private static void Retry(Action action)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { action(); return; }
            catch (Exception ex) when (attempt < 20 && ex is IOException or UnauthorizedAccessException) { Thread.Sleep(500); }
        }
    }

    /// <summary>Setup and uninstall log to %TEMP%\filetrace-setup.log: the data folders may not exist or may be deleted.</summary>
    private static void Log(string message)
    {
        try { File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{Environment.ProcessId}] {message}{Environment.NewLine}"); }
        catch { }
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
}
