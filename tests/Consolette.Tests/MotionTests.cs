using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>What moves by itself in a live picture moves in a window too, and stands still everywhere else.</summary>
public sealed class MotionTests
{
    /// <summary>The pictures of a window with this part: the first one, and one after each of these seconds. Nobody presses a key.</summary>
    private static List<Recording> Pictures(UiComponent part, params double[] seconds)
    {
        var seen = new List<Recording>();
        UI.Test(() => UI.FullScreen(() => part), keys =>
        {
            keys.Look(seen.Add);
            foreach (double time in seconds) keys.Wait(time).Look(seen.Add);
            keys.Type("q");
        }, 30, 4);
        return seen;
    }

    private static IEnumerable<string> Texts(UiComponent part, params double[] seconds) => Pictures(part, seconds).Select(picture => picture.Text.TrimEnd());

    /// <summary>How often a window draws this part in one second in which nobody does anything.</summary>
    private static int InASecond(Func<UiComponent> part)
    {
        int pictures = 0, before = 0, after = 0;
        UI.Test(() => UI.FullScreen(() =>
        {
            pictures++;
            return part();
        }), keys => keys.Look(_ => before = pictures).Wait(1).Look(_ => after = pictures).Type("q"), 30, 4);
        return after - before;
    }

    [Fact]
    public void A_spinner_turns() =>
        Assert.Equal(["⠋ Loading", "⠙ Loading", "⠦ Loading", "⠦ Loading"], Texts(new Spinner("Loading"), 0.1, 0.4, 0.8)); // ten pictures in 0.8 seconds

    [Fact]
    public void A_bar_without_an_end_goes_from_side_to_side() => Assert.Equal(
        ["Scan ██████░░░░░░░░░░░░░░░░░░░", "Scan ░░░░░░░██████░░░░░░░░░░░░", "Scan ░░░░░░░░░░░░░░░░░░░░░░███", "Scan ██████░░░░░░░░░░░░░░░░░░░"],
        Texts(new ProgressBar("Scan").NoEnd(), 0.4, 0.75, 0.45));

    [Fact]
    public void A_light_goes_over_a_skeleton()
    {
        List<Recording> pictures = Pictures(new Skeleton(2).InPane("Report"), 0.4, 0.4, 0.4);
        Assert.Equal(4, pictures.Select(picture => picture.ToAnsi()).Distinct().Count());
        Assert.Single(pictures.Select(picture => picture.Text).Distinct()); // only the colors are different
    }

    [Fact]
    public void A_picture_comes_only_when_something_has_moved()
    {
        Assert.Equal(12, InASecond(() => new Spinner("Loading"))); // made new for every picture, and still it turns
        Assert.Equal(1, InASecond(() => new Spinner("Loading").Style(SpinnerStyle.From("a", "b") with { Interval = 900 })));
        Assert.Equal(20, InASecond(() => new Skeleton(2)));
        Assert.Equal(0, InASecond(() => new ProgressBar("Copy", 40)));
        Assert.Equal(0, InASecond(() => "Nothing moves"));
    }

    [Fact]
    public void A_text_that_somebody_scrolls_stands_still()
    {
        var pager = new Pager(new Stack(new Spinner("Loading"), new ProgressBar("Scan").NoEnd(), new Skeleton(1)));
        Assert.Equal(0, InASecond(() => pager));
        Assert.Equal(0, InASecond(() => new Spinner("Loading").ToText()));
    }

    [Fact]
    public void For_a_screen_reader_nothing_moves()
    {
        bool before = UI.Plain;
        UI.Plain = true;
        try
        {
            Assert.Equal(0, InASecond(() => new Stack(new Spinner("Loading"), new ProgressBar("Scan").NoEnd(), new Skeleton(1))));
        }
        finally
        {
            UI.Plain = before;
        }
    }

    [Fact]
    public void After_Stop_a_spinner_stands_in_a_window_and_in_a_live_picture()
    {
        var spinner = new Spinner("Loading").ShowFrame(3);
        Assert.Equal(["⠋ Loading", "⠹ Loading"], Texts(spinner, 0.2));
        spinner.Stop();
        Assert.Equal(["⠹ Loading", "⠹ Loading"], Texts(spinner, 0.5));
        var screen = new MemoryScreen(30, 3);
        screen.Run(() => UI.Live(spinner, () =>
        {
            screen.Wait(0.3);
            Assert.Contains("⠹ Loading", screen.Text);
        }));
    }

    [Fact]
    public void A_spinner_with_its_own_speed_draws_the_window_at_this_speed()
    {
        var spinner = new Spinner("Loading").Style(SpinnerStyle.From("a", "b") with { Interval = 60_000 });
        UI.Test(() => UI.FullScreen(() => spinner), keys => keys.See("a Loading").Look(_ =>
        {
            spinner.Start(20);
            Assert.True(SpinWait.SpinUntil(() => spinner.CurrentFrame == "b", TimeSpan.FromSeconds(20)));
            spinner.Stop();
        }).Wait(0.02).Look(window => Assert.Equal(spinner.CurrentFrame + " Loading", window.Text.TrimEnd())).Type("q"), 30, 4);
    }

    [Fact]
    public void A_progress_shows_the_new_numbers_without_a_key()
    {
        var progress = new Progress();
        ProgressTask copy = progress.Add("Copy", 100);
        progress.Add("Scan");
        UI.Test(() => UI.FullScreen(() => progress.InPane("Work")), keys => keys.Look(window => Shows("""
            ╭─ Work ───────────────────────────────╮
            │ ⠋ Copy  ───────────    0%            │
            │ ⠋ Scan  ━━─────────        0:00      │
            ╰──────────────────────────────────────╯
            """, window)).Look(_ => Elsewhere(() => copy.Advance(50))).Wait(0.1).Look(window => Shows("""
            ╭─ Work ───────────────────────────────╮
            │ ⠙ Copy  ━━━━━──────   50%            │
            │ ⠙ Scan  ━━─────────        0:00      │
            ╰──────────────────────────────────────╯
            """, window)).Type("q"), 40, 4);
    }

    [Fact]
    public void A_progress_moves_only_while_something_runs()
    {
        var progress = new Progress();
        ProgressTask copy = progress.Add("Copy", 100);
        Assert.Equal(20, InASecond(() => progress));
        copy.Pause();
        Assert.Equal(0, InASecond(() => progress));
        copy.Done();
        Assert.Equal(0, InASecond(() => progress));
    }

    [Fact]
    public async Task Steps_that_run_are_seen_in_a_window()
    {
        var gate = new TaskCompletionSource();
        TaskList steps = new TaskList()
            .Add("Build", step => step.Text("12 projects"))
            .Add("Test", async _ => await gate.Task)
            .Group("Ship", ship => ship.Add("Pack", () => { }).Add("Upload", () => { }));
        await UI.Test(() => UI.FullScreen(async screen =>
        {
            screen.Show(steps.InPane("Deploy"));
            Task<bool> all = steps.RunAsync();
            await screen.ReadKeyAsync();
            Assert.True(await all);
            await screen.ReadKeyAsync();
        }), keys => keys.Look(_ => Until(steps.Steps[1], WorkState.Running)).Wait(3.1).Look(window =>
        {
            Assert.Matches("✓ Build .* 12 projects", window.Text);
            Assert.Matches("[⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏] Test .* 3 s", window.Text);
            Assert.Contains("  ○ Upload", window.Text);
            gate.SetResult();
            Until(steps.Steps[2], WorkState.Done);
        }).Wait(0.1).See("✓ Test").See("  ✓ Upload").Type("x").Type("x"), 50, 9);
    }

    [Fact]
    public void A_list_that_only_shows_how_something_went_turns_too()
    {
        TaskList steps = new TaskList().Add("Build", WorkState.Done, 4).Add("Test", WorkState.Running);
        Assert.Equal(["✓ Build  4.0 s\n⠋ Test", "✓ Build  4.0 s\n⠙ Test"], Texts(steps, 0.1));
        Assert.Equal(12, InASecond(() => steps));
        Assert.Equal(0, InASecond(() => new TaskList().Add("Build", WorkState.Done, 4).Add("Test", WorkState.Waiting)));
    }

    private static void Shows(string expected, Recording window) => Assert.Equal(expected, window.Text.TrimEnd());

    /// <summary>Does this on another thread and waits for its end.</summary>
    private static void Elsewhere(Action work) => Task.Run(work).GetAwaiter().GetResult();

    private static void Until(TaskStep step, WorkState state) => Assert.True(SpinWait.SpinUntil(() => step.State == state, TimeSpan.FromSeconds(20)));

    [Fact]
    public void A_picture_that_takes_long_leaves_time_for_the_keys()
    {
        int pictures = 0;
        UI.Test(() =>
        {
            var time = (MemoryOutput)UI.Output;
            UI.FullScreen(() =>
            {
                pictures++;
                time.Pass(TimeSpan.FromMilliseconds(100)); // so long takes a very large page, and every 80 there is something new
                return new Spinner("Loading");
            });
        }, keys => keys.Look(_ => pictures = 0).Wait(2).Type("q"), 30, 4);
        Assert.InRange(pictures, 10, 21); // and not a new one as soon as the last one is there
    }
}
