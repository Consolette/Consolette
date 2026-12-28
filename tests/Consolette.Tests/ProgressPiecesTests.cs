using Xunit;

namespace Consolette.Tests;

/// <summary>Gliding bars, pieces that failed, keys, lines of the work and loops in loops.</summary>
public sealed class ProgressPiecesTests
{
    private static MemoryScreen Play(Action<MemoryScreen, Progress> work, int width = 50, int height = 12)
    {
        var screen = new MemoryScreen(width, height);
        screen.Run(() => UI.Progress(p => work(screen, p)));
        Film.IsGivenBack(screen);
        return screen;
    }

    private static int Full(string text) => Film.Count(text, "━");

    [Fact]
    public void The_bar_glides_and_the_number_is_exact()
    {
        MemoryScreen screen = Play((s, p) =>
        {
            ProgressTask task = p.Columns(c => c.Bar().Percent()).Add("Copy", 100);
            s.Wait(0.1);
            task.Advance(50);
            var lengths = new List<int>();
            for (int i = 0; i < 5; i++)
            {
                s.Wait(0.05);
                Assert.EndsWith(" 50%", s.Text);
                lengths.Add(Full(s.Text));
            }

            Assert.Equal(lengths.Order(), lengths);
            Assert.InRange(lengths[0], 5, 15);
            Assert.Equal([22, 22], lengths[3..]);
            task.Advance(50);
        });
        Assert.Equal(42, Full(screen.Text)); // full at once, beside the sign of the end
    }

    [Fact]
    public void Gliding_can_be_switched_off()
    {
        Play((s, p) =>
        {
            ProgressTask task = p.Style(ProgressBarStyles.Line with { Glides = false }).Columns(c => c.Bar().Percent()).Add("Copy", 100);
            s.Wait(0.1);
            task.Advance(50);
            s.Wait(0.05);
            Assert.Equal(22, Full(s.Text));
        });
    }

    [Fact]
    public void Failed_and_skipped_pieces_are_counted()
    {
        MemoryScreen screen = Play((s, p) =>
        {
            ProgressTask task = p.Add("Test", 100);
            task.Advance(40).Advance(3, Tone.Error).Advance(1, Tone.Muted);
            s.Wait(0.1);
            Assert.Contains("44%", s.Text);
            Assert.EndsWith("3 failed, 1 skipped", s.Text);
            task.Advance(56);
        }, 60);
        Assert.StartsWith("! Test", screen.Text);
        Assert.EndsWith("96 of 100, 3 failed, 1 skipped", screen.Text);
    }

    [Fact]
    public void With_a_column_for_the_count_it_is_not_said_twice()
    {
        MemoryScreen screen = Play((_, p) => p.Columns(c => c.Name().Bar().Count()).Add("Test", 10).Advance(8).Advance(2, Tone.Error), 60);
        Assert.EndsWith("10 of 10  2 failed", screen.Text);
    }

    [Theory]
    [InlineData(80, "70 of 100, 10 failed, 20 skipped")]
    [InlineData(50, "10 failed, 20 skipped")]
    [InlineData(30, "10 failed")]
    [InlineData(12, "100%")]
    public void The_sum_gets_shorter_with_the_window(int width, string end)
    {
        MemoryScreen screen = Play((_, p) => p.Add("Import", 100).Advance(70).Advance(20, Tone.Muted).Advance(10, Tone.Error), width);
        Assert.StartsWith("! Im", screen.Text);
        Assert.EndsWith(end, screen.Text);
    }

    [Fact]
    public void Pieces_have_signs_without_colors()
    {
        var progress = new Progress();
        progress.Add("Test", 100).Advance(50).Advance(1, Tone.Muted).Advance(1, Tone.Error);
        Assert.Contains("━~×─", progress.ToText(60));
        Assert.DoesNotContain("×", progress.ToAnsi(60));
    }

    [Fact]
    public void A_pipe_gets_the_sum()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => UI.Progress(p => p.Add("Test", 100).Advance(97).Advance(3, Tone.Error)));
        Film.Shows("▸ Test\n! Test: 97 of 100, 3 failed in 0 ms", pipe);
    }

    [Fact]
    public void Lines_stand_below_the_task_and_stay_only_after_an_error()
    {
        MemoryScreen screen = Play((s, p) =>
        {
            ProgressTask good = p.Add("Good", 2), bad = p.Add("Bad", 2);
            for (int i = 1; i <= 7; i++) bad.Log($"line {i}");
            good.Log("fine");
            s.Wait(0.1);
            Assert.Contains("\n  fine\n", s.Text);
            Assert.DoesNotContain("line 2", s.Text);
            Assert.EndsWith("\n  line 3\n  line 4\n  line 5\n  line 6\n  line 7", s.Text);
            good.Done();
            bad.Fail("no");
        });
        Assert.DoesNotContain("fine", screen.Text);
        Assert.EndsWith("Bad   no\n  line 1\n  line 2\n  line 3\n  line 4\n  line 5\n  line 6\n  line 7", screen.Text);
    }

    [Fact]
    public void Lines_never_make_the_picture_higher_than_the_window()
    {
        Play((s, p) =>
        {
            for (int i = 0; i < 3; i++) p.Add($"Task {i}", 2).Log("a").Log("b").Log("c");
            s.Wait(0.1);
            Assert.InRange(s.Text.Split('\n').Length, 3, 5);
            for (int i = 0; i < 3; i++) Assert.Contains($"Task {i}", s.Text);
        }, height: 6);
    }

    [Fact]
    public void Keys_do_something_and_are_shown()
    {
        MemoryScreen screen = Play((s, p) =>
        {
            ProgressTask task = p.Add("Copy", 10);
            bool stopped = false;
            p.On("p", "pause", () => task.Pause()).On("s", "stop", async () =>
            {
                await Task.Yield();
                stopped = true;
            }).On("x", "break", () => throw new IOException("no"));
            s.Wait(0.1);
            Assert.EndsWith("\np pause   s stop   x break", s.Text);
            s.Type("p");
            Assert.Equal(WorkState.Paused, task.State);
            s.Type("qs");
            Assert.True(stopped);
            s.Type("x"); // an error does not stop the other work
            s.Wait(0.1);
            Assert.StartsWith("break: no\n", s.Text);
        });
        Assert.DoesNotContain("pause ", screen.Text);
        screen.Type("p"); // nobody listens any more
    }

    [Fact]
    public void A_pipe_has_no_keys()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => UI.Progress(p => p.On("p", "pause", () => { }).Add("Copy", 1).Advance()));
        Assert.DoesNotContain("pause", pipe.Text);
    }

    [Fact]
    public void A_loop_in_a_loop_leaves_no_line()
    {
        var screen = new MemoryScreen(60, 10);
        screen.Run(() =>
        {
            foreach (string album in UI.Track("Albums", ["Blue", "Red"]))
            {
                foreach (int song in UI.Track(album, [1, 2, 3]))
                {
                    screen.Wait(0.25);
                    string[] rows = screen.Text.Split('\n');
                    Assert.Equal(2, rows.Length);
                    Assert.Contains("Albums", rows[0]);
                    Assert.Contains($"   {album}", rows[1]);
                    Assert.Contains($"{song - 1} of 3", rows[1]);
                }

                screen.Wait(0.1);
                Assert.DoesNotContain(album, screen.Text);
            }

            foreach (int _ in UI.Track("Alone", [1])) { }
        });
        Assert.Equal(2, screen.Text.Split('\n').Length);
        Assert.StartsWith("✓ Albums", screen.Text);
        Assert.Contains("\n✓ Alone", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public async Task Loops_with_await_stand_inside_each_other_too()
    {
        var screen = new MemoryScreen(60, 10);
        await screen.Run(async () =>
        {
            await foreach (int album in UI.Track("Albums", Later(2), 2))
            {
                await foreach (int song in UI.Track($"Album {album}", Later(3), 3))
                {
                    await Task.Yield();
                    screen.Wait(0.1);
                    Assert.Equal(2, screen.Text.Split('\n').Length);
                }
            }
        });
        Assert.StartsWith("✓ Albums", screen.Text);
        Assert.DoesNotContain("\n", screen.Text);
    }

    [Fact]
    public void A_loop_in_a_loop_of_the_same_progress()
    {
        MemoryScreen screen = Play((s, p) =>
        {
            foreach (int outer in p.Track("Outer", [1, 2]))
            {
                foreach (int _ in p.Track($"Inner {outer}", [1, 2])) s.Wait(0.1);
            }

            Assert.Single(p.Tasks);
        });
        Assert.DoesNotContain("Inner", screen.Text);
    }

    [Fact]
    public void A_loop_in_a_loop_says_nothing_in_a_pipe()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() =>
        {
            foreach (int album in UI.Track("Albums", [1, 2]))
            {
                foreach (int _ in UI.Track("Songs", [1, 2])) { }
            }
        });
        Film.Shows("▸ Albums\n✓ Albums: 2 of 2 in 0 ms", pipe);
    }

    private static async IAsyncEnumerable<int> Later(int count)
    {
        for (int i = 0; i < count; i++)
        {
            await Task.Yield();
            yield return i;
        }
    }
}
