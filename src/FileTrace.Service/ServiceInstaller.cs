using System.ComponentModel;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using FileTrace.Core;

namespace FileTrace.Service;

/// <summary>Registers / removes the Windows service through the Service Control Manager API (used by the installer).</summary>
internal static class ServiceInstaller
{
    private const uint SC_MANAGER_ALL_ACCESS = 0xF003F;
    private const uint SERVICE_ALL_ACCESS = 0xF01FF;
    private const uint SERVICE_WIN32_OWN_PROCESS = 0x10;
    private const uint SERVICE_AUTO_START = 0x2;
    private const uint SERVICE_ERROR_NORMAL = 0x1;
    private const uint SERVICE_NO_CHANGE = 0xFFFFFFFF;
    private const int ERROR_SERVICE_EXISTS = 1073;
    private const int ERROR_SERVICE_DOES_NOT_EXIST = 1060;
    private const int ERROR_SERVICE_MARKED_FOR_DELETE = 1072;
    private const uint SERVICE_CONFIG_DESCRIPTION = 1;
    private const uint SERVICE_CONFIG_FAILURE_ACTIONS = 2;
    private const uint SERVICE_CONFIG_DELAYED_AUTO_START_INFO = 3;
    public const string DisplayName = "FileTrace Tracking Service";

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenSCManagerW(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateServiceW(IntPtr scm, string name, string displayName, uint access, uint type, uint start,
        uint error, string binaryPath, string? group, IntPtr tagId, string? dependencies, string? account, string? password);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenServiceW(IntPtr scm, string name, uint access);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ChangeServiceConfigW(IntPtr svc, uint type, uint start, uint error, string? binaryPath, string? group,
        IntPtr tagId, string? dependencies, string? account, string? password, string? displayName);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ChangeServiceConfig2W(IntPtr svc, uint level, IntPtr info);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DeleteService(IntPtr svc);
    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr h);

    [StructLayout(LayoutKind.Sequential)]
    private struct SC_ACTION { public uint Type; public uint Delay; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SERVICE_FAILURE_ACTIONS
    {
        public uint ResetPeriod;
        public string? RebootMsg;
        public string? Command;
        public uint ActionCount;
        public IntPtr Actions;
    }

    public static int Install(string description)
    {
        var exe = Environment.ProcessPath ?? throw new InvalidOperationException("process path unknown");
        var bin = $"\"{exe}\"";
        var scm = OpenSCManagerW(null, null, SC_MANAGER_ALL_ACCESS);
        if (scm == IntPtr.Zero) throw new Win32Exception();
        try
        {
            var svc = CreateServiceW(scm, AppPaths.ServiceName, DisplayName, SERVICE_ALL_ACCESS, SERVICE_WIN32_OWN_PROCESS,
                SERVICE_AUTO_START, SERVICE_ERROR_NORMAL, bin, null, IntPtr.Zero, null, null, null);
            if (svc == IntPtr.Zero)
            {
                var err = Marshal.GetLastWin32Error();
                if (err != ERROR_SERVICE_EXISTS) throw new Win32Exception(err);
                svc = OpenServiceW(scm, AppPaths.ServiceName, SERVICE_ALL_ACCESS);
                if (svc == IntPtr.Zero) throw new Win32Exception();
                if (!ChangeServiceConfigW(svc, SERVICE_WIN32_OWN_PROCESS, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL, bin, null, IntPtr.Zero, null, null, null, DisplayName))
                    throw new Win32Exception();
            }
            try
            {
                // Delayed automatic start: no impact on boot time.
                var delayed = Marshal.AllocHGlobal(4);
                Marshal.WriteInt32(delayed, 1);
                ChangeServiceConfig2W(svc, SERVICE_CONFIG_DELAYED_AUTO_START_INFO, delayed);
                Marshal.FreeHGlobal(delayed);

                var desc = Marshal.StringToHGlobalUni(description);
                var descPtr = Marshal.AllocHGlobal(IntPtr.Size);
                Marshal.WriteIntPtr(descPtr, desc);
                ChangeServiceConfig2W(svc, SERVICE_CONFIG_DESCRIPTION, descPtr);
                Marshal.FreeHGlobal(descPtr);
                Marshal.FreeHGlobal(desc);

                // Restart after 1 min, 1 min, 5 min; reset the counter after a day.
                var actions = new[] { new SC_ACTION { Type = 1, Delay = 60_000 }, new SC_ACTION { Type = 1, Delay = 60_000 }, new SC_ACTION { Type = 1, Delay = 300_000 } };
                var size = Marshal.SizeOf<SC_ACTION>();
                var arr = Marshal.AllocHGlobal(size * actions.Length);
                for (var i = 0; i < actions.Length; i++) Marshal.StructureToPtr(actions[i], arr + i * size, false);
                var fa = new SERVICE_FAILURE_ACTIONS { ResetPeriod = 86_400, ActionCount = (uint)actions.Length, Actions = arr };
                var faPtr = Marshal.AllocHGlobal(Marshal.SizeOf<SERVICE_FAILURE_ACTIONS>());
                Marshal.StructureToPtr(fa, faPtr, false);
                ChangeServiceConfig2W(svc, SERVICE_CONFIG_FAILURE_ACTIONS, faPtr);
                Marshal.FreeHGlobal(faPtr);
                Marshal.FreeHGlobal(arr);
            }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }

        using var sc = new ServiceController(AppPaths.ServiceName);
        if (sc.Status != ServiceControllerStatus.Running)
        {
            sc.Start();
            sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(60));
        }
        Console.WriteLine($"{AppPaths.ServiceName} kuruldu ve çalışıyor.");
        return 0;
    }

    public static int Uninstall()
    {
        try
        {
            using var sc = new ServiceController(AppPaths.ServiceName);
            if (sc.Status != ServiceControllerStatus.Stopped)
            {
                sc.Stop();
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(60));
            }
        }
        catch (InvalidOperationException) { /* not installed or already stopped */ }

        var scm = OpenSCManagerW(null, null, SC_MANAGER_ALL_ACCESS);
        if (scm == IntPtr.Zero) throw new Win32Exception();
        try
        {
            var svc = OpenServiceW(scm, AppPaths.ServiceName, SERVICE_ALL_ACCESS);
            if (svc == IntPtr.Zero)
            {
                var err = Marshal.GetLastWin32Error();
                if (err == ERROR_SERVICE_DOES_NOT_EXIST) return 0;
                throw new Win32Exception(err);
            }
            try
            {
                if (!DeleteService(svc) && Marshal.GetLastWin32Error() != ERROR_SERVICE_MARKED_FOR_DELETE) throw new Win32Exception();
            }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }
        Console.WriteLine($"{AppPaths.ServiceName} kaldırıldı.");
        return 0;
    }
}
