using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using QuickFlow.App.Controls;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Qr;

namespace QuickFlow.App.Views.Pages;

public partial class QrPage : UserControl, IPage
{
    private readonly AppServices _services;
    private readonly DispatcherTimer _renderTimer;
    private string _type = "Text";
    private string? _payload;
    private byte[]? _png;

    public QrPage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        _renderTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(180), DispatcherPriority.Background, (_, _) => { _renderTimer!.Stop(); Render(); }, Dispatcher);
        _renderTimer.Stop();
        UpdateSizeLabel();
        Render();
    }

    /// <summary>Text or a URL from the launcher ("qr https://…").</summary>
    public void OnNavigated(string? argument)
    {
        if (string.IsNullOrWhiteSpace(argument)) return;
        var isUrl = Core.Commands.UrlSafety.TryGetSafeUrl(argument.Trim(), out _) || Core.Commands.UrlSafety.LooksLikeDomain(argument.Trim());
        SelectType(isUrl ? "Url" : "Text");
        if (isUrl) UrlInput.Text = argument.Trim(); else TextContent.Text = argument;
        Render();
    }

    private void SelectType(string type)
    {
        foreach (var rb in TypePanel.Children.OfType<RadioButton>()) rb.IsChecked = (string)rb.Tag == type;
    }

    private void OnType(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string t } || TextFields is null) return;
        _type = t;
        TextFields.Visibility = t == "Text" ? Visibility.Visible : Visibility.Collapsed;
        UrlFields.Visibility = t == "Url" ? Visibility.Visible : Visibility.Collapsed;
        WifiFields.Visibility = t == "Wifi" ? Visibility.Visible : Visibility.Collapsed;
        EmailFields.Visibility = t == "Email" ? Visibility.Visible : Visibility.Collapsed;
        PhoneFields.Visibility = t == "Phone" ? Visibility.Visible : Visibility.Collapsed;
        Render();
    }

    private void OnField(object sender, RoutedEventArgs e)
    {
        if (_renderTimer is null) return;
        _renderTimer.Stop();
        _renderTimer.Start();
    }

    private void OnSize(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (SizeLabel is null) return;
        UpdateSizeLabel();
        OnField(sender, e);
    }

    private void UpdateSizeLabel() => SizeLabel.Text = L.F("qrPage.size", (int)SizeSlider.Value);

    private QrErrorLevel Level => (EccBox.SelectedItem as ComboBoxItem)?.Tag is string s && Enum.TryParse<QrErrorLevel>(s, out var l) ? l : QrErrorLevel.M;

    /// <summary>Builds the payload for the current type, or returns an error key.</summary>
    private string? BuildPayload(out string? errorKey)
    {
        errorKey = null;
        switch (_type)
        {
            case "Url":
                var u = UrlInput.Text.Trim();
                if (u.Length == 0) return null;
                var url = QrPayloads.Url(u);
                if (!Uri.TryCreate(url, UriKind.Absolute, out _)) { errorKey = "qrPage.invalidUrl"; return null; }
                return url;
            case "Wifi":
                if (SsidInput.Text.Length == 0) return null;
                var sec = WifiSecurityBox.SelectedIndex switch { 1 => WifiSecurity.Wep, 2 => WifiSecurity.None, _ => WifiSecurity.Wpa };
                return QrPayloads.Wifi(SsidInput.Text, WifiPassword.Password, sec, WifiHidden.IsChecked == true);
            case "Email":
                var a = EmailInput.Text.Trim();
                if (a.Length == 0) return null;
                if (!QrPayloads.IsValidEmail(a)) { errorKey = "qrPage.invalidEmail"; return null; }
                return QrPayloads.Email(a, EmailSubject.Text, EmailBody.Text);
            case "Phone":
                var p = PhoneInput.Text.Trim();
                if (p.Count(char.IsDigit) < 3) return p.Length == 0 ? null : FailPhone(out errorKey);
                return PhoneSms.IsChecked == true ? QrPayloads.Sms(p, SmsBody.Text) : QrPayloads.Phone(p);
            default:
                return TextContent.Text.Length == 0 ? null : TextContent.Text;
        }

        static string? FailPhone(out string? key) { key = "qrPage.invalidPhone"; return null; }
    }

    private void Render()
    {
        if (Preview is null) return;
        _payload = BuildPayload(out var error);
        _png = null;
        Status.Text = "";
        if (_payload is null)
        {
            Preview.Source = null;
            PreviewEmpty.Visibility = Visibility.Visible;
            Info.Text = error is null ? L.T("qrPage.emptyHint") : L.T(error);
            Info.Foreground = (System.Windows.Media.Brush)FindResource(error is null ? "TextTertiary" : "Danger");
            SaveButton.IsEnabled = CopyButton.IsEnabled = false;
            return;
        }
        var level = Level;
        if (!QrRenderer.Fits(_payload, level))
        {
            Preview.Source = null;
            PreviewEmpty.Visibility = Visibility.Visible;
            Info.Text = L.F("qrPage.tooLong", System.Text.Encoding.UTF8.GetByteCount(_payload), QrRenderer.Capacity(level));
            Info.Foreground = (System.Windows.Media.Brush)FindResource("Danger");
            SaveButton.IsEnabled = CopyButton.IsEnabled = false;
            return;
        }
        var modules = QrRenderer.ModuleCount(_payload, level);
        var ppm = Math.Max(1, (int)Math.Round(SizeSlider.Value / modules));
        _png = QrRenderer.RenderPng(_payload, level, ppm);
        Preview.Source = PngToImage.Load(_png);
        PreviewEmpty.Visibility = Visibility.Collapsed;
        Info.Text = L.F("qrPage.info", modules, modules * ppm, System.Text.Encoding.UTF8.GetByteCount(_payload), QrRenderer.Capacity(level));
        Info.Foreground = (System.Windows.Media.Brush)FindResource("TextTertiary");
        SaveButton.IsEnabled = CopyButton.IsEnabled = true;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (_png is null) return;
        var dlg = new SaveFileDialog
        {
            Filter = "PNG (*.png)|*.png",
            FileName = "qr.png",
            DefaultExt = ".png",
            AddExtension = true,
            OverwritePrompt = true, // Windows asks before replacing an existing file.
        };
        if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
        try
        {
            File.WriteAllBytes(dlg.FileName, _png);
            Status.Text = L.F("qrPage.saved", Path.GetFileName(dlg.FileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Status.Text = L.T("file.error.access");
        }
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (_png is null) return;
        try
        {
            _services.SetClipboardImage(_png);
            Status.Text = L.T("launcher.copied");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Status.Text = L.T("clipPage.copyFailed");
        }
    }
}
