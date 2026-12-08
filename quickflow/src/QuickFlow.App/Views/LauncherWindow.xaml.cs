using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using QuickFlow.App.Infrastructure;
using QuickFlow.App.ViewModels;
using QuickFlow.Core.Commands;
using QuickFlow.Core.Settings;

namespace QuickFlow.App.Views;

public partial class LauncherWindow : Window
{
    private readonly AppServices _services;
    private readonly LauncherViewModel _vm;
    private bool _suppressDeactivate;
    private bool _closing;

    public LauncherWindow(AppServices services)
    {
        _services = services;
        _vm = new LauncherViewModel(services);
        DataContext = _vm;
        InitializeComponent();
        PreviewKeyDown += OnKey;
        Deactivated += (_, _) =>
        {
            if (!_suppressDeactivate && _services.Settings.HideOnFocusLost) HideLauncher();
        };
        SourceInitialized += (_, _) => _services.Theme.ApplyToWindow(this);
        Closing += (_, e) =>
        {
            if (!_closing) { e.Cancel = true; HideLauncher(); }
        };
    }

    public LauncherViewModel ViewModel => _vm;

    /// <summary>Creates the native window up front so the first hotkey press shows it instantly.</summary>
    public void Prepare()
    {
        new WindowInteropHelper(this).EnsureHandle();
    }

    public new void Close()
    {
        _closing = true;
        base.Close();
    }

    public void Toggle()
    {
        if (IsVisible && IsActive) HideLauncher();
        else ShowLauncher();
    }

    public void ShowLauncher()
    {
        if (!_services.Settings.RememberLastQuery) _vm.Query = "";
        else _vm.Search(_vm.Query);
        if (_vm.Query.Length == 0) _vm.Search("");
        PositionOnActiveScreen();
        _vm.IsVisible = true;
        Show();
        Activate();
        Native.ForceForeground(new WindowInteropHelper(this).Handle);
        QueryBox.Focus();
        Keyboard.Focus(QueryBox);
        QueryBox.SelectAll();
        Animate();
    }

    public void HideLauncher()
    {
        if (!IsVisible) return;
        _vm.IsVisible = false;
        Hide();
    }

    private void Animate()
    {
        var level = _services.Settings.Animations;
        if (level == AnimationLevel.Off)
        {
            Root.Opacity = 1;
            Slide.Y = 0;
            return;
        }
        var ms = level == AnimationLevel.Reduced ? 90 : 160;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
        if (level == AnimationLevel.Full)
            Slide.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, new DoubleAnimation(-10, 0, TimeSpan.FromMilliseconds(ms + 40)) { EasingFunction = ease });
    }

    /// <summary>Centered horizontally on the monitor under the mouse, upper third vertically.</summary>
    private void PositionOnActiveScreen()
    {
        Native.GetCursorPos(out var p);
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X, p.Y));
        var source = PresentationSource.FromVisual(this);
        var scale = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
        var wa = screen.WorkingArea;
        var left = wa.Left * scale;
        var top = wa.Top * scale;
        var width = wa.Width * scale;
        var height = wa.Height * scale;
        Left = left + (width - Width) / 2;
        Top = top + height * 0.18;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        var alt = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        switch (key)
        {
            case Key.Escape:
                if (_vm.Query.Length > 0) _vm.Query = "";
                else HideLauncher();
                e.Handled = true;
                break;
            case Key.Down:
                _vm.Move(1); Scroll(); e.Handled = true; break;
            case Key.Up:
                _vm.Move(-1); Scroll(); e.Handled = true; break;
            case Key.PageDown:
                _vm.Move(5); Scroll(); e.Handled = true; break;
            case Key.PageUp:
                _vm.Move(-5); Scroll(); e.Handled = true; break;
            case Key.Enter:
                Run(_vm.SelectedIndex, ctrl || shift);
                e.Handled = true;
                break;
            case Key.Tab:
                _vm.Complete();
                QueryBox.CaretIndex = QueryBox.Text.Length;
                e.Handled = true;
                break;
            case Key.C when ctrl && QueryBox.SelectionLength == 0 && _vm.Selected is not null:
                if (_vm.CopyTextOfSelected() is { } text)
                {
                    _services.SetClipboardText(text);
                    _vm.Status = Core.Localization.L.T("launcher.copied");
                }
                e.Handled = true;
                break;
            case Key.OemComma when ctrl:
                _services.ShowStudio(ToolId.Settings, null);
                e.Handled = true;
                break;
            case >= Key.D1 and <= Key.D9 when alt:
                Run(key - Key.D1, false);
                e.Handled = true;
                break;
        }
    }

    private void Scroll()
    {
        if (_vm.Selected is { } s) ResultList.ScrollIntoView(s);
    }

    private void Run(int index, bool secondary)
    {
        _suppressDeactivate = true;
        try
        {
            if (_vm.Execute(index, secondary, this))
            {
                if (_vm.Status is not null)
                {
                    // Brief confirmation, then hide.
                    var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
                    t.Tick += (_, _) => { t.Stop(); HideLauncher(); };
                    t.Start();
                }
                else HideLauncher();
            }
        }
        finally
        {
            _suppressDeactivate = false;
        }
    }

    private void OnResultClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        if (ItemsControl.ContainerFromElement(ResultList, (DependencyObject)e.OriginalSource) is ListBoxItem item)
            Run(ResultList.ItemContainerGenerator.IndexFromContainer(item), false);
    }

    private void OnResultRightClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(ResultList, (DependencyObject)e.OriginalSource) is not ListBoxItem item) return;
        var index = ResultList.ItemContainerGenerator.IndexFromContainer(item);
        if (index < 0 || index >= _vm.Results.Count) return;
        var r = _vm.Results[index].Result;
        var menu = new ContextMenu();
        void Add(string label, QfAction a)
        {
            var mi = new MenuItem { Header = label };
            mi.Click += (_, _) =>
            {
                _suppressDeactivate = true;
                try { if (_vm.Run(r, a, this)) HideLauncher(); }
                finally { _suppressDeactivate = false; }
            };
            menu.Items.Add(mi);
        }
        if (r.Action is not null) Add(Core.Localization.L.T("launcher.run"), r.Action);
        foreach (var s in r.SecondaryActions) Add(s.Label, s.Action);
        if (r.CopyText is { } ct) Add(Core.Localization.L.T("action.copy"), new CopyTextAction(ct));
        if (menu.Items.Count == 0) return;
        _suppressDeactivate = true;
        menu.Closed += (_, _) => _suppressDeactivate = false;
        menu.IsOpen = true;
    }

    private void OnSettings(object sender, RoutedEventArgs e) => _services.ShowStudio(ToolId.Settings, null);
    private void OnStudio(object sender, RoutedEventArgs e) => _services.ShowStudio(ToolId.Home, null);
}
