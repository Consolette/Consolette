using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>What the stage below every moving picture promises: frames, ends, text above, questions.</summary>
public sealed class LiveStageTests
{
    [Fact]
    public void Frames_are_drawn_until_the_end()
    {
        var screen = new MemoryScreen(80, 24);
        int frames = 0;
        screen.Run(() =>
        {
            using LiveArea live = UI.Live(new Drawn(() => $"Frame {++frames}"));
            screen.Wait(0.5);
            Assert.True(frames >= 10, $"{frames} frames in half a second");
            live.Dispose();
            int last = frames;
            screen.Wait(0.5);
            Assert.Equal(last, frames);
        });
        Film.Shows($"Frame {frames}", screen);
    }

    [Fact]
    public void The_last_state_is_drawn_also_when_it_ends_right_after_the_start()
    {
        for (int i = 0; i < 50; i++)
        {
            var screen = new MemoryScreen(20, 4);
            string state = "first";
            screen.Run(() =>
            {
                using LiveArea live = UI.Live(new Drawn(() => state));
                state = "done";
            });
            Film.Shows("done", screen);
            Film.IsGivenBack(screen);
        }
    }

    [Fact]
    public void A_picture_that_comes_too_late_does_not_hide_the_cursor_again()
    {
        var screen = new MemoryScreen(20, 4);
        using var drawing = new ManualResetEventSlim();
        using var goOn = new ManualResetEventSlim();
        bool slow = false;
        screen.Run(() =>
        {
            using LiveArea live = UI.Live(new Drawn(() =>
            {
                if (!slow) return "one";
                drawing.Set();
                goOn.Wait();
                return "two";
            }));
            screen.Wait(0.2);
            Assert.False(screen.CursorVisible);
            slow = true;
            var late = new Thread(screen.Stage!.Tick);
            late.Start();
            drawing.Wait();
            screen.Stage.Rescue(); // the program ends while another thread makes a picture
            Assert.True(screen.CursorVisible);
            goOn.Set();
            late.Join();
            Assert.True(screen.CursorVisible);
            Assert.Equal("one", screen.Text.TrimEnd());
            slow = false;
        });
    }

    /// <summary>zsh says "go on" to every program that Ctrl+C has reached. On a busy computer the last picture can be old by then.</summary>
    [Fact]
    public void The_end_of_the_work_takes_the_place_of_the_picture_after_ctrl_c()
    {
        var screen = new MemoryScreen(40, 4);
        screen.Run(() =>
        {
            using LiveStatus status = UI.Status("Deploy");
            screen.Wait(0.2);
            screen.Stage!.Rescue();
            screen.Stage.Continue(stopped: false);
            status.Error("Deploy");
        });
        Assert.StartsWith("✗ Deploy", screen.Text);
        Assert.Single(screen.Text.TrimEnd().Split('\n'));
    }

    /// <summary>Both signals come at the same time, and each one is handled in a thread of its own.</summary>
    [Fact]
    public void Ctrl_c_can_be_slower_than_the_go_on_of_the_shell()
    {
        var screen = new MemoryScreen(40, 4);
        screen.Run(() =>
        {
            using LiveStatus status = UI.Status("Deploy");
            screen.Wait(0.2);
            screen.Stage!.Continue(stopped: false);
            screen.Wait(0.2); // no new picture until now
            screen.Stage.Rescue();
            status.Error("Deploy");
        });
        Assert.StartsWith("✗ Deploy", screen.Text);
        Assert.Single(screen.Text.TrimEnd().Split('\n'));
    }

    /// <summary>zsh says "go on" to the last program of a pipe when another one has ended, and then the work is over too.</summary>
    [Fact]
    public void The_end_of_the_work_can_come_with_the_go_on_of_the_shell()
    {
        var screen = new MemoryScreen(40, 4);
        screen.Run(() =>
        {
            using LiveStatus status = UI.Status("Deploy");
            screen.Wait(0.2);
            screen.Stage!.Continue(stopped: false);
            status.Ok("Deploy");
            UI.Say("next");
        });
        Assert.Matches("^✓ Deploy[^\n]*\nnext$", screen.Text.TrimEnd());
    }

    /// <summary>Somebody has stopped the program by force. The text of the shell stands below the old picture now, and it stays.</summary>
    [Fact]
    public void After_a_stop_by_force_the_picture_goes_on_below_the_text_of_the_shell()
    {
        var screen = new MemoryScreen(40, 8);
        screen.Run(() =>
        {
            using LiveStatus status = UI.Status("Deploy");
            screen.Wait(0.2);
            UI.Output.WriteRaw("suspended\r\n$ fg\r\n"u8);
            string shown = screen.Text;
            screen.Stage!.Continue(stopped: false);
            screen.Wait(0.2);
            Assert.Equal(shown, screen.Text);
            screen.Wait(0.3);
            Assert.Matches("^. Deploy\nsuspended\n\\$ fg\n. Deploy$", screen.Text.TrimEnd());
            status.Ok("Deploy");
        });
        Assert.Matches("^. Deploy\nsuspended\n\\$ fg\n✓ Deploy[^\n]*$", screen.Text.TrimEnd());
    }

    [Fact]
    public void It_can_be_ended_twice()
    {
        var screen = new MemoryScreen(20, 4);
        screen.Run(() =>
        {
            LiveArea live = UI.Live("once");
            live.Dispose();
            live.Dispose();
        });
        Film.Shows("once", screen);
    }

    [Fact]
    public void Nothing_can_be_missing()
    {
        Assert.Throws<ArgumentNullException>(() => UI.Live((UiComponent)null!));
        Assert.Throws<ArgumentNullException>(() => UI.Live((Action<LiveArea>)null!));
        Assert.Throws<ArgumentNullException>(() => UI.Live("text", (Action)null!));
        new MemoryScreen().Run(() =>
        {
            using LiveArea live = UI.Live("text");
            Assert.Throws<ArgumentNullException>(() => live.Show(null!));
            Assert.Throws<ArgumentNullException>(() => live.Say((UiComponent)null!));
        });
    }

    [Fact]
    public void Lines_above_stay_in_their_order_from_the_first_moment()
    {
        var screen = new MemoryScreen(20, 8);
        screen.Run(() =>
        {
            using LiveArea live = UI.Live("picture");
            live.Say("Line 1"); // before the first frame
            live.Say("Line 2");
            screen.Wait(0.1);
            Film.Shows("Line 1\nLine 2\npicture", screen);
            live.Say(new Stack("Line 3", "Line 4"));
        });
        Film.Shows("Line 1\nLine 2\nLine 3\nLine 4\npicture", screen);
    }

    // ------------------------------------------------------------------ questions

    [Fact]
    public void Text_of_another_thread_goes_above_an_open_question()
    {
        var screen = new MemoryScreen(40, 10);
        screen.Run(() =>
        {
            var keys = new TestInputReader();
            keys.SendText("Ann");
            keys.SendEnter();
            string name = new TextBox(new Interrupted(keys, 2, () => UI.Say("a message"))).Label("Name").Ask();
            Assert.Equal("Ann", name);
        });
        Assert.StartsWith("a message\n", screen.Text);
        Assert.Equal(1, Film.Count(screen.Text, "Name"));
        Assert.EndsWith("Ann", screen.Text.TrimEnd());
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_picture_that_ends_while_a_question_is_open_goes_above_it()
    {
        var screen = new MemoryScreen(40, 10);
        screen.Run(() =>
        {
            LiveStatus status = UI.Status("Working");
            screen.Wait(0.3);
            var keys = new TestInputReader();
            keys.SendText("yes");
            keys.SendEnter();
            Assert.Equal("yes", new TextBox(new Interrupted(keys, 1, () => status.Ok("Finished"))).Label("Go on?").Ask());
        });
        Assert.StartsWith("✓ Finished", screen.Text);
        Assert.Equal(1, Film.Count(screen.Text, "Go on?"));
        Assert.DoesNotContain("Working", screen.Text);
        Film.IsGivenBack(screen);
    }

    /// <summary>Its text is asked for every picture.</summary>
    private sealed class Drawn(Func<string> text) : UiComponent
    {
        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        {
            buffer.WriteText(x, y, text(), UiStyle.Plain);
            return 1;
        }

        public override (int Width, int Height) Measure(int availableWidth) => (availableWidth, 1);
    }

    /// <summary>Keys, and something that happens before one of them.</summary>
    private sealed class Interrupted(IInputReader keys, int before, Action happens) : IInputReader
    {
        private int _read;

        public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
        {
            if (_read++ == before)
            {
                var other = new Thread(() => happens());
                other.Start();
                other.Join();
            }

            return keys.TryReadKey(out key, cancellationToken);
        }
    }
}
