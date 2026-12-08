using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QuickFlow.Core.Commands;

namespace QuickFlow.App.Controls;

public sealed class BoolToVisibility : IValueConverter
{
    public bool Invert { get; set; }
    public object Convert(object value, Type t, object p, CultureInfo c) => (value is true) ^ Invert ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => value is Visibility.Visible ^ Invert;
}

/// <summary>Collapsed for null, empty strings and zero counts.</summary>
public sealed class EmptyToCollapsed : IValueConverter
{
    public bool Invert { get; set; }
    public object Convert(object value, Type t, object p, CultureInfo c)
    {
        var empty = value is null || (value is string s && s.Length == 0) || (value is int i && i == 0) || (value is byte[] b && b.Length == 0);
        return empty ^ Invert ? Visibility.Collapsed : Visibility.Visible;
    }
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}

public sealed class PngToImage : IValueConverter
{
    public object? Convert(object value, Type t, object p, CultureInfo c) => Load(value as byte[]);
    public object ConvertBack(object value, Type t, object p, CultureInfo c) => throw new NotSupportedException();

    public static BitmapImage? Load(byte[]? png)
    {
        if (png is null || png.Length == 0) return null;
        try
        {
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = new MemoryStream(png);
            img.EndInit();
            img.Freeze();
            return img;
        }
        catch { return null; }
    }
}

/// <summary>Segoe Fluent Icons / MDL2 glyph for each result category.</summary>
public static class Glyphs
{
    public const string Search = "", Calculator = "", Convert = "", Currency = "", Text = "", Qr = "",
        Timer = "", Note = "", Clipboard = "", App = "", Window = "", File = "", Folder = "",
        Command = "", Tool = "", Web = "", Info = "", Home = "", Settings = "", Warning = "",
        Pin = "", Unpin = "", Delete = "", Copy = "", Link = "", Image = "", Add = "",
        Play = "", Pause = "", Stop = "", Refresh = "", Save = "", Rename = "", Flag = "",
        Close = "", Swap = "", Keyboard = "", Star = "", Lock = "", Power = "", Shield = "",
        Open = "", Clock = "", Hash = "", Undo = "", Check = "", Chevron = "", Globe = "",
        Data = "", Minimize = "", Maximize = "", Restore = "";

    public static string For(ResultCategory c) => c switch
    {
        ResultCategory.Calculation => Calculator,
        ResultCategory.Conversion => Convert,
        ResultCategory.Currency => Currency,
        ResultCategory.Text => Text,
        ResultCategory.Qr => Qr,
        ResultCategory.Timer => Timer,
        ResultCategory.Note => Note,
        ResultCategory.Clipboard => Clipboard,
        ResultCategory.Application => App,
        ResultCategory.Window => Window,
        ResultCategory.File => File,
        ResultCategory.Folder => Folder,
        ResultCategory.Command => Command,
        ResultCategory.Tool => Tool,
        ResultCategory.Web => Web,
        _ => Info,
    };

    public static string For(ToolId t) => t switch
    {
        ToolId.Home => Home,
        ToolId.Clipboard => Clipboard,
        ToolId.TextTools => Text,
        ToolId.QrStudio => Qr,
        ToolId.Notes => Note,
        ToolId.Timer => Timer,
        ToolId.Files => Folder,
        ToolId.Converter => Convert,
        ToolId.Calculator => Calculator,
        ToolId.Settings => Settings,
        _ => Tool,
    };
}
