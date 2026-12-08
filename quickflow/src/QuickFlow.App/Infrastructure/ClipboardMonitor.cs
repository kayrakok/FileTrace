using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using QuickFlow.Core.Clipboard;

namespace QuickFlow.App.Infrastructure;

/// <summary>
/// Watches the clipboard with AddClipboardFormatListener (event driven, no polling) and stores allowed items.
/// Honors the formats password managers use to opt out of clipboard history:
/// "ExcludeClipboardContentFromMonitorProcessing", "Clipboard Viewer Ignore" and "CanIncludeInClipboardHistory" = 0.
/// </summary>
public sealed class ClipboardMonitor : IDisposable
{
    private readonly MessageWindow _window;
    private readonly IClipboardStore _store;
    private readonly Func<ClipboardPolicy> _policy;
    private readonly Dispatcher _dispatcher;
    private readonly uint _fmtExclude, _fmtViewerIgnore, _fmtCanInclude;
    private bool _listening;
    private DateTime _ignoreUntil = DateTime.MinValue;
    private DispatcherTimer? _debounce;

    public ClipboardMonitor(MessageWindow window, IClipboardStore store, Func<ClipboardPolicy> policy)
    {
        _window = window;
        _store = store;
        _policy = policy;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _fmtExclude = Native.RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
        _fmtViewerIgnore = Native.RegisterClipboardFormat("Clipboard Viewer Ignore");
        _fmtCanInclude = Native.RegisterClipboardFormat("CanIncludeInClipboardHistory");
        _window.Message += OnMessage;
    }

    public event EventHandler<ClipItem>? ItemSaved;
    public event EventHandler<ClipDecision>? ItemSkipped;

    public ClipDecision? LastDecision { get; private set; }

    public void Start()
    {
        if (_listening) return;
        _listening = Native.AddClipboardFormatListener(_window.Handle);
        if (!_listening) Log.Warn("AddClipboardFormatListener failed: " + Marshal.GetLastPInvokeError());
    }

    public void Stop()
    {
        if (!_listening) return;
        Native.RemoveClipboardFormatListener(_window.Handle);
        _listening = false;
    }

    /// <summary>Call before QuickFlow itself writes to the clipboard so the write is not re-recorded as new.</summary>
    public void IgnoreNextChange() => _ignoreUntil = DateTime.UtcNow.AddMilliseconds(600);

    private bool OnMessage(int msg, IntPtr w, IntPtr l)
    {
        if (msg != Native.WM_CLIPBOARDUPDATE) return false;
        // Apps often write several formats in a burst; read once after it settles.
        _debounce ??= new DispatcherTimer(TimeSpan.FromMilliseconds(120), DispatcherPriority.Background, (_, _) => { _debounce!.Stop(); Capture(); }, _dispatcher);
        _debounce.Stop();
        _debounce.Start();
        return true;
    }

    private void Capture()
    {
        if (DateTime.UtcNow < _ignoreUntil) return;
        var policy = _policy();
        if (!policy.Enabled) return;
        try
        {
            var markedPrivate = Native.IsClipboardFormatAvailable(_fmtExclude) || Native.IsClipboardFormatAvailable(_fmtViewerIgnore) || CanIncludeIsZero();
            var source = SourceProcessName();
            ClipItem? item = null;
            var imageBytes = 0;
            ClipKind kind;
            string? text = null;

            if (Retry(Clipboard.ContainsFileDropList))
            {
                kind = ClipKind.Files;
                var files = Retry(Clipboard.GetFileDropList);
                text = string.Join(Environment.NewLine, files.Cast<string>());
            }
            else if (Retry(Clipboard.ContainsText))
            {
                text = Retry(Clipboard.GetText);
                kind = ClipItem.ClassifyText(text);
            }
            else if (Retry(Clipboard.ContainsImage))
            {
                kind = ClipKind.Image;
            }
            else return;

            // Decide before reading the (possibly large) image.
            if (kind == ClipKind.Image)
            {
                if (markedPrivate || !policy.Enabled || !policy.SaveImages || (source is not null && policy.ExcludedApps.Contains(source)))
                {
                    Skip(ClipboardGate.Evaluate(policy, kind, null, 1, source, markedPrivate));
                    return;
                }
                var bmp = Retry(Clipboard.GetImage);
                if (bmp is null) return;
                var png = EncodePng(bmp);
                imageBytes = png.Length;
                var decision = ClipboardGate.Evaluate(policy, kind, null, imageBytes, source, markedPrivate);
                if (decision != ClipDecision.Save) { Skip(decision); return; }
                item = new ClipItem
                {
                    Kind = ClipKind.Image,
                    Text = $"{bmp.PixelWidth}×{bmp.PixelHeight}",
                    ImagePng = png,
                    ThumbnailPng = EncodePng(Thumbnail(bmp, 160)),
                    ImageWidth = bmp.PixelWidth,
                    ImageHeight = bmp.PixelHeight,
                };
            }
            else
            {
                var decision = ClipboardGate.Evaluate(policy, kind, text, 0, source, markedPrivate);
                if (decision != ClipDecision.Save) { Skip(decision); return; }
                item = new ClipItem { Kind = kind, Text = text! };
            }

            item.SourceApp = source;
            item.CreatedAt = DateTimeOffset.UtcNow;
            _store.Upsert(item);
            LastDecision = ClipDecision.Save;
            ItemSaved?.Invoke(this, item);
        }
        catch (Exception ex)
        {
            // Never log clipboard contents.
            Log.Warn("Clipboard capture failed: " + ex.GetType().Name);
        }
    }

    private void Skip(ClipDecision d)
    {
        LastDecision = d;
        ItemSkipped?.Invoke(this, d);
    }

    private bool CanIncludeIsZero()
    {
        if (!Native.IsClipboardFormatAvailable(_fmtCanInclude)) return false;
        try
        {
            var data = Clipboard.GetData("CanIncludeInClipboardHistory");
            if (data is MemoryStream ms && ms.Length >= 4)
            {
                var b = ms.ToArray();
                return BitConverter.ToInt32(b, 0) == 0;
            }
        }
        catch { }
        return false;
    }

    private static string? SourceProcessName()
    {
        try
        {
            var owner = Native.GetClipboardOwner();
            if (owner == IntPtr.Zero) owner = Native.GetForegroundWindow();
            if (owner == IntPtr.Zero) return null;
            Native.GetWindowThreadProcessId(owner, out var pid);
            if (pid == 0) return null;
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch { return null; }
    }

    private static T Retry<T>(Func<T> f)
    {
        // The clipboard can be locked by the app that just wrote to it.
        for (var i = 0; ; i++)
        {
            try { return f(); }
            catch (COMException) when (i < 4) { Thread.Sleep(40); }
            catch (ExternalException) when (i < 4) { Thread.Sleep(40); }
        }
    }

    internal static byte[] EncodePng(BitmapSource src)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(src));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    private static BitmapSource Thumbnail(BitmapSource src, int max)
    {
        var scale = Math.Min(1.0, (double)max / Math.Max(src.PixelWidth, src.PixelHeight));
        var t = new TransformedBitmap(src, new System.Windows.Media.ScaleTransform(scale, scale));
        t.Freeze();
        return t;
    }

    public void Dispose()
    {
        Stop();
        _window.Message -= OnMessage;
    }
}
