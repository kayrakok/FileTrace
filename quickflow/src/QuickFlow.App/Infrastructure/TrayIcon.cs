using System.IO;
using System.Windows;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Localization;
using WinForms = System.Windows.Forms;

namespace QuickFlow.App.Infrastructure;

/// <summary>Notification-area icon with a small menu. Also used for Windows notifications (balloon → toast on Win10/11).</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly AppServices _services;
    private readonly WinForms.NotifyIcon _icon;
    private readonly WinForms.ContextMenuStrip _menu = new();

    public TrayIcon(AppServices services)
    {
        _services = services;
        _icon = new WinForms.NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "QuickFlow",
            ContextMenuStrip = _menu,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) Application.Current.Dispatcher.BeginInvoke(() => _services.LauncherFactory?.Invoke().ShowLauncher());
        };
        RefreshTexts();
    }

    private static System.Drawing.Icon LoadIcon()
    {
        try
        {
            var res = Application.GetResourceStream(new Uri("pack://application:,,,/QuickFlow;component/Assets/QuickFlow.ico"));
            if (res is not null)
            {
                using var s = res.Stream;
                return new System.Drawing.Icon(s, new System.Drawing.Size(16, 16));
            }
        }
        catch { }
        return System.Drawing.SystemIcons.Application;
    }

    public bool Visible
    {
        get => _icon.Visible;
        set => _icon.Visible = value;
    }

    public void RefreshTexts()
    {
        _menu.Items.Clear();
        var hotkey = _services.Hotkey?.Current?.ToString() ?? _services.Settings.Hotkey;
        Add(L.F("tray.open", hotkey), () => _services.LauncherFactory?.Invoke().ShowLauncher(), bold: true);
        Add(L.T("tray.studio"), () => _services.ShowStudio(ToolId.Home, null));
        Add(L.T("tool.Clipboard"), () => _services.ShowStudio(ToolId.Clipboard, null));
        Add(L.T("tool.Notes"), () => _services.ShowStudio(ToolId.Notes, null));
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        var pause = new WinForms.ToolStripMenuItem(L.T("tray.pauseClipboard")) { Checked = !_services.Settings.ClipboardHistoryEnabled };
        pause.Click += (_, _) => Application.Current.Dispatcher.BeginInvoke(() =>
        {
            var s = _services.Settings.Clone();
            s.ClipboardHistoryEnabled = !s.ClipboardHistoryEnabled;
            _services.SaveSettings(s);
        });
        _menu.Items.Add(pause);
        Add(L.T("tool.Settings"), () => _services.ShowStudio(ToolId.Settings, null));
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        Add(L.T("tray.quit"), () => _services.Quit());
        _icon.Text = L.F("tray.tooltip", hotkey);
    }

    private void Add(string text, Action action, bool bold = false)
    {
        var item = new WinForms.ToolStripMenuItem(text);
        if (bold) item.Font = new System.Drawing.Font(item.Font, System.Drawing.FontStyle.Bold);
        item.Click += (_, _) => Application.Current.Dispatcher.BeginInvoke(action);
        _menu.Items.Add(item);
    }

    public void ShowBalloon(string title, string text)
    {
        if (!_icon.Visible)
        {
            // Notifications need the icon; show it briefly when the user hid it.
            _icon.Visible = true;
            _icon.ShowBalloonTip(5000, title, text, WinForms.ToolTipIcon.None);
            _ = Task.Delay(8000).ContinueWith(_ => Application.Current?.Dispatcher.BeginInvoke(() => _icon.Visible = _services.Settings.ShowTrayIcon));
            return;
        }
        _icon.ShowBalloonTip(5000, title, text, WinForms.ToolTipIcon.None);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
