using System.Windows;
using QuickFlow.Core.Localization;

namespace QuickFlow.App.Views;

/// <summary>Themed confirmation dialog used before destructive actions.</summary>
public partial class ConfirmDialog : Window
{
    private ConfirmDialog(string title, string message, string ok, bool danger, bool showCancel)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
        OkButton.Content = ok;
        CancelButton.Content = L.T("common.cancel");
        CancelButton.Visibility = showCancel ? Visibility.Visible : Visibility.Collapsed;
        if (danger) OkButton.Style = (Style)FindResource("Btn.Danger");
        Loaded += (_, _) => (showCancel ? CancelButton : OkButton).Focus();
    }

    public static bool Ask(Window? owner, string title, string message, string ok, bool danger = false)
    {
        var d = new ConfirmDialog(title, message, ok, danger, true);
        if (owner is not null && owner.IsVisible) d.Owner = owner;
        return d.ShowDialog() == true;
    }

    public static void Info(Window? owner, string title, string message)
    {
        var d = new ConfirmDialog(title, message, L.T("common.ok"), false, false);
        if (owner is not null && owner.IsVisible) d.Owner = owner;
        d.ShowDialog();
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
