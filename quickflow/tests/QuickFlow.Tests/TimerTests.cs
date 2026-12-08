using QuickFlow.Core.Timers;

namespace QuickFlow.Tests;

public class TimerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("15m", 900)]
    [InlineData("15", 900)]
    [InlineData("90s", 90)]
    [InlineData("1h30m", 5400)]
    [InlineData("1h 30m", 5400)]
    [InlineData("1 saat 30 dakika", 5400)]
    [InlineData("2 sa ve 5 dk", 7500)]
    [InlineData("15 dk", 900)]
    [InlineData("1,5 saat", 5400)]
    [InlineData("1:30", 90)]
    [InlineData("01:02:03", 3723)]
    [InlineData("45 sn", 45)]
    public void ParsesDurations(string s, int seconds)
    {
        Assert.True(DurationParser.TryParse(s, out var d), s);
        Assert.Equal(TimeSpan.FromSeconds(seconds), d);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("15 elma")]
    [InlineData("1:75")]
    [InlineData("8d")] // over the 7 day limit
    [InlineData("5m tea")]
    public void RejectsInvalidDurations(string s) => Assert.False(DurationParser.TryParse(s, out _));

    [Fact]
    public void FormatsDurations()
    {
        Assert.Equal("15:00", DurationParser.Format(TimeSpan.FromMinutes(15)));
        Assert.Equal("1:05:09", DurationParser.Format(new TimeSpan(1, 5, 9)));
        Assert.Equal("00:01.5", DurationParser.Format(TimeSpan.FromMilliseconds(1500), true));
    }

    [Fact]
    public void CountdownFinishesOnceAndCanPause()
    {
        var time = new FakeTime(T0);
        var m = new TimerManager(time);
        var finished = new List<string>();
        m.TimerFinished += (_, t) => finished.Add(t.Label);
        var t = m.Start(TimeSpan.FromMinutes(5), "Çay");
        time.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(TimeSpan.FromMinutes(3), t.Remaining(time.Now));
        m.Pause(t.Id);
        time.Advance(TimeSpan.FromMinutes(10));
        m.Tick();
        Assert.Empty(finished);
        Assert.Equal(TimeSpan.FromMinutes(3), t.Remaining(time.Now));
        m.Resume(t.Id);
        time.Advance(TimeSpan.FromMinutes(3));
        m.Tick();
        m.Tick();
        Assert.Equal(["Çay"], finished);
        Assert.Equal(TimerState.Finished, t.State);
        Assert.Equal(1, t.Progress(time.Now));
        m.ClearFinished();
        Assert.Empty(m.Timers);
    }

    [Fact]
    public void DefaultLabelAndLimits()
    {
        var m = new TimerManager(new FakeTime(T0));
        Assert.Equal("25:00", m.Start(TimeSpan.FromMinutes(25)).Label);
        Assert.Throws<ArgumentOutOfRangeException>(() => m.Start(TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => m.Start(TimeSpan.FromDays(8)));
        for (var i = 1; i < TimerManager.MaxTimers; i++) m.Start(TimeSpan.FromMinutes(1));
        Assert.Throws<InvalidOperationException>(() => m.Start(TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void StopwatchWithLaps()
    {
        var time = new FakeTime(T0);
        var m = new TimerManager(time);
        var sw = m.Stopwatch;
        sw.Start();
        time.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(TimeSpan.FromSeconds(10), sw.Lap());
        time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(TimeSpan.FromSeconds(5), sw.Lap());
        sw.Stop();
        time.Advance(TimeSpan.FromSeconds(100));
        Assert.Equal(TimeSpan.FromSeconds(15), sw.Elapsed);
        Assert.Equal(TimeSpan.FromSeconds(5), sw.LapDuration(1));
        sw.Start();
        time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(TimeSpan.FromSeconds(16), sw.Elapsed);
        Assert.True(m.AnyActive);
        sw.Reset();
        Assert.Equal(TimeSpan.Zero, sw.Elapsed);
        Assert.Empty(sw.Laps);
    }
}
