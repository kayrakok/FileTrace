using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QuickFlow.App.ViewModels;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Localization;

namespace QuickFlow.App.Views.Pages;

public partial class ClipboardPage : UserControl, IPage, IDisposable
{
    private readonly AppServices _services;
    private readonly ClipboardViewModel _vm;

    public ClipboardPage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        DataContext = _vm = new ClipboardViewModel(services);
        _services.DataChanged += OnDataChanged;
        _services.SettingsChanged += OnDataChanged;
    }

    public ClipboardViewModel ViewModel => _vm;

    public void OnNavigated(string? argument)
    {
        if (argument is not null) _vm.Search = argument;
        _vm.Refresh();
        Dispatcher.BeginInvoke(() => SearchBox.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void OnDataChanged(object? s, EventArgs e) => Dispatcher.BeginInvoke(() => { if (IsVisible) _vm.Refresh(); });

    private static ClipRow? RowOf(object sender) => (sender as FrameworkElement)?.DataContext as ClipRow;

    private void OnFilter(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string tag } && Enum.TryParse<ClipFilter>(tag, out var f) && _vm is not null) _vm.Filter = f;
    }

    private void CopyRow(ClipRow? row)
    {
        if (row is null) return;
        Status.Text = _vm.Copy(row) ? L.T("launcher.copied") : L.T("clipPage.copyFailed");
    }

    private void OnCopy(object sender, RoutedEventArgs e) => CopyRow(RowOf(sender));
    private void OnDoubleClick(object sender, MouseButtonEventArgs e) => CopyRow(_vm.Selected);

    private void OnPin(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } r) _vm.TogglePin(r);
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (RowOf(sender) is { } r) _vm.Delete(r);
    }

    private void OnListKey(object sender, KeyEventArgs e)
    {
        if (_vm.Selected is not { } r) return;
        switch (e.Key)
        {
            case Key.Enter: CopyRow(r); e.Handled = true; break;
            case Key.Delete: _vm.Delete(r); e.Handled = true; break;
            case Key.P when Keyboard.Modifiers == ModifierKeys.Control: _vm.TogglePin(r); e.Handled = true; break;
        }
    }

    private void OnSearchKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down && List.Items.Count > 0)
        {
            List.SelectedIndex = Math.Max(0, List.SelectedIndex);
            (List.ItemContainerGenerator.ContainerFromIndex(List.SelectedIndex) as ListBoxItem)?.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            CopyRow(_vm.Selected);
            e.Handled = true;
        }
    }

    private void OnClear(object sender, RoutedEventArgs e)
    {
        var w = Window.GetWindow(this);
        if (ConfirmDialog.Ask(w, L.T("clipPage.clearTitle"), L.T("clipPage.clearBody"), L.T("clipPage.clear"), danger: true))
            _vm.DeleteAll(keepPinned: true);
    }

    private void OnEnable(object sender, RoutedEventArgs e)
    {
        var s = _services.Settings.Clone();
        s.ClipboardHistoryEnabled = true;
        _services.SaveSettings(s);
    }

    private void OnSettings(object sender, RoutedEventArgs e) => _services.ShowStudio(ToolId.Settings, "clipboard");

    public void Dispose()
    {
        _services.DataChanged -= OnDataChanged;
        _services.SettingsChanged -= OnDataChanged;
    }
}
