using System.Diagnostics;
using System.IO;

namespace FileTrace.App.Services;

/// <summary>Collects WPF data-binding errors into a file during unattended screenshot runs, so CI can review them.</summary>
public static class BindingErrors
{
    private sealed class Listener(string file) : TraceListener
    {
        private readonly StreamWriter _w = new(file, append: false) { AutoFlush = true };
        public override void Write(string? message) => _w.Write(message);
        public override void WriteLine(string? message) => _w.WriteLine(message);
        protected override void Dispose(bool disposing) { if (disposing) _w.Dispose(); base.Dispose(disposing); }
    }

    private static Listener? _listener;

    public static void Start(string file)
    {
        _listener = new Listener(file);
        PresentationTraceSources.Refresh();
        PresentationTraceSources.DataBindingSource.Listeners.Add(_listener);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Warning;
    }

    public static void Stop()
    {
        if (_listener is null) return;
        PresentationTraceSources.DataBindingSource.Listeners.Remove(_listener);
        _listener.Dispose();
        _listener = null;
    }
}
