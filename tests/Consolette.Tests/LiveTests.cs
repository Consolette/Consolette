using Xunit;

namespace Consolette.Tests;

/// <summary>What stands on the screen while something moves. The clock is the one of the screen, so nothing depends on real time.</summary>
internal static class Film
{
    public static void Shows(string expected, MemoryScreen screen) => Assert.Equal(expected.Replace("\r\n", "\n"), screen.Text);

    /// <summary>The terminal is as it was before: a visible cursor and nothing in its tab.</summary>
    public static void IsGivenBack(MemoryScreen screen)
    {
        Assert.True(screen.CursorVisible);
        Assert.Null(screen.TabProgress);
        Assert.Equal(Count(screen.Codes, "\x1b[?25l"), Count(screen.Codes, "\x1b[?25h"));
    }

    public static int Count(string text, string part) => text.Split(part).Length - 1;

    /// <summary>Lets the time of the screen pass until this text is there. A text that never comes makes the test red, it does not wait for ever.</summary>
    public static void WaitsFor(string text, MemoryScreen screen)
    {
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        while (!screen.Text.Contains(text))
        {
            Assert.True(System.Diagnostics.Stopwatch.GetElapsedTime(began) < TimeSpan.FromSeconds(30), $"'{text}' does not come: {screen.Text}");
            screen.Wait(0.05);
        }
    }
}

public sealed class LiveTests
{
    [Fact]
    public void A_component_is_drawn_again_when_it_changed()
    {
        var screen = new MemoryScreen(30, 8);
        var table = new Table("Name", "Qty").Row("apple", "3");
        screen.Run(() => UI.Live(table, () =>
        {
            screen.Wait(0.1);
            Assert.Contains("apple", screen.Text);
            Assert.False(screen.CursorVisible);
            table.Row("pear", "7");
            Assert.DoesNotContain("pear", screen.Text);
            screen.Wait(0.1);
            Assert.Contains("pear", screen.Text);
        }));
        Assert.Equal(1, Film.Count(screen.Text, "Name"));
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_picture_that_does_not_change_writes_nothing()
    {
        var screen = new MemoryScreen(30, 8);
        screen.Run(() => UI.Live("the same", () =>
        {
            screen.Wait(0.1);
            int before = screen.Codes.Length;
            screen.Wait(2);
            Assert.Equal(before, screen.Codes.Length);
        }));
        Film.Shows("the same", screen);
    }

    [Fact]
    public void Only_the_changed_cells_are_written()
    {
        var screen = new MemoryScreen(60, 10);
        screen.Run(() => UI.Live(area =>
        {
            area.Show(new Stack("one row that stays", "count 1", "another row that stays"));
            screen.Wait(0.1);
            int before = screen.Codes.Length;
            area.Show(new Stack("one row that stays", "count 2", "another row that stays"));
            screen.Wait(0.1);
            string written = screen.Codes[before..];
            Assert.Contains("2", written);
            Assert.DoesNotContain("stays", written);
            Assert.True(written.Length < 60, written.Replace("\x1b", "^"));
        }));
        Film.Shows("one row that stays\ncount 2\nanother row that stays", screen);
    }

    [Fact]
    public void Text_of_the_program_goes_above_the_picture()
    {
        var screen = new MemoryScreen(30, 8);
        screen.Run(() =>
        {
            UI.Say("before");
            UI.Live(area =>
            {
                area.Show("picture");
                screen.Wait(0.1);
                UI.Say("one");
                UI.Say("two");
                area.Say($"<b>three</>");
                screen.Wait(0.1);
                Film.Shows("before\none\ntwo\nthree\npicture", screen);
                UI.Say("last");
            });
            UI.Say("after");
        });
        Film.Shows("before\none\ntwo\nthree\nlast\npicture\nafter", screen);
    }

    [Fact]
    public void Text_scrolls_away_without_breaking_the_picture()
    {
        var screen = new MemoryScreen(20, 5);
        screen.Run(() => UI.Live(new Stack("top", "bottom"), () =>
        {
            for (int i = 1; i <= 30; i++)
            {
                UI.Say($"line {i}");
                screen.Wait(0.05);
            }

            Film.Shows("line 29\nline 30\ntop\nbottom", screen);
        }));
        Film.Shows("line 29\nline 30\ntop\nbottom", screen);
    }

    [Fact]
    public void Two_pictures_stand_below_each_other()
    {
        var screen = new MemoryScreen(40, 8);
        screen.Run(() =>
        {
            LiveArea first = UI.Live("first"), second = UI.Live("second");
            screen.Wait(0.1);
            Film.Shows("first\nsecond", screen);
            first.Show("first is done");
            first.Dispose();
            screen.Wait(0.1);
            Film.Shows("first is done\nsecond", screen);
            Assert.False(screen.CursorVisible);
            second.Dispose();
        });
        Film.Shows("first is done\nsecond", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void An_error_gives_the_terminal_back_and_leaves_the_last_picture()
    {
        var screen = new MemoryScreen(40, 8);
        void Work(LiveArea area)
        {
            area.Show("half done");
            screen.Wait(0.1);
            throw new InvalidOperationException("broken");
        }

        screen.Run(() => Assert.Throws<InvalidOperationException>(() => UI.Live(Work)));
        Film.Shows("half done", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void Work_without_an_end_throws_its_error_at_once()
    {
        var screen = new MemoryScreen(40, 8);
        int rounds = 0;
        bool thrown = false;
        screen.Run(() =>
        {
            try
            {
                // The compiler takes this for work that returns a task, because it never ends normally.
                _ = UI.Live(area =>
                {
                    while (true)
                    {
                        area.Show($"round {rounds}");
                        if (++rounds == 3) throw new InvalidOperationException("broken");
                    }
                });
            }
            catch (InvalidOperationException)
            {
                thrown = true;
            }
        });
        Assert.True(thrown);
        Film.Shows("round 2", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public async Task Async_work_can_be_awaited()
    {
        var screen = new MemoryScreen(40, 8);
        Task work = Task.CompletedTask;
        await screen.Run(() => work = UI.Live(async area =>
        {
            area.Show("one");
            await Task.Yield();
            area.Show("two");
        }));
        await work;
        Film.Shows("two", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void Nothing_stays_when_you_say_so()
    {
        var screen = new MemoryScreen(40, 8);
        screen.Run(() =>
        {
            UI.Live(area =>
            {
                area.LeaveNothing();
                area.Show("only for a moment");
                screen.Wait(0.1);
            });
            UI.Say("after");
        });
        Film.Shows("after", screen);
    }

    [Fact]
    public void A_pause_takes_the_picture_away()
    {
        var screen = new MemoryScreen(40, 8);
        screen.Run(() => UI.Live("picture", () =>
        {
            screen.Wait(0.1);
            using (UI.Live("other").Pause())
            {
                Film.Shows("", screen);
                Assert.True(screen.CursorVisible);
                UI.Say("from another program");
                Film.Shows("from another program", screen);
            }

            screen.Wait(0.1);
            Film.Shows("from another program\npicture\nother", screen);
        }));
    }

    /// <summary>There is no room for a note about the other rows. The picture was empty then.</summary>
    [Fact]
    public void A_very_low_window_shows_the_first_row()
    {
        var screen = new MemoryScreen(20, 2);
        screen.Run(() => UI.Live("one\ntwo\nthree", () =>
        {
            screen.Wait(0.2);
            Film.Shows("one", screen);
        }));
    }

    [Fact]
    public void A_picture_higher_than_the_window_is_cut_while_it_moves_and_whole_at_the_end()
    {
        var screen = new MemoryScreen(20, 5);
        string[] rows = [.. Enumerable.Range(1, 9).Select(i => $"row {i}")];
        screen.Run(() => UI.Live(string.Join("\n", rows), () =>
        {
            screen.Wait(0.2);
            Film.Shows("row 1\nrow 2\nrow 3\n… 6 more rows", screen);
        }));
        // The window scrolled: all nine rows were written, each one once.
        Film.Shows("row 6\nrow 7\nrow 8\nrow 9", screen);
        Assert.All(rows[4..], row => Assert.Equal(1, Film.Count(screen.Codes, row)));
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_picture_as_high_as_the_window_is_not_cut()
    {
        var screen = new MemoryScreen(20, 5);
        screen.Run(() => UI.Live("a\nb\nc\nd", () =>
        {
            screen.Wait(0.2);
            Film.Shows("a\nb\nc\nd", screen);
        }));
        Film.Shows("a\nb\nc\nd", screen);
    }

    [Theory]
    [InlineData(60, 24)]
    [InlineData(24, 60)]
    [InlineData(60, 11)]
    public void A_new_window_size_leaves_nothing_behind(int from, int to)
    {
        var screen = new MemoryScreen(from, 14);
        screen.Run(() =>
        {
            UI.Say("before");
            using LiveArea live = UI.Live(new Pane("content").Title("Pane"));
            screen.Wait(0.1);
            screen.Resize(to, 14);
            screen.Wait(0.2);
            Assert.Equal(1, Film.Count(screen.Text, "╭"));
            Assert.Equal(1, Film.Count(screen.Text, "╰"));
        });
        Assert.Equal(1, Film.Count(screen.Text, "before"));
        Assert.Equal(1, Film.Count(screen.Text, "content"));
    }

    [Fact]
    public void A_spinner_and_a_progress_inside_move_by_themselves()
    {
        var screen = new MemoryScreen(40, 8);
        var progress = new Progress(screen.Clock);
        progress.Add("Unpack");
        screen.Run(() => UI.Live(new Stack(new Spinner("Loading"), progress), () =>
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < 10; i++)
            {
                screen.Wait(0.1);
                seen.Add(screen.Text);
            }

            Assert.Equal(10, seen.Count);
        }));
    }

    [Fact]
    public void Many_threads_can_write_at_the_same_time()
    {
        var screen = new MemoryScreen(40, 400);
        screen.Run(() => UI.Live(area =>
        {
            Task[] threads = [.. Enumerable.Range(0, 8).Select(t => Task.Run(() =>
            {
                for (int i = 0; i < 40; i++)
                {
                    area.Show($"picture {t} {i}");
                    UI.Say($"line {t} {i}");
                }
            }))];
            while (!Task.WaitAll(threads, 1)) screen.Wait(0.05);
        }));
        string[] rows = screen.Text.Split('\n');
        Assert.Equal(321, rows.Length);
        Assert.StartsWith("picture ", rows[^1]);
        Assert.Equal(320, rows.Take(320).Where(r => r.StartsWith("line ", StringComparison.Ordinal)).Distinct().Count());
    }

    [Fact]
    public void A_pipe_gets_only_the_last_picture_and_no_codes()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => UI.Live(area =>
        {
            area.Show("one");
            UI.Say("between");
            area.Show("two");
        }));
        Film.Shows("between\ntwo", pipe);
        Assert.DoesNotContain('\x1b', pipe.Codes);
        Assert.DoesNotContain('\r', pipe.Codes.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void A_question_takes_the_place_of_the_picture()
    {
        var screen = new MemoryScreen(40, 10);
        screen.Run(() =>
        {
            using LiveStatus status = UI.Status("Working");
            screen.Wait(0.3);
            var keys = new TestInputReader();
            keys.SendText("yes");
            keys.SendEnter();
            string answer = new TextBox(keys).Label("Go on?").Ask();
            Assert.Equal("yes", answer);
            Assert.DoesNotContain("Working", screen.Text);
            screen.Wait(0.5);
            Assert.Contains("Working", screen.Text);
            Assert.Equal(1, Film.Count(screen.Text, "Go on?"));
            status.Ok("Finished");
        });
        Assert.EndsWith("✓ Finished  0.8 s", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public async Task The_clock_of_the_screen_rings_its_timers()
    {
        var screen = new MemoryScreen();
        Task delay = Task.Delay(TimeSpan.FromSeconds(2), screen.Clock);
        screen.Wait(1.9);
        Assert.False(delay.IsCompleted);
        screen.Wait(0.1);
        await delay.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 9, 0, 2, TimeSpan.Zero), screen.Clock.GetUtcNow());
    }
}
