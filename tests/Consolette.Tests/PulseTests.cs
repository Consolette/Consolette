using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>A program that was stopped by force gives no sign of life for a while.</summary>
public class PulseTests
{
    private readonly Clock _clock = new();

    [Fact]
    public void A_program_that_runs_was_not_stopped()
    {
        var pulse = new Pulse(_clock);
        for (int i = 0; i < 100; i++)
        {
            pulse.Beat(50);
            _clock.Pass(80);
            Assert.False(pulse.MayHaveStopped);
        }
    }

    [Fact]
    public void Without_a_sign_for_a_long_time_it_may_have_been_stopped()
    {
        var pulse = new Pulse(_clock);
        pulse.Beat(50);
        _clock.Pass(549);
        Assert.False(pulse.MayHaveStopped);
        _clock.Pass(2);
        Assert.True(pulse.MayHaveStopped);
    }

    /// <summary>The signal for the end of the stop comes in another thread, and the one that draws can be faster.</summary>
    [Fact]
    public void The_first_sign_after_it_does_not_hide_it()
    {
        var pulse = new Pulse(_clock);
        pulse.Beat(0);
        _clock.Pass(5000);
        pulse.Beat(50);
        Assert.True(pulse.MayHaveStopped);
        _clock.Pass(400);
        pulse.Beat(50);
        Assert.True(pulse.MayHaveStopped);
        _clock.Pass(200);
        Assert.False(pulse.MayHaveStopped);
    }

    /// <summary>A picture that takes long to make is drawn less often.</summary>
    [Fact]
    public void A_long_wait_that_was_planned_is_no_stop()
    {
        var pulse = new Pulse(_clock);
        pulse.Beat(3000);
        _clock.Pass(3200);
        Assert.False(pulse.MayHaveStopped);
    }

    [Fact]
    public void The_start_is_a_sign_too()
    {
        var pulse = new Pulse(_clock);
        Assert.False(pulse.MayHaveStopped);
        _clock.Pass(501);
        Assert.True(pulse.MayHaveStopped);
    }

    private sealed class Clock : TimeProvider
    {
        private long _now;

        public override long TimestampFrequency => 1000;

        public void Pass(int milliseconds) => _now += milliseconds;

        public override long GetTimestamp() => _now;
    }
}
