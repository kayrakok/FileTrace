using System.IO;
using System.IO.Pipes;
using System.Text;

namespace QuickFlow.App.Infrastructure;

/// <summary>
/// One QuickFlow per user session. A second start sends its command ("show", "settings", ...) to the running
/// instance over a named pipe and exits.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private const string Id = "QuickFlow-7c3b9e2a-41d8-4f6e-9a35-5b1c2e8d0f47";
    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _cts = new();
    private static string PipeName => $"{Id}-{Environment.UserName}";

    public bool IsFirst { get; }

    public SingleInstance(string? suffix = null)
    {
        _mutex = new Mutex(true, $"Local\\{Id}{suffix}", out var created);
        IsFirst = created;
    }

    public event Action<string>? CommandReceived;

    public void StartListening()
    {
        _ = Task.Run(async () =>
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    await using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await server.WaitForConnectionAsync(_cts.Token).ConfigureAwait(false);
                    using var reader = new StreamReader(server, Encoding.UTF8);
                    var line = await reader.ReadLineAsync(_cts.Token).ConfigureAwait(false);
                    if (line is "show" or "settings" or "studio" or "quit") CommandReceived?.Invoke(line);
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex)
                {
                    Log.Warn("Pipe listener: " + ex.GetType().Name);
                    await Task.Delay(500).ConfigureAwait(false);
                }
            }
        });
    }

    public static bool SendToRunning(string command)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(2000);
            using var w = new StreamWriter(client, Encoding.UTF8) { AutoFlush = true };
            w.WriteLine(command);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        if (IsFirst)
        {
            try { _mutex.ReleaseMutex(); } catch { }
        }
        _mutex.Dispose();
    }
}
