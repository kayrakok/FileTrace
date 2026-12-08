using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using QuickFlow.App.Controls;
using QuickFlow.App.ViewModels;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Timers;

namespace QuickFlow.App.Views.Pages;

public partial class TimerPage : UserControl, IPage, IDisposable
{
    private readonly AppServices _services;
    private readonly TimerViewModel _vm;
    private readonly DispatcherTimer _ui;

    public TimerPage(AppServices services)
    {
        _services = services;
        InitializeComponent();
        DataContext = _vm = new TimerViewModel(services.Timers);
        foreach (var p in TimerManager.Presets)
        {
            var b = new Button { Style = (Style)FindResource("Chip"), Content = DurationParser.Format(p) };
            b.Click += (_, _) => _vm.Start(p);
            PresetPanel.Children.Add(b);
        }
        _ui = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Render, (_, _) => Tick(), Dispatcher);
        IsVisibleChanged += (_, _) => { if (IsVisible) _ui.Start(); else _ui.Stop(); };
        _services.Timers.Changed += OnChanged;
        Tick();
    }

    public TimerViewModel ViewModel => _vm;

    /// <summary>"stopwatch" focuses the stopwatch and starts it; otherwise the argument pre-fills the duration.</summary>
    public void OnNavigated(string? argument)
    {
        if (argument == "stopwatch")
        {
            if (!_services.Timers.Stopwatch.IsRunning) _vm.StopwatchToggle();
        }
        else if (!string.IsNullOrWhiteSpace(argument)) DurationBox.Text = argument;
        Tick();
        Dispatcher.BeginInvoke(() => DurationBox.Focus(), DispatcherPriority.Input);
    }

    private void OnChanged(object? s, EventArgs e) => Dispatcher.BeginInvoke(Tick);

    private void Tick()
    {
        _vm.Update();
        SwStart.Content = L.T(_vm.StopwatchRunning ? "timerPage.stop" : "timerPage.startSw");
        Ui.SetGlyph(SwStart, _vm.StopwatchRunning ? Glyphs.Pause : Glyphs.Play);
    }

    private void OnStart(object sender, RoutedEventArgs e)
    {
        var err = _vm.Start(DurationBox.Text, LabelBox.Text);
        Error.Text = err ?? "";
        if (err is null)
        {
            DurationBox.Clear();
            LabelBox.Clear();
        }
    }

    private void OnDurationKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { OnStart(sender, e); e.Handled = true; }
    }

    private static TimerRow? RowOf(object sender) => (sender as FrameworkElement)?.DataContext as TimerRow;
    private void OnToggle(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } r) _vm.Toggle(r); }
    private void OnRemove(object sender, RoutedEventArgs e) { if (RowOf(sender) is { } r) _vm.Remove(r); }
    private void OnClearFinished(object sender, RoutedEventArgs e) => _vm.ClearFinished();
    private void OnSwToggle(object sender, RoutedEventArgs e) { _vm.StopwatchToggle(); Tick(); }
    private void OnSwLap(object sender, RoutedEventArgs e) => _vm.StopwatchLap();
    private void OnSwReset(object sender, RoutedEventArgs e) { _vm.StopwatchReset(); Tick(); }

    private void OnCopyLaps(object sender, RoutedEventArgs e)
    {
        var text = string.Join(Environment.NewLine, _vm.Laps.Reverse().Select(l => $"{l.Number}\t{l.Lap}\t{l.Total}"));
        if (text.Length > 0) _services.SetClipboardText(text);
    }

    public void Dispose()
    {
        _ui.Stop();
        _services.Timers.Changed -= OnChanged;
    }
}
