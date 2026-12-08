using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Localization;

namespace QuickFlow.App.Infrastructure;

public enum ExecutionResult { Done, Copied, OpenedTool, Cancelled, Failed }

/// <summary>
/// Runs launcher actions. This is the only place that starts processes, and it only does so for the fixed action
/// types in <see cref="QfAction"/>: validated paths, http(s)/mailto URLs, Start menu shortcuts, packaged app ids
/// and a short list of Windows commands with fixed arguments. User text is never passed to a shell.
/// </summary>
public sealed class ActionExecutor(AppServices services)
{
    public ExecutionResult Execute(QfAction action, Window? owner = null)
    {
        try
        {
            switch (action)
            {
                case CopyTextAction c:
                    services.SetClipboardText(c.Text);
                    return ExecutionResult.Copied;
                case CopyImageAction img:
                    services.SetClipboardImage(img.Png);
                    return ExecutionResult.Copied;
                case OpenPathAction p:
                    {
                        var full = Path.GetFullPath(p.Path);
                        if (!File.Exists(full) && !Directory.Exists(full)) return Fail(L.F("exec.notFound", full));
                        Shell(full);
                        return ExecutionResult.Done;
                    }
                case RevealInFolderAction r:
                    {
                        var full = Path.GetFullPath(r.Path);
                        if (File.Exists(full) || Directory.Exists(full))
                            Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "/select," + full }, UseShellExecute = false });
                        else if (Directory.Exists(Path.GetDirectoryName(full))) Shell(Path.GetDirectoryName(full)!);
                        else return Fail(L.F("exec.notFound", full));
                        return ExecutionResult.Done;
                    }
                case OpenUrlAction u:
                    if (!UrlSafety.TryGetSafeUrl(u.Url, out var safe)) return Fail(L.T("exec.badUrl"));
                    Shell(safe);
                    return ExecutionResult.Done;
                case LaunchAppAction a:
                    if (a.IsPackagedApp)
                    {
                        if (!WindowsAppSource.IsValidAumid(a.Target)) return Fail(L.T("exec.badApp"));
                        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { "shell:AppsFolder\\" + a.Target }, UseShellExecute = false });
                    }
                    else
                    {
                        if (!File.Exists(a.Target)) return Fail(L.F("exec.notFound", a.Target));
                        Shell(a.Target);
                    }
                    return ExecutionResult.Done;
                case SwitchWindowAction w:
                    {
                        var h = new IntPtr(w.Handle);
                        if (!Native.IsWindow(h)) return Fail(L.T("exec.windowGone"));
                        Native.ForceForeground(h);
                        return ExecutionResult.Done;
                    }
                case OpenToolAction t:
                    services.ShowStudio(t.Tool, t.Argument);
                    return ExecutionResult.OpenedTool;
                case StartTimerAction st:
                    services.Timers.Start(st.Duration, st.Label);
                    services.Notify(L.T("timer.started"), L.F("timer.startedBody", Core.Timers.DurationParser.Format(st.Duration)));
                    return ExecutionResult.Done;
                case StartStopwatchAction:
                    services.Timers.Stopwatch.Start();
                    services.ShowStudio(ToolId.Timer, null);
                    return ExecutionResult.OpenedTool;
                case CreateNoteAction n:
                    services.Notes.Create(n.Text);
                    services.RaiseDataChanged();
                    return ExecutionResult.Done;
                case ClipboardItemAction ci:
                    {
                        var item = services.Clipboard.Get(ci.ItemId);
                        if (item is null) return Fail(L.T("exec.clipGone"));
                        if (item.Kind == Core.Clipboard.ClipKind.Image && item.ImagePng is not null) services.SetClipboardImage(item.ImagePng);
                        else if (item.Kind == Core.Clipboard.ClipKind.Files)
                        {
                            var files = new System.Collections.Specialized.StringCollection();
                            files.AddRange(item.Text.Split(Environment.NewLine).Where(File.Exists).ToArray());
                            services.ClipboardMonitor?.IgnoreNextChange();
                            Clipboard.SetFileDropList(files);
                        }
                        else services.SetClipboardText(item.Text);
                        services.Clipboard.MarkUsed(item.Id);
                        return ExecutionResult.Copied;
                    }
                case SystemCommandAction s:
                    return RunSystem(s, owner);
            }
            return ExecutionResult.Failed;
        }
        catch (Exception ex)
        {
            Log.Error("Action failed: " + action.GetType().Name, ex);
            return Fail(L.T("exec.failed"));
        }
    }

    private ExecutionResult Fail(string message)
    {
        services.Notify(L.T("app.name"), message);
        return ExecutionResult.Failed;
    }

    private static void Shell(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });

    private ExecutionResult RunSystem(SystemCommandAction s, Window? owner)
    {
        if (s.RequiresConfirmation && !Views.ConfirmDialog.Ask(owner, L.T("sys." + s.Command), L.T("sys.confirm." + s.Command), L.T("common.yes"), danger: true))
            return ExecutionResult.Cancelled;
        switch (s.Command)
        {
            case SystemCommandId.Lock: Native.LockWorkStation(); break;
            case SystemCommandId.Sleep: Native.SetSuspendState(false, false, false); break;
            case SystemCommandId.Restart: Fixed("shutdown.exe", "/r", "/t", "0"); break;
            case SystemCommandId.Shutdown: Fixed("shutdown.exe", "/s", "/t", "0"); break;
            case SystemCommandId.SignOut: Fixed("shutdown.exe", "/l"); break;
            case SystemCommandId.EmptyRecycleBin:
                Native.SHEmptyRecycleBin(IntPtr.Zero, null, Native.SHERB_NOCONFIRMATION | Native.SHERB_NOPROGRESSUI | Native.SHERB_NOSOUND);
                break;
            case SystemCommandId.OpenRecycleBin: Fixed("explorer.exe", "shell:RecycleBinFolder"); break;
            case SystemCommandId.TaskManager: Shell("taskmgr.exe"); break;
            case SystemCommandId.WindowsSettings: Shell("ms-settings:"); break;
            case SystemCommandId.ControlPanel: Fixed("control.exe"); break;
            case SystemCommandId.FileExplorer: Fixed("explorer.exe"); break;
            case SystemCommandId.QuickFlowSettings: services.ShowStudio(ToolId.Settings, null); return ExecutionResult.OpenedTool;
            case SystemCommandId.QuickFlowQuit: services.Quit(); break;
        }
        return ExecutionResult.Done;
    }

    private static void Fixed(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) psi.ArgumentList.Add(a);
        Process.Start(psi);
    }
}
