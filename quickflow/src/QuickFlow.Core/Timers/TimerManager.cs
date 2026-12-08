namespace QuickFlow.Core.Timers;

public enum TimerState { Running, Paused, Finished }

public sealed class CountdownTimer
{
    internal CountdownTimer(Guid id, string label, TimeSpan duration, DateTimeOffset startedAt)
    {
        Id = id;
        Label = label;
        Duration = duration;
        _endsAt = startedAt + duration;
        State = TimerState.Running;
    }

    private DateTimeOffset _endsAt;
    private TimeSpan _remainingWhenPaused;

    public Guid Id { get; }
    public string Label { get; }
    public TimeSpan Duration { get; }
    public TimerState State { get; internal set; }

    public TimeSpan Remaining(DateTimeOffset now) => State switch
    {
        TimerState.Running => _endsAt - now > TimeSpan.Zero ? _endsAt - now : TimeSpan.Zero,
        TimerState.Paused => _remainingWhenPaused,
        _ => TimeSpan.Zero,
    };

    public double Progress(DateTimeOffset now) => Duration.TotalMilliseconds <= 0 ? 1 : 1 - Remaining(now).TotalMilliseconds / Duration.TotalMilliseconds;

    internal void Pause(DateTimeOffset now)
    {
        if (State != TimerState.Running) return;
        _remainingWhenPaused = Remaining(now);
        State = TimerState.Paused;
    }

    internal void Resume(DateTimeOffset now)
    {
        if (State != TimerState.Paused) return;
        _endsAt = now + _remainingWhenPaused;
        State = TimerState.Running;
    }

    internal bool CheckFinished(DateTimeOffset now)
    {
        if (State == TimerState.Running && now >= _endsAt)
        {
            State = TimerState.Finished;
            return true;
        }
        return false;
    }
}

public sealed class Stopwatch
{
    private readonly TimeProvider _time;
    private DateTimeOffset? _runningSince;
    private TimeSpan _accumulated;
    private readonly List<TimeSpan> _laps = [];

    public Stopwatch(TimeProvider time) => _time = time;

    public bool IsRunning => _runningSince is not null;
    public IReadOnlyList<TimeSpan> Laps => _laps;

    public TimeSpan Elapsed => _accumulated + (_runningSince is { } s ? _time.GetUtcNow() - s : TimeSpan.Zero);

    public void Start()
    {
        _runningSince ??= _time.GetUtcNow();
    }

    public void Stop()
    {
        if (_runningSince is { } s)
        {
            _accumulated += _time.GetUtcNow() - s;
            _runningSince = null;
        }
    }

    public void Reset()
    {
        _runningSince = null;
        _accumulated = TimeSpan.Zero;
        _laps.Clear();
    }

    /// <summary>Records a lap: total elapsed at the moment. Lap duration = difference with the previous lap.</summary>
    public TimeSpan Lap()
    {
        var e = Elapsed;
        _laps.Add(e);
        return _laps.Count == 1 ? e : e - _laps[^2];
    }

    public TimeSpan LapDuration(int index) => index == 0 ? _laps[0] : _laps[index] - _laps[index - 1];
}

/// <summary>
/// Holds countdowns and the stopwatch. Time comes from <see cref="TimeProvider"/> so it is testable;
/// the UI calls <see cref="Tick"/> a few times per second while anything runs.
/// </summary>
public sealed class TimerManager
{
    private readonly TimeProvider _time;
    private readonly List<CountdownTimer> _timers = [];
    private readonly object _gate = new();

    public TimerManager(TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        Stopwatch = new Stopwatch(_time);
    }

    public Stopwatch Stopwatch { get; }

    public static readonly TimeSpan[] Presets =
    [
        TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(30), TimeSpan.FromMinutes(45), TimeSpan.FromHours(1),
    ];

    public const int MaxTimers = 20;

    public event EventHandler<CountdownTimer>? TimerFinished;
    public event EventHandler? Changed;

    public DateTimeOffset Now => _time.GetUtcNow();

    public IReadOnlyList<CountdownTimer> Timers
    {
        get { lock (_gate) return _timers.ToList(); }
    }

    public bool AnyActive
    {
        get { lock (_gate) return Stopwatch.IsRunning || _timers.Any(t => t.State == TimerState.Running); }
    }

    public CountdownTimer Start(TimeSpan duration, string? label = null)
    {
        if (duration <= TimeSpan.Zero || duration > DurationParser.Max) throw new ArgumentOutOfRangeException(nameof(duration));
        CountdownTimer t;
        lock (_gate)
        {
            if (_timers.Count(x => x.State != TimerState.Finished) >= MaxTimers) throw new InvalidOperationException("Too many timers.");
            t = new CountdownTimer(Guid.NewGuid(), string.IsNullOrWhiteSpace(label) ? DurationParser.Format(duration) : label.Trim(), duration, Now);
            _timers.Add(t);
        }
        Changed?.Invoke(this, EventArgs.Empty);
        return t;
    }

    public void Pause(Guid id) => With(id, t => t.Pause(Now));
    public void Resume(Guid id) => With(id, t => t.Resume(Now));

    public void Remove(Guid id)
    {
        lock (_gate) _timers.RemoveAll(t => t.Id == id);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ClearFinished()
    {
        lock (_gate) _timers.RemoveAll(t => t.State == TimerState.Finished);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void With(Guid id, Action<CountdownTimer> a)
    {
        lock (_gate)
        {
            var t = _timers.FirstOrDefault(x => x.Id == id);
            if (t is null) return;
            a(t);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Checks for finished timers and raises <see cref="TimerFinished"/> once per timer.</summary>
    public void Tick()
    {
        List<CountdownTimer> finished;
        lock (_gate) finished = _timers.Where(t => t.CheckFinished(Now)).ToList();
        foreach (var t in finished) TimerFinished?.Invoke(this, t);
        if (finished.Count > 0) Changed?.Invoke(this, EventArgs.Empty);
    }
}
