using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using QuickFlow.Core.Files;
using QuickFlow.Core.Search;

namespace QuickFlow.App.Infrastructure;

/// <summary>Start menu shortcuts (user + all users), packaged (Store) apps and open top-level windows.</summary>
public sealed partial class WindowsAppSource : IAppSource
{
    private static readonly string[] SkipWords =
    [
        "uninstall", "kaldır", "kaldir", "readme", "beni oku", "release notes", "documentation", "help", "yardım", "license", "lisans",
        "website", "web sitesi", "manual", "changelog", "what's new",
    ];

    [GeneratedRegex(@"^[A-Za-z0-9._-]+_[a-z0-9]{13}![A-Za-z0-9._-]+$")]
    private static partial Regex AumidRx();

    public static bool IsValidAumid(string s) => AumidRx().IsMatch(s);

    public IReadOnlyList<AppEntry> ScanApps(CancellationToken ct)
    {
        var list = new List<AppEntry>();
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
        };
        foreach (var root in roots.Where(r => !string.IsNullOrEmpty(r) && Directory.Exists(r)))
        {
            var depth = root.Contains("Desktop", StringComparison.OrdinalIgnoreCase) ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(root, "*.*", new EnumerationOptions { RecurseSubdirectories = depth == SearchOption.AllDirectories, IgnoreInaccessible = true, MaxRecursionDepth = 6 }); }
            catch { continue; }
            foreach (var f in files)
            {
                if (ct.IsCancellationRequested) return list;
                var ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext is not ".lnk" and not ".appref-ms" and not ".url") continue;
                var name = Path.GetFileNameWithoutExtension(f);
                var lower = name.ToLowerInvariant();
                if (SkipWords.Any(lower.Contains)) continue;
                string? exe = ext == ".lnk" ? LnkParser.TryGetTarget(f) : null;
                if (exe is not null)
                {
                    var tExt = Path.GetExtension(exe).ToLowerInvariant();
                    if (tExt is ".txt" or ".html" or ".htm" or ".pdf" or ".chm" or ".url") continue;
                }
                list.Add(new AppEntry("lnk:" + name.ToLowerInvariant(), name, f, false, f, exe is null ? null : Path.GetDirectoryName(exe))
                {
                    NormalizedExe = exe is null ? "" : TextNormalizer.Normalize(Path.GetFileNameWithoutExtension(exe)),
                });
            }
        }
        try { list.AddRange(ScanPackagedApps(ct)); }
        catch (Exception ex) { Log.Warn("Packaged app scan failed: " + ex.GetType().Name); }
        return list;
    }

    /// <summary>Enumerates shell:AppsFolder on an STA thread and keeps packaged apps (AUMID targets).</summary>
    private static List<AppEntry> ScanPackagedApps(CancellationToken ct)
    {
        var result = new List<AppEntry>();
        var t = new Thread(() =>
        {
            try
            {
                var type = Type.GetTypeFromProgID("Shell.Application");
                if (type is null) return;
                dynamic shell = Activator.CreateInstance(type)!;
                dynamic folder = shell.NameSpace("shell:AppsFolder");
                if (folder is null) return;
                foreach (dynamic item in folder.Items())
                {
                    if (ct.IsCancellationRequested) break;
                    string name = item.Name;
                    string path = item.Path;
                    if (string.IsNullOrWhiteSpace(name) || !IsValidAumid(path)) continue;
                    result.Add(new AppEntry("pkg:" + path.ToLowerInvariant(), name, path, true, null, null));
                }
            }
            catch (Exception ex)
            {
                Log.Warn("AppsFolder enumeration: " + ex.GetType().Name);
            }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.IsBackground = true;
        t.Start();
        t.Join(TimeSpan.FromSeconds(15));
        return result;
    }

    public IReadOnlyList<OpenWindowEntry> GetOpenWindows()
    {
        var list = new List<OpenWindowEntry>();
        var self = Environment.ProcessId;
        var names = new Dictionary<uint, (string Name, string? Path)>();
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            if (Native.GetWindow(h, 4) != IntPtr.Zero) return true; // owned window
            if ((Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE) & Native.WS_EX_TOOLWINDOW) != 0) return true;
            if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out var cloaked, 4) == 0 && cloaked != 0) return true;
            var title = Native.GetWindowTitle(h);
            if (string.IsNullOrWhiteSpace(title) || title == "Program Manager") return true;
            Native.GetWindowThreadProcessId(h, out var pid);
            if (pid == self) return true;
            if (!names.TryGetValue(pid, out var info))
            {
                try
                {
                    using var p = Process.GetProcessById((int)pid);
                    string? path = null;
                    try { path = p.MainModule?.FileName; } catch { }
                    info = (p.ProcessName, path);
                }
                catch { info = ("?", null); }
                names[pid] = info;
            }
            list.Add(new OpenWindowEntry(h.ToInt64(), title, info.Name, info.Path));
            return list.Count < 60;
        }, IntPtr.Zero);
        return list;
    }
}
