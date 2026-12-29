using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary><see cref="UI.Time(StyledLine, Action)"/> and <see cref="UI.Countdown"/>, and counters that move by themselves.</summary>
public sealed class TimeWorkTests
{
    private static MemoryScreen Play(Action<MemoryScreen> work, int width = 50, int height = 10)
    {
        var screen = new MemoryScreen(width, height);
        screen.Run(() => work(screen));
        return screen;
    }

    // ------------------------------------------------------------------ UI.Time

    [Fact]
    public void The_time_runs_beside_the_text_and_one_line_stays()
    {
        MemoryScreen screen = Play(s => UI.Time("Build", () =>
        {
            s.Wait(0.5);
            Film.Shows("⠦ Build  0.5 s", s);
            s.Wait(2.7);
            Film.Shows("⠋ Build  3.2 s", s);
        }));
        Film.Shows("✓ Build  3.2 s", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void Nothing_jumps_while_the_digits_change()
    {
        Play(s => UI.Time("Build", () =>
        {
            var places = new HashSet<(int Unit, int Length)>();
            for (int i = 0; i < 590; i++)
            {
                s.Wait(0.1);
                string row = s.Text;
                places.Add((row.LastIndexOf(" s", StringComparison.Ordinal), row.Length));
            }

            Assert.Equal((14 - 2, 14), Assert.Single(places)); // "⠋ Build  3.2 s" and "⠋ Build   42 s"
        }));
    }

    [Fact]
    public void Nothing_jumps_with_tenths()
    {
        Play(s => UI.Time("Build", time =>
        {
            time.Tenths();
            var places = new HashSet<(int Unit, int Length)>();
            for (int i = 0; i < 590; i++)
            {
                s.Wait(0.1);
                string row = s.Text;
                places.Add((row.LastIndexOf(" s", StringComparison.Ordinal), row.Length));
            }

            Assert.Equal((13, 15), Assert.Single(places)); // "⠋ Build   9.9 s" and "⠋ Build  10.0 s"
            s.Wait(1.5);
            Film.Shows("⠦ Build   1:00.5 min", s);
        }));
    }

    [Fact]
    public void Work_gives_its_result_back()
    {
        MemoryScreen screen = Play(s => Assert.Equal(12, UI.Time("Reading", () =>
        {
            s.Wait(0.5);
            return 12;
        })));
        Film.Shows("✓ Reading  0.5 s", screen);
    }

    [Fact]
    public void The_work_gets_the_counter_for_laps_and_looks()
    {
        MemoryScreen screen = Play(s => UI.Time("Build", time =>
        {
            time.Style(TimeCounterStyles.Bar);
            s.Wait(1.2);
            time.Lap("Restore");
            s.Wait(12);
            time.Lap("Compile").Pause();
            s.Wait(100);
            Film.Shows("‖ Build  ━━━━━━────────────────────────   0:13\n  Restore  1.2 s\n  Compile   12 s", s);
        }));
        Film.Shows("✓ Build  13 s\n  Restore  1.2 s\n  Compile   12 s", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void An_error_is_shown_and_thrown()
    {
        MemoryScreen screen = Play(s => Assert.Throws<IOException>(() => UI.Time("Build", new Action(() =>
        {
            s.Wait(2);
            throw new IOException("no such file");
        }))));
        Film.Shows("✗ Build: no such file  2.0 s", screen);
        Film.IsGivenBack(screen);
        screen = Play(_ => Assert.Throws<OperationCanceledException>(() => UI.Time("Build", new Action(() => throw new OperationCanceledException()))));
        Film.Shows("! Build was cancelled  0 ms", screen);
    }

    [Fact]
    public async Task Async_work_gives_its_result_back()
    {
        var pipe = MemoryScreen.Pipe();
        Task<string>? work = null;
        await pipe.Run(() => work = UI.Time("Reading", async time =>
        {
            await Task.Yield();
            time.Lap("First");
            return "text";
        }));
        Assert.Equal("text", await work!);
        Film.Shows("▸ Reading\n✓ Reading  0 ms\n  First  0 ms", pipe);
        Assert.DoesNotContain('\x1b', pipe.Codes);

        var screen = new MemoryScreen(40, 5);
        await screen.Run(() => UI.Time("Reading", async () =>
        {
            await Task.Yield();
            screen.Wait(1);
            Film.Shows("⠹ Reading  1.0 s", screen);
        }));
        Film.Shows("✓ Reading  1.0 s", screen);
        await screen.Run(() => Assert.ThrowsAsync<IOException>(() => UI.Time("Writing", async () =>
        {
            await Task.Yield();
            throw new IOException("full");
        })));
        Film.Shows("✓ Reading  1.0 s\n✗ Writing: full  0 ms", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void Missing_work_is_said_at_once()
    {
        Assert.Throws<ArgumentNullException>(() => UI.Time("x", (Action)null!));
        Assert.Throws<ArgumentNullException>(() => UI.Time("x", (Action<TimeCounter>)null!));
        Assert.Throws<ArgumentNullException>(() => UI.Time("x", (Func<int>)null!));
        Assert.Throws<ArgumentNullException>(() => UI.Time("x", (Func<TimeCounter, int>)null!));
        Assert.Throws<ArgumentNullException>(() => { _ = UI.Time("x", (Func<Task>)null!); });
        Assert.Throws<ArgumentNullException>(() => { _ = UI.Time("x", (Func<TimeCounter, Task>)null!); });
        Assert.Throws<ArgumentNullException>(() => { _ = UI.Time("x", (Func<Task<int>>)null!); });
        Assert.Throws<ArgumentNullException>(() => { _ = UI.Time("x", (Func<TimeCounter, Task<int>>)null!); });
    }

    [Fact]
    public void A_low_window_keeps_the_last_laps_and_the_end_has_all()
    {
        MemoryScreen screen = Play(s => UI.Time("Build", time =>
        {
            for (int i = 1; i <= 9; i++) time.Lap($"Step {i}");
            s.Wait(1);
            string[] rows = s.Text.Split('\n');
            Assert.StartsWith("⠹ Build", rows[0]);
            Assert.Equal("  Step 9  0 ms", rows[^1]);
            Assert.True(rows.Length <= 5);
        }), height: 5);
        Assert.EndsWith("  Step 9  0 ms", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(12)]
    [InlineData(4)]
    [InlineData(1)]
    public void A_long_text_wraps_and_leaves_nothing_behind(int width)
    {
        MemoryScreen screen = Play(s =>
        {
            UI.Countdown("x", TimeSpan.Zero);
            Assert.Throws<IOException>(() => UI.Time("Loading the tables of the very large database 語", new Action(() =>
            {
                s.Wait(3);
                Assert.All(s.Text.Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width));
                throw new IOException("x");
            })));
        }, width, height: 60);
        Assert.StartsWith("✗", screen.Text);
        Film.IsGivenBack(screen);
    }

    // ------------------------------------------------------------------ UI.Countdown

    [Fact]
    public void A_countdown_waits_and_leaves_nothing()
    {
        var screen = new MemoryScreen(50, 10);
        screen.Run(() =>
        {
            Task waits = UI.CountdownAsync("The server starts again", TimeSpan.FromSeconds(10));
            screen.Wait(2.5);
            Film.Shows("⠙ The server starts again  0:08 left", screen);
            Assert.False(waits.IsCompleted);
            screen.Wait(8);
            waits.GetAwaiter().GetResult();
            UI.Say("after");
        });
        Film.Shows("after", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_countdown_can_be_cancelled()
    {
        var screen = new MemoryScreen(50, 10);
        screen.Run(() =>
        {
            using var stop = new CancellationTokenSource();
            Task waits = UI.CountdownAsync("Break", TimeSpan.FromMinutes(10), TimeCounterStyles.Ring, stop.Token);
            screen.Wait(1);
            Assert.Contains("9:59", screen.Text);
            stop.Cancel();
            Assert.ThrowsAny<OperationCanceledException>(() => waits.GetAwaiter().GetResult());
            Assert.ThrowsAny<OperationCanceledException>(() => UI.Countdown("Break", TimeSpan.FromMinutes(10), cancellationToken: stop.Token));
        });
        Film.Shows("", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void In_a_pipe_a_countdown_is_one_line()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() =>
        {
            Task waits = UI.CountdownAsync("The server starts again", TimeSpan.FromSeconds(10));
            Assert.False(waits.IsCompleted);
            pipe.Wait(10.1);
            waits.GetAwaiter().GetResult();
        });
        Film.Shows("▸ The server starts again  10 s", pipe);
        Assert.DoesNotContain('\x1b', pipe.Codes);
    }

    [Fact]
    public void Without_a_text_only_the_time_is_there()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => UI.CountdownAsync("", TimeSpan.FromSeconds(10)));
        Film.Shows("▸ 10 s", pipe);
        MemoryScreen screen = Play(s => UI.Time("", () =>
        {
            s.Wait(2);
            Film.Shows("2.0 s", s);
        }));
        Film.Shows("✓ 2.0 s", screen);
    }

    [Fact]
    public void A_test_does_not_wait()
    {
        long began = Environment.TickCount64;
        Recording shown = UI.Test(() =>
        {
            UI.Countdown("Break", TimeSpan.FromHours(3));
            UI.Say("after");
        });
        Assert.EndsWith("after", shown.Text);
        Assert.True(Environment.TickCount64 - began < 60_000);
    }

    // ------------------------------------------------------------------ in other pictures

    [Fact]
    public void In_a_live_picture_every_counter_moves()
    {
        Play(s =>
        {
            var time = new TimeCounter();
            UI.Live(new Stack(new StatCard("Up", time), new Pane(new TimeCounter("Break").Down(TimeSpan.FromMinutes(5)))), () =>
            {
                s.Wait(65);
                Assert.Contains("│ 1:05 ", s.Text);
                Assert.Contains("Break  3:55 left", s.Text);
            });
        });
    }

    [Fact]
    public async Task In_a_full_screen_it_moves_by_itself()
    {
        var memory = new MemoryScreen(40, 5);
        await memory.Run(() => UI.FullScreen(async screen =>
        {
            int pictures = 0;
            var time = new TimeCounter("Build").Style(TimeCounterStyles.Bar);
            screen.Show(() =>
            {
                pictures++;
                return time;
            });
            await Task.Yield();
            Assert.Contains("0:00", memory.Text);
            memory.Wait(3.2);
            Assert.Contains("0:03", memory.Text);
            Assert.InRange(pictures, 4, 6); // one for every second, and not 20
            time.Pause();
            memory.Wait(0.2);
            Assert.Contains("‖ Build", memory.Text);
            pictures = 0;
            memory.Wait(10);
            Assert.Equal(0, pictures);
        }));
    }

    [Fact]
    public async Task A_card_needs_one_picture_in_a_second()
    {
        var memory = new MemoryScreen(40, 5);
        await memory.Run(() => UI.FullScreen(async screen =>
        {
            int pictures = 0;
            var card = new StatCard("Running for", new TimeCounter());
            screen.Show(() =>
            {
                pictures++;
                return card;
            });
            await Task.Yield();
            memory.Wait(10.2);
            Assert.Contains("0:10", memory.Text);
            Assert.InRange(pictures, 10, 12);
        }));
    }

    [Fact]
    public async Task A_page_that_does_not_show_it_any_more_is_not_drawn()
    {
        var memory = new MemoryScreen(40, 5);
        await memory.Run(() => UI.FullScreen(async screen =>
        {
            int pictures = 0;
            screen.Show(new TimeCounter("Build"));
            memory.Wait(1);
            screen.Show(() =>
            {
                pictures++;
                return new Pane("text");
            });
            await Task.Yield();
            memory.Wait(5);
            Assert.Equal(1, pictures);
        }));
    }

    [Fact]
    public void In_a_full_screen_it_moves_while_the_program_waits_for_a_key()
    {
        var memory = new MemoryScreen(40, 5);
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show(new TimeCounter("Build"));
            memory.Wait(2.5);
            Assert.Contains("Build  0.0 s", memory.Text);
            screen.Wait(TimeSpan.FromMilliseconds(100)); // here the program waits, and its clock does not move
            Assert.Contains("Build  2.5 s", memory.Text);
        }));
    }

    [Fact]
    public void In_the_film_of_a_full_screen_it_moves_too()
    {
        Consolette.Film film = UI.Film(() => UI.FullScreen(screen =>
        {
            screen.Show(new TimeCounter("Build").Style(TimeCounterStyles.Bar));
            screen.Wait(TimeSpan.FromTicks(10));
            screen.Wait(TimeSpan.FromSeconds(3.5));
        }), width: 40, height: 4);
        string text = film.At(3.2).Text;
        Assert.Contains("0:03", text);
    }
}
