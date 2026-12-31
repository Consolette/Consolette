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

    /// <summary>The program can be stopped at every place, also in the middle of such a sign.</summary>
    [Fact]
    public void A_stop_is_found_once_wherever_it_comes()
    {
        _isDeaf = true;
        for (int looks = 1; looks <= 12; looks++)
        {
            Pulse pulse = New();
            _clock.StopBehind(looks, () => Pass(2000, processors: 0));
            int found = 0;
            for (int i = 0; i < 40; i++)
            {
                if (pulse.Beat(50)) found++;
                Pass(50, processors: 1);
            }

            Assert.True(found == 1, $"found {found} times, stopped after {looks} looks at the clock");
        }
    }

    [Fact]
    public void The_signal_is_heard_wherever_the_stop_comes()
    {
        for (int looks = 1; looks <= 12; looks++)
        {
            Pulse pulse = New(patience: 60_000);
            bool isExpected = false;
            _clock.StopBehind(looks, () =>
            {
                Pass(2000, processors: 0);
                var signal = new Thread(() =>
                {
                    isExpected = pulse.MayHaveStopped;
                    pulse.Heard();
                });
                signal.Start();
                signal.Join();
            });
            for (int i = 0; i < 40; i++)
            {
                Assert.False(pulse.Beat(50));
                Pass(50, processors: 1);
            }

            Assert.True(isExpected, $"stopped after {looks} looks at the clock");
        }
    }

    /// <summary>The thread that draws finds the first stop by itself and says it to everybody. That is no signal for the second one.</summary>
    [Fact]
    public void The_next_stop_can_come_at_once()
    {
        _isDeaf = true;
        Pulse pulse = New();
        for (int i = 0; i < 3; i++)
        {
            Pass(2000, processors: 0);
            Assert.True(pulse.Beat(50));
            Pass(1, processors: 1);
            pulse.Heard();
        }
    }

    // ---------- a stop right behind a picture ----------

    /// <summary>Whoever sees a picture can stop the program at once. Then it was stopped right behind the write, and it did not come to its next sign of life.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void After_a_stop_right_behind_a_picture_the_next_one_stands_below_the_text_of_the_shell(int picture)
    {
        MemoryScreen window = StoppedBehind(picture, "Work", output =>
        {
            var stage = new LiveStage(drawsByItself: true, isConsole: false);
            var part = new Counter();
            stage.Begin(part, output);
            return () => stage.End(part, _ => part.Rows(0, 0));
        });
        Assert.Matches($"^Work {picture}\n+suspended\n\\$ fg\nWork \\d+$", window.Text);
    }

    [Fact]
    public void After_a_stop_right_behind_a_question_it_stands_below_the_text_of_the_shell()
    {
        MemoryScreen window = StoppedBehind(1, "? Name", output =>
        {
            var isSeen = new ManualResetEventSlim();
            var question = new Thread(() => UI.With(output, () => new TextBox("Name", new EnterWhen(isSeen)).Default("Ann").Ask()));
            question.Start();
            return () =>
            {
                isSeen.Set();
                question.Join();
            };
        });
        Assert.Matches("^\\? Name[^\n]*\nsuspended\n\\$ fg\n✓ Name  Ann$", window.Text);
    }

    /// <summary>
    /// Stops a program right behind its picture with this number. All threads of the pool work, so nobody gets a signal. <paramref name="begin"/> gives back
    /// what ends the program, and that is called when its next picture is there.
    /// </summary>
    private MemoryScreen StoppedBehind(int picture, string text, Func<UiOutput, Action> begin)
    {
        _isDeaf = true;
        var window = new MemoryScreen(40, 10);
        int pictures = 0;
        var output = new DeviceOutput(codes =>
        {
            window.WriteRaw(codes);
            if (!window.Text.Contains(text) || Interlocked.Increment(ref pictures) != picture) return;
            Pass(2000, processors: 0);
            window.WriteText("\r\nsuspended\r\n$ fg\r\n");
        }, () => (40, 10));
        Pulse.Test = () => New();
        try
        {
            Action end = begin(output);
            bool isSeen = SpinWait.SpinUntil(() => window.Text.Split('\n') is [.., "$ fg", var last] && last.StartsWith(text, StringComparison.Ordinal), 5000);
            string shown = window.Text;
            end();
            Assert.True(isSeen, shown);
        }
        finally
        {
            Pulse.Test = null;
        }

        return window;
    }

    /// <summary>Somebody who presses Enter as soon as they are told to.</summary>
    private sealed class EnterWhen(ManualResetEventSlim isTime) : IKeySource
    {
        public bool PeekKey() => isTime.IsSet;

        public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
        {
            key = new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false);
            return true;
        }

        public void GiveBack(IReadOnlyList<ConsoleKeyInfo> early)
        {
        }
    }

    private sealed class Counter : LivePart
    {
        private int _count;

        internal override List<List<TextSegment>> Rows(int width, int height) => [[new TextSegment($"Work {++_count}", default)]];
    }

    private sealed class Clock : TimeProvider
    {
        private long _now;
        private int _looks;
        private Action? _stop;

        public override long TimestampFrequency => 1000;

        public void Pass(int milliseconds) => _now += milliseconds;

        /// <summary>The program is stopped right behind this look at the clock.</summary>
        public void StopBehind(int looks, Action stop) => (_looks, _stop) = (looks, stop);

        public override long GetTimestamp()
        {
            long now = _now;
            if (_looks > 0 && --_looks == 0) _stop!();
            return now;
        }
    }
}
