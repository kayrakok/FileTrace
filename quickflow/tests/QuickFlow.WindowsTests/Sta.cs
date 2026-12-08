using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows.Threading;

namespace QuickFlow.WindowsTests;

/// <summary>Runs test code on a dedicated STA thread with a WPF dispatcher (needed for HWNDs and the clipboard).</summary>
public static class Sta
{
    public static void Run(Func<Task> body, int timeoutMs = 20000)
    {
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            var frame = new DispatcherFrame();
            dispatcher.BeginInvoke(async () =>
            {
                try { await body(); }
                catch (Exception ex) { error = ExceptionDispatchInfo.Capture(ex); }
                finally { frame.Continue = false; }
            });
            Dispatcher.PushFrame(frame);
            dispatcher.InvokeShutdown();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        if (!thread.Join(timeoutMs)) throw new TimeoutException("STA test timed out");
        error?.Throw();
    }

    public static void Run(Action body) => Run(() => { body(); return Task.CompletedTask; });

    /// <summary>Lets the dispatcher process messages (clipboard notifications, hotkeys) for a while.</summary>
    public static async Task Pump(int ms)
    {
        var end = DateTime.UtcNow.AddMilliseconds(ms);
        while (DateTime.UtcNow < end) await Task.Delay(20);
    }

    public static async Task<bool> Until(Func<bool> condition, int timeoutMs = 4000)
    {
        var end = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < end)
        {
            if (condition()) return true;
            await Task.Delay(30);
        }
        return condition();
    }
}

public sealed class TempDir : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "qf-wintest-" + Guid.NewGuid().ToString("N"));
    public TempDir() => Directory.CreateDirectory(Path);
    public void Dispose()
    {
        QuickFlow.Data.Database.ReleasePools();
        try { Directory.Delete(Path, true); } catch { }
    }
}
