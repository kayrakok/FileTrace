using System.ComponentModel;
using System.Windows;
using FileTrace.App.Services;
using FileTrace.App.ViewModels;

namespace FileTrace.App;

public partial class MainWindow : Window
{
    private readonly UiSettings _ui;

    public MainWindow(MainViewModel vm, UiSettings ui)
    {
        InitializeComponent();
        _ui = ui;
        DataContext = vm;
        Width = Math.Max(MinWidth, ui.WindowWidth);
        Height = Math.Max(MinHeight, ui.WindowHeight);
        if (ui.WindowMaximized) WindowState = WindowState.Maximized;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SourceInitialized += (_, _) => WindowTheming.Apply(this);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _ui.WindowMaximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal)
        {
            _ui.WindowWidth = Width;
            _ui.WindowHeight = Height;
        }
        _ui.Save();
        if (App.Current.ShouldHideInsteadOfClose())
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
        if (!e.Cancel) App.Current.OnMainWindowClosing();
    }
}
