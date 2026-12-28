using Xunit;

namespace Consolette.Tests;

public sealed class ProgressListTests : IDisposable
{
    private readonly bool _tab = UI.TabProgress;

    public void Dispose() => UI.TabProgress = _tab;

    private static MemoryScreen Play(Action<MemoryScreen> work, int width = 50, int height = 12)
    {
        var screen = new MemoryScreen(width, height);
        screen.Run(() => work(screen));
        return screen;
    }

    [Fact]
    public void One_line_moves_and_stays()
    {
        MemoryScreen screen = Play(s => UI.Progress("Copy", 100, task =>
        {
            for (int i = 0; i < 5; i++)
            {
                s.Wait(1);
                task.Advance(10);
            }

            s.Wait(0.2); // the bar has glided to its place
            Film.Shows("⠴ Copy  ━━━━━━━━━━━━─────────────   50%  0:05 left", s);
            task.Advance(50);
        }));
        Film.Shows("✓ Copy  ━━━━━━━━━━━━━━━━━━━━━━━━━  100%  5.2 s", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void Several_tasks_with_every_state()
    {
        Play(s => UI.Progress(p =>
        {
            ProgressTask a = p.Add("Download", 100), b = p.Add("Unpack"), c = p.Add("Upload", 10), d = p.Add("Sign", 1), e = p.Add("Pack", 4), f = p.Add("Later", 5).Later();
            p.Add("Rest", 8).Value(2).Pause();
            s.Wait(1);
            a.Advance(25);
            b.Done();
            c.Fail("no room");
            d.Skip("no key");
            e.Warn("large").Done();
            s.Wait(0.2);
            Film.Shows("""
                ⠴ Download  ━━━━━━──────────────────   25%  0:03 left
                ✓ Unpack    ━━━━━━━━━━━━━━━━━━━━━━━━  100%  1.0 s
                ✗ Upload    no room
                – Sign      skipped: no key
                ! Pack      ━━━━━━━━━━━━━━━━━━━━━━━━  100%  1.0 s      large
                ○ Later     ────────────────────────        waiting
                ‖ Rest      ━━━━━━──────────────────   25%  paused
                """, s);
            Assert.Equal([WorkState.Running, WorkState.Done, WorkState.Failed, WorkState.Skipped, WorkState.Warning, WorkState.Waiting, WorkState.Paused],
                p.Tasks.Select(t => t.State));
            _ = f;
        }), width: 60);
    }

    [Fact]
    public void Parts_are_added_up()
    {
        Play(s => UI.Progress(p =>
        {
            ProgressTask copy = p.Add("Copy"), images = copy.Add("images", 30), texts = copy.Add("texts", 10);
            images.Advance(15);
            texts.Advance(5);
            Assert.Equal(20, copy.Progress);
            Assert.Equal(40, copy.Total);
            s.Wait(0.1);
            Assert.Contains("  images", s.Text);
            Assert.Equal(3, Film.Count(s.Text, "50%"));
            texts.Done();
            images.Done();
            Assert.Equal(WorkState.Done, copy.State);
        }));
    }

    [Fact]
    public void The_columns_can_be_chosen()
    {
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            p.Columns(c => c.Name().Bytes().Bar(ProgressBarStyles.Solid).Speed().Time().Text(t => $"<{t.Name.Length}>"));
            ProgressTask task = p.Add("a.zip", 10_000_000);
            for (int i = 0; i < 4; i++)
            {
                s.Wait(1);
                task.Advance(1_000_000);
            }

            s.Wait(0.1);
            Assert.StartsWith("a.zip   4.0 of 10 MB  ██", s.Text);
            Assert.EndsWith("0:04  <5>", s.Text);
            Assert.Contains(" MB/s", s.Text);
        }), width: 70);
        Assert.StartsWith("– a.zip   4.0 of 10 MB  ██", screen.Text);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(60)]
    [InlineData(40)]
    [InlineData(24)]
    [InlineData(12)]
    [InlineData(5)]
    [InlineData(1)]
    public void Every_width_has_one_row_for_a_task(int width)
    {
        Play(s => UI.Progress(p =>
        {
            p.Columns(c => c.Spinner().Name().Bar().Percent().Bytes().Speed().TimeLeft().Note()).Total();
            p.Add("a long name of a file 語語.zip", 5_000_000).Note("note");
            p.Add("b", 100).Fail("a reason that is much longer than the window can show in one row");
            for (int i = 0; i < 5; i++)
            {
                p.Tasks[0].Advance(500_000);
                s.Wait(0.5);
                Assert.Equal(3, s.Text.Split('\n').Length);
                Assert.All(s.Text.Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width));
            }
        }), width);
    }

    [Fact]
    public void The_bar_and_the_time_left_do_not_jump()
    {
        Play(s => UI.Progress("Copy", 1000, task =>
        {
            var random = new Random(4);
            var bars = new HashSet<int>();
            double before = double.NaN;
            for (int i = 0; i < 60; i++)
            {
                task.Advance(random.Next(5, 16)); // about 100 in a second, but never the same
                s.Wait(0.1);
                bars.Add(s.Text.Count(c => c is '━' or '─'));
                System.Text.RegularExpressions.Match time = System.Text.RegularExpressions.Regex.Match(s.Text, @"(\d+):(\d\d) left");
                if (!time.Success || i < 15) continue;
                double left = int.Parse(time.Groups[1].Value) * 60 + int.Parse(time.Groups[2].Value);
                if (!double.IsNaN(before)) Assert.True(Math.Abs(left - before) <= 1.01, $"from {before} to {left} seconds");
                before = left;
            }

            Assert.Single(bars);
            Assert.InRange(before, 2, 7);
        }));
    }

    [Fact]
    public void Work_in_large_pieces_has_a_calm_time_left()
    {
        Play(s => UI.Progress("Copy", 20, task =>
        {
            var seen = new List<string>();
            for (int i = 0; i < 20; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    s.Wait(0.5); // one piece in 2 seconds
                    if (s.Text.Contains("left")) seen.Add(s.Text.Split("  ")[^1]);
                }

                task.Advance();
            }

            // It counts down by one, second after second, and never up.
            string[] clock = [.. Enumerable.Range(0, 38).Select(i => $"0:{37 - i:00} left")];
            string[] shown = [.. seen.Distinct()];
            Assert.Equal(clock.Skip(1).Take(35), shown.SkipWhile(t => t != "0:36 left").Take(35));
        }));
    }

    [Fact]
    public void Too_many_tasks_show_the_important_ones()
    {
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            ProgressTask[] tasks = [.. Enumerable.Range(1, 20).Select(i => p.Add($"file {i:00}", 10).Later())];
            for (int i = 0; i < 9; i++) tasks[i].Done();
            tasks[2].Fail("broken");
            tasks[9].Start().Value(5);
            s.Wait(0.1);
            Assert.StartsWith("✗ file 03  broken\n", s.Text);
            Assert.Contains("file 10", s.Text);
            Assert.EndsWith("… 15 more: 7 waiting, 8 done", s.Text);
            Assert.Equal(6, s.Text.Split('\n').Length);
        }), height: 7);
        Assert.DoesNotContain("more", screen.Text); // at the end every task has its row
        Assert.Contains("file 20", screen.Text);
    }

    [Fact]
    public void Done_tasks_can_disappear_and_everything_can_disappear_at_the_end()
    {
        MemoryScreen screen = Play(s =>
        {
            UI.Progress(p =>
            {
                p.HideDone().LeaveNothing();
                p.Add("one", 1).Done();
                p.Add("two", 2);
                s.Wait(0.1);
                Assert.DoesNotContain("one", s.Text);
                Assert.Contains("two", s.Text);
            });
            UI.Say("after");
        });
        Film.Shows("after", screen);
    }

    [Fact]
    public void An_error_of_a_single_task_stands_in_its_line()
    {
        static void Work(ProgressTask task) => throw new IOException("disk full");
        MemoryScreen screen = Play(_ => Assert.Throws<IOException>(() => UI.Progress("Copy", 4, Work)));
        Film.Shows("✗ Copy  disk full", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void Tasks_that_did_not_end_are_stopped()
    {
        MemoryScreen screen = Play(_ => UI.Progress(p =>
        {
            p.Add("Copy", 4).Advance();
            p.Add("Look");
        }));
        Assert.Contains("– Copy", screen.Text);
        Assert.Contains("stopped", screen.Text);
        Assert.Contains("✓ Look", screen.Text);
    }

    [Fact]
    public async Task Async_work_returns_its_result_and_can_be_cancelled()
    {
        var screen = new MemoryScreen(50, 8);
        Task<int>? good = null;
        Task? bad = null;
        using var stop = new CancellationTokenSource();
        screen.Run(() =>
        {
            good = UI.Progress(async p =>
            {
                ProgressTask task = p.Add("Copy", 2);
                await Task.Yield();
                task.Done();
                return 42;
            });
        });
        Assert.Equal(42, await good!);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => screen.Run(() => bad = UI.Progress(async (p, token) =>
        {
            p.Add("Wait", 2);
            stop.Cancel();
            await Task.Delay(Timeout.Infinite, token);
        }, stop.Token)));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => bad!);
        Assert.Contains("✓ Copy", screen.Text);
        Assert.Contains("– Wait", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void Many_threads_can_advance_the_same_task()
    {
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            ProgressTask task = p.Add("Copy", 8000);
            Task[] threads = [.. Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
            {
                for (int i = 0; i < 1000; i++) task.Advance();
            }))];
            while (!Task.WaitAll(threads, 1)) s.Wait(0.05);
            Assert.Equal(8000, task.Progress);
            Assert.Equal(WorkState.Done, task.State);
        }));
        Assert.StartsWith("✓ Copy", screen.Text);
    }

    [Fact]
    public void Track_counts_the_items_of_a_list()
    {
        MemoryScreen screen = Play(s =>
        {
            int[] seen = [.. UI.Track("Copy", new[] { 1, 2, 3 }).Select(i =>
            {
                s.Wait(0.5);
                return i;
            })];
            Assert.Equal([1, 2, 3], seen);
        });
        Film.Shows("✓ Copy  ━━━━━━━━━━━━━━━━━━━━━━━  3 of 3  1.5 s", screen);
    }

    [Fact]
    public void Track_ends_also_when_the_loop_ends_early()
    {
        MemoryScreen screen = Play(_ =>
        {
            foreach (int i in UI.Track("Look", Enumerable.Range(0, 10)))
            {
                if (i == 4) break;
            }
        });
        Assert.Contains("– Look", screen.Text);
        Assert.Contains("4 of 10", screen.Text);
        Film.IsGivenBack(screen);
    }

    private static async IAsyncEnumerable<int> Numbers()
    {
        for (int i = 0; i < 3; i++)
        {
            await Task.Yield();
            yield return i;
        }
    }

    [Fact]
    public async Task Track_counts_items_that_come_later()
    {
        var pipe = MemoryScreen.Pipe();
        Task work = Task.CompletedTask;
        await pipe.Run(() => work = Count());
        await work;
        Film.Shows("▸ Import\n✓ Import: 3 in 0 ms", pipe);

        static async Task Count()
        {
            int sum = 0;
            await foreach (int number in UI.Track("Import", Numbers())) sum += number;
            Assert.Equal(3, sum);
        }
    }

    [Fact]
    public void A_stream_counts_what_is_read()
    {
        MemoryScreen screen = Play(s =>
        {
            using Stream stream = new MemoryStream(new byte[2_000_000]).TrackRead("Download");
            var part = new byte[500_000];
            int all = 0;
            for (int read; (read = stream.Read(part)) > 0; all += read) s.Wait(0.5);
            Assert.Equal(2_000_000, all);
        }, width: 80);
        Assert.StartsWith("✓ Download", screen.Text);
        Assert.EndsWith("100%         2 MB   1.3 MB/s  1.5 s", screen.Text);
    }

    [Fact]
    public void A_pipe_gets_short_lines_without_codes()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => UI.Progress(p =>
        {
            p.Columns(c => c.Name().Bar().Bytes());
            ProgressTask a = p.Add("Download", 10_000_000), b = p.Add("Upload", 5);
            for (int i = 0; i < 50; i++)
            {
                pipe.Wait(0.1);
                a.Advance(200_000);
            }

            b.Fail("no answer");
            p.Add("Sign").Skip("no key");
            p.Add("Clean up", 5).Later().Start();
            pipe.Wait(1);
        }));
        Film.Shows("""
            ▸ Download
            ▸ Upload
            ▸ Download: 22%, 2.2 of 10 MB, 0:04 left
            ▸ Download: 42%, 4.2 of 10 MB, 0:03 left
            ▸ Download: 62%, 6.2 of 10 MB, 0:02 left
            ▸ Download: 82%, 8.2 of 10 MB, 0:01 left
            ✓ Download: 10 MB in 5.0 s
            ✗ Upload: no answer in 5.0 s
            – Sign: skipped, no key
            ▸ Clean up
            – Clean up: stopped at 0% in 1.0 s
            """, pipe);
        Assert.DoesNotContain('\x1b', pipe.Codes);
    }

    [Fact]
    public void The_tab_shows_the_progress_and_is_cleaned_up()
    {
        UI.TabProgress = true;
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            ProgressTask a = p.Add("a", 10);
            a.Advance(4);
            s.Wait(0.1);
            Assert.Equal("1;40", s.TabProgress);
            a.Fail("broken");
            s.Wait(0.1);
            Assert.Equal("2;40", s.TabProgress);
        }));
        Film.IsGivenBack(screen);

        UI.TabProgress = false;
        screen = Play(s => UI.Progress("a", 10, _ => s.Wait(0.1)));
        Assert.DoesNotContain("\x1b]9;4", screen.Codes);
    }

    [Fact]
    public void It_is_a_component_too()
    {
        var progress = new Progress(new MemoryScreen().Clock).Style(ProgressBarStyles.Ascii);
        progress.Add("Copy", 4).Advance();
        progress.Add("Pack", 4).Done();
        Assert.All(Shown.Text(progress), c => Assert.True(c is < (char)128));
        Assert.Contains("25%", Shown.Text(progress.InPane("Work")));
    }

    [Fact]
    public void Work_that_goes_on_does_not_count_the_old_part_as_speed()
    {
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            ProgressTask task = p.Columns(c => c.Name().Bar().Speed("files").TimeLeft()).Add("Copy", 1000).Value(900);
            for (int i = 0; i < 5; i++)
            {
                s.Wait(1);
                task.Advance(10);
            }

            s.Wait(0.05);
            Assert.Contains("10 files/s  0:05 left", s.Text);
            task.Advance(50);
        }), 60);
        Assert.Contains("19.8 files/s", screen.Text); // 100 files in 5.05 seconds, not 1000
    }

    [Fact]
    public void A_later_value_is_work_of_this_run()
    {
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            ProgressTask task = p.Columns(c => c.Name().Bar().Speed()).Add("Copy", 100);
            s.Wait(2);
            task.Value(100);
        }));
        Assert.Contains("50 /s", screen.Text);
    }

    [Theory]
    [InlineData(0.5, "2 files/s")]
    [InlineData(2, "30 files/min")]
    [InlineData(300, "12 files/h")]
    public void Slow_work_has_a_speed_too(double seconds, string expected)
    {
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            ProgressTask task = p.Columns(c => c.Name().Bar().Speed("files")).Add("Copy", 3);
            for (int i = 0; i < 3; i++)
            {
                s.Wait(seconds);
                task.Advance();
            }
        }));
        Assert.EndsWith(expected, screen.Text);
    }

    [Fact]
    public void More_than_there_is_to_do_is_shown_as_it_is()
    {
        Progress progress = new Progress().Columns(c => c.Name().Bar().Percent().Count("files"));
        progress.Add("Copy", 10).Advance(12).Done();
        Assert.Contains("100%  12 of 10 files", progress.ToText(60));
        string attention = UI.Line().Warning("12 of").ToAnsi(10).TrimEnd('\n', '\r');
        Assert.Contains(attention[..attention.IndexOf('1', StringComparison.Ordinal)], progress.ToAnsi(60)[^60..]);
    }

    [Fact]
    public void Decimals_do_not_look_like_too_much()
    {
        ProgressTask task = new Progress().Add("Copy", 1);
        for (int i = 0; i < 10; i++) task.Advance(0.1);
        Assert.False(task.Now().IsTooMuch);
        task.Complete();
        Assert.Equal(WorkState.Done, task.State);
    }

    [Fact]
    public void A_total_that_grows_is_not_done_in_between()
    {
        ProgressTask? task = null;
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            task = p.Add("Scan");
            for (int folder = 1; folder <= 3; folder++)
            {
                task.AddMax(2);
                s.Wait(0.5);
                task.Advance(2);
                s.Wait(0.5);
                Assert.Equal(WorkState.Running, task.State);
            }
        }));
        Assert.Equal(WorkState.Done, task!.State);
        Assert.Contains("✓ Scan", screen.Text);
        Assert.Contains("3.0 s", screen.Text);
    }

    [Fact]
    public void Lines_in_a_name_or_a_note_stay_in_one_row()
    {
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            p.Add("Copy\r\nall").Note("first\nsecond\n\n");
            s.Wait(0.1);
            Assert.Equal(1, Film.Count(s.Text, "\n") + 1);
            Assert.Contains("Copy all", s.Text);
            Assert.Contains("second", s.Text);
        }));
        Assert.DoesNotContain("first", screen.Text);
    }

    [Fact]
    public void An_ascii_theme_still_shows_how_far_it_is()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs());
        Play(s => UI.Progress(p =>
        {
            p.Add("Copy", 4).Advance();
            var seen = new HashSet<string>();
            for (int i = 0; i < 4; i++)
            {
                s.Wait(0.1);
                seen.Add(s.Text);
                Assert.All(s.Text, c => Assert.True(c < 128));
            }

            Assert.True(seen.Count > 1, "the spinner does not move");
            Assert.Matches(@"\[=+>-+\] +25%", s.Text);
        }));
    }
}
