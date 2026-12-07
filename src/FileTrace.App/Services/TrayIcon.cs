using System.Windows;
using FileTrace.App.Localization;
using Forms = System.Windows.Forms;

namespace FileTrace.App.Services;

/// <summary>Notification area icon (keeps the app reachable while it works in the background).</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _open, _find, _exit;

    public TrayIcon(Action open, Action find, Action exit)
    {
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/FileTrace.ico"))!.Stream;
        _open = new Forms.ToolStripMenuItem("", null, (_, _) => open());
        _find = new Forms.ToolStripMenuItem("", null, (_, _) => find());
        _exit = new Forms.ToolStripMenuItem("", null, (_, _) => exit());
        var menu = new Forms.ContextMenuStrip();
        menu.Items.AddRange([_open, _find, new Forms.ToolStripSeparator(), _exit]);
        _icon = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(stream),
            Visible = true,
            ContextMenuStrip = menu,
        };
        _icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) open(); };
        UpdateTexts();
        Loc.Instance.LanguageChanged += UpdateTexts;
    }

    private void UpdateTexts()
    {
        _icon.Text = "FileTrace";
        _open.Text = Loc.T("Tray.Open");
        _find.Text = Loc.T("Tray.Find");
        _exit.Text = Loc.T("Tray.Exit");
    }

    public void ShowBalloon(string title, string text)
    {
        _icon.BalloonTipTitle = title;
        _icon.BalloonTipText = text;
        _icon.ShowBalloonTip(5000);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
