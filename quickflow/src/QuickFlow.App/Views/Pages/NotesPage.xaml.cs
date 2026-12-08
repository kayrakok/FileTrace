using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QuickFlow.App.ViewModels;
using QuickFlow.Core.Localization;

namespace QuickFlow.App.Views.Pages;

public partial class NotesPage : UserControl, IPage, IDisposable
{
    private readonly AppServices _services;
    private readonly NotesViewModel _vm;

    public NotesPage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        DataContext = _vm = new NotesViewModel(services);
        _services.DataChanged += OnDataChanged;
        IsVisibleChanged += (_, _) => { if (!IsVisible) _vm.SaveNow(); };
        InputBindings.Add(new KeyBinding(new RelayCmd(() => OnNew(this, new RoutedEventArgs())), Key.N, ModifierKeys.Control));
    }

    public NotesViewModel ViewModel => _vm;

    /// <summary>Argument "id:123" selects a note; any other text starts a new note with it.</summary>
    public void OnNavigated(string? argument)
    {
        if (argument is not null && argument.StartsWith("id:", StringComparison.Ordinal) && long.TryParse(argument[3..], out var id))
            _vm.Select(id);
        else if (!string.IsNullOrWhiteSpace(argument))
            _vm.New(argument);
        else
            _vm.Refresh();
        Dispatcher.BeginInvoke(() => (_vm.HasSelection ? (UIElement)Editor : SearchBox).Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void OnDataChanged(object? s, EventArgs e) => Dispatcher.BeginInvoke(() => { if (!IsKeyboardFocusWithin) _vm.Refresh(); });

    private void OnNew(object sender, RoutedEventArgs e)
    {
        _vm.New();
        Dispatcher.BeginInvoke(() => Editor.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void OnPin(object sender, RoutedEventArgs e) => _vm.TogglePin();

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (_vm.EditorText.Length > 0) _services.SetClipboardText(_vm.EditorText);
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (_vm.Selected is null) return;
        if (ConfirmDialog.Ask(Window.GetWindow(this), L.T("notesPage.deleteTitle"), L.F("notesPage.deleteBody", _vm.Selected.Title), L.T("common.delete"), danger: true))
            _vm.Delete();
    }

    public void Dispose()
    {
        _vm.SaveNow();
        _services.DataChanged -= OnDataChanged;
    }
}

/// <summary>Minimal ICommand for key bindings.</summary>
public sealed class RelayCmd(Action run) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => run();
}
