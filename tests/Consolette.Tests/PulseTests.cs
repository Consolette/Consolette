using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>A program that was stopped by force gives no sign of life for a while.</summary>
public class PulseTests
{
    private readonly Clock _clock = new();
    private double _worked; // milliseconds
    private bool _isDeaf;

    private Pulse New(int patience = 0) => new(_clock, () => TimeSpan.FromMilliseconds(_worked), () => _isDeaf) { Patience = patience };

    /// <summary>Time passes, and so many processors work for the program.</summary>
    private void Pass(int milliseconds, double processors)
    {
        _clock.Pass(milliseconds);
        _worked += milliseconds * processors;
    }

    [Fact]
    public void A_program_that_runs_was_not_stopped()
    {
        Pulse pulse = New();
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
        Pulse pulse = New();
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
        Pulse pulse = New();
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

    /// <summary>On a busy computer the signal comes late, and a picture before it would stand in the text of the shell.</summary>
    [Fact]
    public async Task It_waits_for_the_signal_and_not_longer()
    {
        Pulse pulse = New(patience: 60_000);
        pulse.Beat(0);
        _clock.Pass(5000);
        Task<bool> beat = Task.Factory.StartNew(() => pulse.Beat(50), TaskCreationOptions.LongRunning);
        await Task.Delay(200);
        Assert.False(beat.IsCompleted);
        Assert.True(pulse.MayHaveStopped);
        pulse.Heard();
        Assert.False(await beat.WaitAsync(TimeSpan.FromSeconds(30))); // the signal has said it, so nobody has to say it again
        Assert.False(pulse.MayHaveStopped); // the next "go on" is one that nobody needs
    }

    [Fact]
    public void A_key_ends_the_wait()
    {
        Pulse pulse = New(patience: 60_000);
        _clock.Pass(5000);
        int looks = 0;
        Assert.False(pulse.Beat(50, () => ++looks == 3));
        Assert.Equal(3, looks);
    }

    /// <summary>The program has given so much work to the pool of threads that no signal can come.</summary>
    [Theory]
    [InlineData(8, 0, true)] // it works on all processors, and in the stop on none
    [InlineData(0, 0, true)] // all threads wait for something
    [InlineData(8, 8, false)] // only the thread of the pictures got no time
    [InlineData(8, 5, false)]
    [InlineData(1, 0.9, false)]
    public void Without_signals_a_stop_is_known_by_the_work(double before, double meanwhile, bool expected)
    {
        Pulse pulse = New(patience: 60_000);
        for (int i = 0; i < 10; i++)
        {
            pulse.Beat(0);
            Pass(2, before);
            pulse.GoOn(80);
            Pass(80, before);
        }

        _isDeaf = true;
        Pass(1500, meanwhile);
        Assert.Equal(expected, pulse.Beat(0));
        Assert.Equal(!expected, pulse.MayHaveStopped); // when it is known, the signal that comes at last says nothing new
        Assert.False(pulse.Beat(0));
    }

    /// <summary>The work of the program can take long too, for example the check of an answer.</summary>
    [Fact]
    public void After_work_nobody_waits_for_a_signal()
    {
        Pulse pulse = New(patience: 60_000);
        pulse.Beat(16);
        _clock.Pass(3000);
        pulse.GoOn(16);
        Assert.True(pulse.MayHaveStopped); // but it is possible
        _clock.Pass(16);
        Assert.False(pulse.Beat(16));
        _clock.Pass(500);
        Assert.False(pulse.MayHaveStopped);
    }

    /// <summary>A picture that takes long to make is drawn less often.</summary>
    [Fact]
    public void A_long_wait_that_was_planned_is_no_stop()
    {
        Pulse pulse = New();
        pulse.Beat(3000);
        _clock.Pass(3200);
        Assert.False(pulse.MayHaveStopped);
    }

    [Fact]
    public void The_start_is_a_sign_too()
    {
        Pulse pulse = New();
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
