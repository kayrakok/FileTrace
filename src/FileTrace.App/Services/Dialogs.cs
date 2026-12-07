using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FileTrace.App.Localization;

namespace FileTrace.App.Services;

/// <summary>Themed confirmation dialogs (risky operations always ask first).</summary>
public static class Dialogs
{
    public static Func<string, string, string, bool, bool>? Override { get; set; }

    public static bool Confirm(string title, string message, string confirmText, bool danger = false)
    {
        if (Override is not null) return Override(title, message, confirmText, danger);
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? Application.Current?.MainWindow;
        var w = new Window
        {
            Title = title,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Owner = owner is { IsVisible: true } ? owner : null,
            ShowInTaskbar = false,
            Background = (Brush)Application.Current!.FindResource("Brush.Surface"),
        };
        var root = new StackPanel { Margin = new Thickness(24) };
        root.Children.Add(new TextBlock { Text = title, Style = (Style)Application.Current.FindResource("Text.H2"), Margin = new Thickness(0, 0, 0, 10) });
        root.Children.Add(new TextBlock { Text = message, Style = (Style)Application.Current.FindResource("Text.Muted"), Margin = new Thickness(0, 0, 0, 22) });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = Loc.T("Common.Cancel"), IsCancel = true, Margin = new Thickness(0, 0, 8, 0) };
        var ok = new Button
        {
            Content = confirmText,
            IsDefault = !danger,
            Style = (Style)Application.Current.FindResource(danger ? "Button.Danger" : "Button.Primary"),
        };
        ok.Click += (_, _) => { w.DialogResult = true; };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        root.Children.Add(buttons);
        w.Content = root;
        w.SourceInitialized += (_, _) => WindowTheming.Apply(w);
        return w.ShowDialog() == true;
    }

    public static void Error(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
