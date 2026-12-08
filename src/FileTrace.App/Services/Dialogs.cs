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
        return Show(title, message, confirmText, danger, null, out _);
    }

    /// <summary>Like <see cref="Confirm"/> with a check box. Returns null when cancelled, otherwise the check box state.</summary>
    public static bool? ConfirmWithOption(string title, string message, string confirmText, string optionText, bool danger = false)
    {
        if (Override is not null) return Override(title, message, confirmText, danger) ? false : null;
        return Show(title, message, confirmText, danger, optionText, out var option) ? option : null;
    }

    /// <summary>A message with a single OK button.</summary>
    public static void Info(string title, string message)
    {
        if (Override is not null) { Override(title, message, "OK", false); return; }
        Show(title, message, null, false, null, out _);
    }

    private static bool Show(string title, string message, string? confirmText, bool danger, string? optionText, out bool option)
    {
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
        root.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Style = (Style)Application.Current.FindResource("Text.Muted"), Margin = new Thickness(0, 0, 0, 22) });
        CheckBox? box = null;
        if (optionText is not null)
        {
            box = new CheckBox { Content = optionText, Margin = new Thickness(0, -8, 0, 22) };
            root.Children.Add(box);
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        if (confirmText is null)
        {
            var close = new Button { Content = "OK", IsDefault = true, IsCancel = true, Style = (Style)Application.Current.FindResource("Button.Primary") };
            buttons.Children.Add(close);
        }
        else
        {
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
        }
        root.Children.Add(buttons);
        w.Content = root;
        w.SourceInitialized += (_, _) => WindowTheming.Apply(w);
        var result = w.ShowDialog() == true;
        option = box?.IsChecked == true;
        return result;
    }

    public static void Error(string title, string message)
    {
        MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
