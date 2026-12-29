using Xunit;

namespace Consolette.Tests;

/// <summary>Icons of the user for spinners and for the end of the work: signs, emoji and words, at every place where a spinner is.</summary>
public sealed class OwnIconTests
{
    private static readonly string[] Circle = ["◐", "◓", "◑", "◒"];

    private static MemoryScreen Play(Action<MemoryScreen> work, int width = 50, int height = 12) => Play(work, new MemoryScreen(width, height));

    private static MemoryScreen Play(Action<MemoryScreen> work, MemoryScreen screen)
    {
        screen.Run(() => work(screen));
        return screen;
    }

    /// <summary>What stands there now. The first picture comes a moment after the start.</summary>
    private static void Shows(string expected, MemoryScreen screen)
    {
        screen.Wait(0.05);
        Film.Shows(expected, screen);
    }

    // ------------------------------------------------------------------ one line at every place

    [Fact]
    public void A_status_takes_the_icons_directly()
    {
        MemoryScreen screen = Play(s => UI.Status("Loading", status =>
        {
            status.Spinner("◐", "◓", "◑", "◒");
            Shows("◐ Loading", s);
            s.Wait(0.1);
            Shows("◓ Loading", s);
            s.Wait(0.25);
            Shows("◒ Loading", s);
        }));
        Film.Shows("✓ Loading  0.5 s", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_progress_and_its_column_take_the_icons_directly()
    {
        void Work(MemoryScreen s, Action<Progress> look) => UI.Progress(p =>
        {
            look(p);
            ProgressTask copy = p.Add("Copy", 4).Advance(1);
            s.Wait(0.15);
            Film.Shows("◓ Copy   25%", s);
            copy.Done();
        });
        Play(s => Work(s, p => p.Spinner("◐", "◓", "◑", "◒").Columns(c => c.Spinner().Name().Percent())));
        Play(s => Work(s, p => p.Columns(c => c.Spinner("◐", "◓", "◑", "◒").Name().Percent())));
        Play(s => Work(s, p => p.Columns(c => c.Spinner(Circle).Name().Percent()))); // a list that is there already
    }

    [Fact]
    public void A_column_without_icons_still_has_the_usual_spinner() =>
        Play(s => UI.Progress(p =>
        {
            p.Columns(c => c.Spinner().Name()).Add("Copy", 4);
            Shows("⠋ Copy", s);
        }));

    [Theory]
    [InlineData("Marks"), InlineData("Timeline"), InlineData("Pills")] // the last two have a sign or a word and no spinner
    public void A_task_list_takes_the_icons_directly(string look)
    {
        var style = (TaskListStyle)typeof(TaskListStyles).GetProperty(look)!.GetValue(null)!;
        Play(s => new TaskList().Style(style).Spinner("◐", "◓", "◑", "◒").Add("Build", () =>
        {
            s.Wait(0.15);
            Assert.StartsWith("◓", s.Text);
            s.Wait(0.15);
            Assert.StartsWith("◑", s.Text);
        }).Run());
    }

    [Fact]
    public void A_task_list_takes_a_ready_made_spinner_too() =>
        Play(s => new TaskList().Spinner(SpinnerStyles.Moon).Add("Build", () => Shows("🌑 Build", s)).Run());

    [Fact]
    public void A_spinner_takes_the_icons_directly()
    {
        Spinner spinner = new Spinner("Loading").Style("<", "^", ">", "v");
        Assert.Equal(4, spinner.FrameCount);
        Shown.Is("< Loading", spinner);
        Shown.Is("^ Loading", spinner.ShowFrame(1));
        Shown.Is("a Loading", new Spinner(["x", "y"]).Label("Loading").Style("a", "b"));
        Shown.Is("x", new Spinner(["x", "y"]).Style(SpinnerStyles.Moon)); // as before, a look changes only the color there
    }

    // ------------------------------------------------------------------ the speed

    [Fact]
    public void The_speed_fits_to_the_icons_and_can_be_changed()
    {
        Assert.Equal(150, SpinnerStyle.From(Circle).Interval);
        Assert.Equal(200, SpinnerStyle.From("+", "-").Interval);
        Assert.Equal(80, SpinnerStyle.From([.. Enumerable.Repeat("x", 100)]).Interval);
        Assert.Equal(600, SpinnerStyle.From("Reading", "Thinking").Interval); // a word has to be read
        Assert.Equal(600, SpinnerStyle.From("Čitam", "Mislim").Interval);
        Play(s => UI.Status("Loading", status =>
        {
            status.Spinner(SpinnerStyle.From("a", "b") with { Interval = 1000 });
            s.Wait(0.9);
            Film.Shows("a Loading", s);
            s.Wait(0.2);
            Film.Shows("b Loading", s);
        }));
    }

    // ------------------------------------------------------------------ nothing jumps

    [Fact]
    public void Icons_of_different_widths_do_not_move_the_text()
    {
        var seen = new List<string>();
        Play(s => UI.Status("Text", status =>
        {
            status.Spinner(".", "🚀", "●語●", "");
            s.Wait(0.05);
            for (int i = 0; i < 4; i++, s.Wait(0.15)) seen.Add(s.Text.TrimEnd());
        }));
        Assert.Equal([".    Text", "🚀   Text", "●語● Text", "     Text"], seen);

        Spinner spinner = new Spinner("Text").Style(".", "🚀", "●語●", "");
        Assert.Equal(seen, Enumerable.Range(0, 4).Select(i => Shown.Text(spinner.ShowFrame(i))));
    }

    [Fact]
    public void The_text_stays_in_its_column_when_the_work_ends()
    {
        // An emoji is two columns wide, the check mark one.
        MemoryScreen screen = Play(s => UI.Status("Loading", status =>
        {
            status.Spinner("🌍", "🌎", "🌏");
            Shows("🌍 Loading", s);
        }));
        Film.Shows("✓  Loading  50 ms", screen);

        // The other way round, and signs of different widths at the end.
        screen = Play(s =>
        {
            using LiveStatus status = UI.Status("One").Signs("🎉", "!!", "x").ShowTime(false);
            Shows("⠋  One", s);
            status.Ok();
            status.Text("Two").Warn();
            status.Text("Three").Error();
        });
        Film.Shows("🎉 One\n!! Two\nx  Three", screen);
    }

    [Fact]
    public void A_word_leaves_no_gap_behind()
    {
        MemoryScreen screen = Play(s => UI.Status("the book", status =>
        {
            status.Spinner("Reading", "Thinking");
            Shows("Reading  the book", s);
            s.Wait(0.6);
            Shows("Thinking the book", s);
        }));
        Film.Shows("✓ the book  0.7 s", screen);

        screen = Play(s => new TaskList().Spinner("Working", "Still working").Add("Build", () => Shows("""
            Working       Build
            ○             Test
            """, s)).Add("Test", () => { }).Run());
        Film.Shows("✓ Build  50 ms\n✓ Test    0 ms", screen);

        screen = Play(s => UI.Progress(p =>
        {
            ProgressTask copy = p.Spinner("Copying").Columns(c => c.Spinner().Name().Percent()).Add("photos", 4);
            Shows("Copying photos    0%", s);
            copy.Done();
        }));
        Film.Shows("✓ photos  100%", screen);
    }

    [Fact]
    public void The_titles_of_a_task_list_stand_below_each_other()
    {
        MemoryScreen screen = Play(s => new TaskList().Spinner("🌍", "🌎", "🌏")
            .Add("Restore", () => { })
            .Add("Build", step =>
            {
                step.Log("one line");
                Shows("""
                    ✓  Restore   0 ms
                    🌍 Build
                       one line
                    ○  Publish
                    """, s);
            })
            .Add("Publish", () => { }).Run());
        Film.Shows("✓  Restore   0 ms\n✓  Build    50 ms\n✓  Publish   0 ms", screen);
    }

    // ------------------------------------------------------------------ the end

    [Fact]
    public void A_status_ends_with_your_icons()
    {
        MemoryScreen screen = Play(_ =>
        {
            using LiveStatus status = UI.Status("One").Signs("★", "▲", "■").ShowTime(false);
            status.Ok();
            status.Text("Two").Warn("slow");
            status.Text("Three").Error("broken");
        });
        Film.Shows("★ One\n▲ slow\n■ broken", screen);
        // What is left out stays as it is, and a look keeps its other parts, in any order.
        screen = Play(_ =>
        {
            using LiveStatus status = UI.Status("One").Signs(error: "■").Style(StatusStyles.Shapes with { Error = "x" }).ShowTime(false);
            status.Ok();
            status.Error("broken");
        });
        Film.Shows("● One\n■ broken", screen);
    }

    [Fact]
    public void A_progress_ends_with_your_icons_on_a_screen_and_in_a_pipe()
    {
        void Work(MemoryScreen _) => UI.Progress(p =>
        {
            p.Signs("🎉", "🚧", "💥").Columns(c => c.Spinner().Name().Note());
            ProgressTask good = p.Add("good", 1), slow = p.Add("slow", 1), bad = p.Add("bad", 1), left = p.Add("left", 1);
            good.Done();
            slow.Warn("2 files").Done();
            bad.Fail("no space");
            left.Skip("not needed");
        });
        Film.Shows("""
            🎉 good
            🚧 slow  2 files
            💥 bad   no space
            –  left  skipped: not needed
            """, Play(Work));
        Film.Shows("""
            ▸ good
            ▸ slow
            ▸ bad
            ▸ left
            🎉 good in 0 ms
            🚧 slow: 2 files in 0 ms
            💥 bad: no space in 0 ms
            – left: skipped, not needed
            """, Play(Work, MemoryScreen.Pipe()));
    }

    [Fact]
    public void A_task_list_ends_with_your_icons_on_a_screen_and_in_a_pipe()
    {
        void Work(MemoryScreen _) => new TaskList().Signs("🎉", error: "💥").KeepGoing()
            .Add("Restore", () => { }).Add("Build", step => step.Warn("slow")).Add("Test", step => step.Fail("red")).Run();
        Film.Shows("""
            🎉 Restore  0 ms
            !  Build    0 ms  slow
            💥 Test     0 ms
               red
            """, Play(Work));
        Film.Shows("""
            ▸ Restore
            🎉 Restore in 0 ms
            ▸ Build
            ! Build: slow in 0 ms
            ▸ Test
            💥 Test: red in 0 ms
            """, Play(Work, MemoryScreen.Pipe()));
        // Also in the looks with another form, and for work that ran somewhere else.
        Shown.Is("""
            🎉 Restore
            │  1.0 s
            💥 Test
               2.0 s
            """, new TaskList().Style(TaskListStyles.Timeline).Signs("🎉", error: "💥").Add("Restore", WorkState.Done, 1).Add("Test", WorkState.Failed, 2));
    }

    /// <summary>The icons are the same in every theme, dark or light, and their colors come from it.</summary>
    [Fact]
    public void Icons_have_the_colors_of_the_theme()
    {
        var colors = new HashSet<string>();
        foreach (UiTheme theme in ThemeNames.All.Select(t => t.Theme).Where(t => t.Glyphs != ThemeGlyphs.Ascii))
        {
            using var scope = ThemeManager.Use(theme);
            Shown.Is("? Dark mode  ○●  on\n  Space switch   Enter take", new Toggle("Dark mode").Default(true));
            MemoryScreen screen = Play(s => UI.Status("Loading", status =>
            {
                status.Spinner("◐", "◓").Signs("+").ShowTime(false);
                Shows("◐ Loading", s);
                colors.Add(s.Picture().ToHtml(20));
            }));
            Film.Shows("+ Loading", screen);
            colors.Add(screen.Picture().ToHtml(20));
        }

        Assert.Contains(ThemeNames.All, t => t.Theme.IsLight);
        Assert.True(colors.Count > 20, $"{colors.Count} pictures are different"); // not one fixed color
    }

    // ------------------------------------------------------------------ simple terminals and screen readers

    [Fact]
    public void A_theme_without_signs_shows_what_it_can()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs());
        var seen = new List<string>();
        void Look(MemoryScreen s) => seen.Add(s.Text.Split('\n')[0].TrimEnd());

        // Emoji would all become the same star, and nothing would move.
        MemoryScreen screen = Play(s => UI.Status("Loading", status =>
        {
            status.Spinner("🌍", "🌎", "🌏").Signs("🎉", "🚧", "💥").ShowTime(false);
            s.Wait(0.05);
            for (int i = 0; i < 4; i++, s.Wait(0.12)) Look(s);
        }));
        Assert.Equal(["| Loading", "/ Loading", "- Loading", "\\ Loading"], seen);
        Film.Shows("v Loading", screen);

        // Words are words in every theme.
        Play(s => UI.Status("the book", status =>
        {
            status.Spinner("Čitam", "Mislim");
            Shows("Čitam  the book", s);
        }));
        Spinner spinner = new Spinner("Loading").Style("◐", "◓", "◑", "◒");
        Assert.Equal(["| Loading", "/ Loading", "- Loading", "\\ Loading"], Enumerable.Range(0, 4).Select(i => Shown.Text(spinner.ShowFrame(i))));
        Film.Shows("v Build  0 ms\nx Test   0 ms\n  red", Play(_ => new TaskList().Spinner(Circle).Signs("🎉", error: "💥").Add("Build", () => { }).Add("Test", step => step.Fail("red")).Run()));
    }

    [Fact]
    public void Simple_icons_leave_the_text_beside_them_alone()
    {
        Shown.Is("< Loading → 語 …", new Spinner("Loading → 語 …").Style("<", ">"));
        Play(s => UI.Status("Loading → 語 …", status =>
        {
            status.Spinner("<", ">");
            Shows("< Loading → 語 …", s);
        }));
    }

    [Fact]
    public void The_plain_mode_has_words()
    {
        UI.Plain = true;
        try
        {
            Shown.Is("Loading ...", new Spinner("Loading").Style("🌍", "🌎"));
            Film.Shows("running: Loading\ndone: Loading", Play(_ => UI.Status("Loading", status => status.Spinner("🌍", "🌎").Signs("🎉").ShowTime(false).Ok()), MemoryScreen.Pipe()));
            Shown.Is("done: Build\nfailed: Test", new TaskList().Spinner("🌍").Signs("🎉", error: "💥").Add("Build", WorkState.Done).Add("Test", WorkState.Failed));
        }
        finally
        {
            UI.Plain = false;
        }
    }

    // ------------------------------------------------------------------ every width, mistakes

    [Fact]
    public void Every_width_works()
    {
        string[][] all = [["Reading a long book", "語語語"], ["🌍", "👩‍💻"], ["x"]];
        foreach (string[] icons in all)
        {
            for (int width = 1; width <= 200; width += width < 40 ? 1 : 40)
            {
                Play(s =>
                {
                    using LiveStatus status = UI.Status("Loading the tables").Spinner(icons).Signs("🎉🎉🎉", "!");
                    status.Log("a line");
                    s.Wait(0.05);
                    Fits(s, width);
                    status.Ok();
                    Fits(s, width);
                }, width, 30);
                Play(s => UI.Progress(p =>
                {
                    ProgressTask copy = p.Spinner(icons).Signs("🎉🎉🎉", "!").Add("Copy", 10);
                    s.Wait(0.05);
                    Fits(s, width);
                    copy.Done();
                    Fits(s, width);
                }), width, 30);
                Play(s => new TaskList().Spinner(icons).Signs("🎉🎉🎉", "!").Add("Copy", () =>
                {
                    s.Wait(0.05);
                    Fits(s, width);
                }).Add("Pack", step => step.Skip()).Run(), width, 30);
            }
        }

        // When there is not enough room for both, the text says more than a word that moves.
        Play(s =>
        {
            using LiveStatus status = UI.Status("Loading").Spinner("Reading a long book");
            Shows("Loading", s);
        }, width: 12);

        static void Fits(MemoryScreen screen, int width) => Assert.All(screen.Text.Split('\n'), row => Assert.True(CharacterWidth.Width(row.TrimEnd()) <= width, row));
    }

    [Fact]
    public void A_wrong_icon_says_what_is_wrong()
    {
        static string Said(Action work) => Assert.Throws<ArgumentException>(work).Message.Split(" (Parameter")[0];
        Assert.Equal("A spinner needs at least one picture.", Said(() => new Spinner("Loading").Style([])));
        Assert.Equal("Picture 2 of the spinner is null.", Said(() => SpinnerStyle.From("a", null!)));
        Assert.Equal("Picture 2 of the spinner has more than one line.", Said(() => SpinnerStyle.From("a", "b\nc")));
        Assert.Equal("Picture 1 of the spinner is only half of a character.", Said(() => SpinnerStyle.From("🌍"[..1])));
        Assert.Equal("Picture 1 of the spinner has the codes of a color in it, but the color comes from the style.", Said(() => SpinnerStyle.From("\e[31mx\e[0m")));
        Assert.Equal("Picture 1 of the spinner has a control character in it.", Said(() => _ = new SpinnerStyle { Frames = ["\t"] }));
        Assert.Equal("The sign for \"ok\" is empty. Leave it out to get the usual one.", Said(() => new TaskList().Signs("")));
        Assert.Equal("The sign for \"error\" has more than one line.", Said(() => new Progress().Signs(error: "a\nb")));
        Assert.Throws<ArgumentNullException>(() => new TaskList().Spinner((SpinnerStyle)null!));
        // The mistake is said before anything is drawn, and the terminal is given back.
        MemoryScreen screen = Play(_ => Assert.Throws<ArgumentException>(() => UI.Status("Loading", status => status.Spinner("a\nb"))));
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void An_empty_icon_among_others_is_a_pause()
    {
        Spinner spinner = new Spinner("Loading").Style("", ".", "..");
        Shown.Is("   Loading", spinner);
        Shown.Is(".. Loading", spinner.ShowFrame(2));
    }

    /// <summary>Programs that want no icon at all have always written it this way.</summary>
    [Fact]
    public void An_empty_icon_alone_leaves_only_the_text()
    {
        Shown.Is("Loading", new Spinner("Loading").Style(new SpinnerStyle { Frames = [""] }));
        Shown.Is("Loading", new Spinner("Loading").Style(""));
        Play(s =>
        {
            using LiveStatus status = UI.Status("Loading").Spinner("");
            Shows(" Loading", s);
        });
    }
}
