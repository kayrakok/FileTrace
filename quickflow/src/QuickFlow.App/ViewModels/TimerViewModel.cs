using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using QuickFlow.Core.Localization;
using QuickFlow.Core.Timers;

namespace QuickFlow.App.ViewModels;

public sealed partial class TimerRow(Guid id) : ObservableObject
{
    public Guid Id { get; } = id;
    [ObservableProperty] private string _label = "";
    [ObservableProperty] private string _remaining = "";
    [ObservableProperty] private string _detail = "";
    [ObservableProperty] private double _progress;
    [ObservableProperty] private TimerState _state;
    public bool IsRunning => State == TimerState.Running;
    public bool IsFinished => State == TimerState.Finished;
    partial void OnStateChanged(TimerState value)
    {
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(IsFinished));
    }
}

public sealed record LapRow(string Number, string Lap, string Total);

public sealed partial class TimerViewModel : ObservableObject
{
    private readonly TimerManager _timers;

    public TimerViewModel(TimerManager timers)
    {
        _timers = timers;
        Update();
    }

    public ObservableCollection<TimerRow> Timers { get; } = [];
    public ObservableCollection<LapRow> Laps { get; } = [];

    [ObservableProperty] private string _stopwatchText = "00:00.0";
    [ObservableProperty] private bool _stopwatchRunning;

    /// <summary>Refreshes rows in place so bindings do not flicker.</summary>
    public void Update()
    {
        var now = _timers.Now;
        var list = _timers.Timers;
        for (var i = Timers.Count - 1; i >= 0; i--)
            if (list.All(t => t.Id != Timers[i].Id)) Timers.RemoveAt(i);
        var c = L.CultureFor(L.Current);
        foreach (var t in list)
        {
            var row = Timers.FirstOrDefault(r => r.Id == t.Id);
            if (row is null)
            {
                row = new TimerRow(t.Id);
                Timers.Add(row);
            }
            row.Label = t.Label;
            row.State = t.State;
            row.Remaining = DurationParser.Format(t.Remaining(now));
            row.Progress = Math.Clamp(t.Progress(now), 0, 1);
            row.Detail = t.State switch
            {
                TimerState.Running => L.F("timer.endsAt", (DateTimeOffset.Now + t.Remaining(now)).ToString("t", c)),
                TimerState.Paused => L.T("timerPage.paused"),
                _ => L.T("timerPage.done"),
            };
        }

        var sw = _timers.Stopwatch;
        StopwatchText = DurationParser.Format(sw.Elapsed, showTenths: true);
        StopwatchRunning = sw.IsRunning;
        if (Laps.Count != sw.Laps.Count)
        {
            Laps.Clear();
            for (var i = sw.Laps.Count - 1; i >= 0; i--)
                Laps.Add(new LapRow("#" + (i + 1), DurationParser.Format(sw.LapDuration(i), true), DurationParser.Format(sw.Laps[i], true)));
        }
    }

    public string? Start(string durationText, string? label)
    {
        if (!DurationParser.TryParse(durationText, out var d) || d <= TimeSpan.Zero) return L.T("timer.invalid");
        try
        {
            _timers.Start(d, label);
        }
        catch (InvalidOperationException)
        {
            return L.F("timerPage.tooMany", TimerManager.MaxTimers);
        }
        catch (ArgumentOutOfRangeException)
        {
            return L.T("timer.invalid");
        }
        Update();
        return null;
    }

    public void Start(TimeSpan d) { _timers.Start(d); Update(); }

    public void Toggle(TimerRow row)
    {
        if (row.State == TimerState.Running) _timers.Pause(row.Id);
        else if (row.State == TimerState.Paused) _timers.Resume(row.Id);
        Update();
    }

    public void Remove(TimerRow row) { _timers.Remove(row.Id); Update(); }
    public void ClearFinished() { _timers.ClearFinished(); Update(); }

    public void StopwatchToggle()
    {
        if (_timers.Stopwatch.IsRunning) _timers.Stopwatch.Stop(); else _timers.Stopwatch.Start();
        Update();
    }

    public void StopwatchLap()
    {
        if (_timers.Stopwatch.IsRunning) _timers.Stopwatch.Lap();
        Update();
    }

    public void StopwatchReset()
    {
        _timers.Stopwatch.Reset();
        Laps.Clear();
        Update();
    }
}
