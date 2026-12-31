using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Hints: a short text beside the pointer that rests on a component.</summary>
public sealed class HintTests
{
    private readonly List<string> _log = [];

    private static void Window(Func<UiComponent> draw, Action<UiKeys> keys, int width = 40, int height = 10, bool mouse = true, Action<ScreenKeys>? own = null, TimeSpan? every = null) =>
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse(mouse);
            screen.Run(draw, own, every);
        }), keys, width, height);

    private static string Rows(Recording window, int count) => string.Join('\n', window.Text.Split('\n').Take(count).Select(row => row.TrimEnd()));

    private static void Is(string expected, Recording window) => Assert.Equal(expected.ReplaceLineEndings("\n"), Rows(window, expected.ReplaceLineEndings("\n").Split('\n').Length));

    private static void Has(string text, Recording window) => Assert.Contains(text, window.Text);

    private static void HasNot(string text, Recording window) => Assert.DoesNotContain(text, window.Text);

    private UiComponent Reload() => new Stack(new Pane("Reload").OnClick(() => _log.Add("reload")).Hint("Loads the data again"));

    // ---------- when it comes and when it goes ----------

    [Fact]
    public void It_comes_when_the_pointer_rests_for_half_a_second()
    {
        UiComponent page = Reload();
        Window(() => page, keys => keys
            .Point("Reload").Wait(0.4).Look(window => HasNot("Loads", window))
            .Wait(0.2).Look(window => Is("""
                ╭────────╮
                │ Reload │
                ╰─╭──────────────────────╮
                  │ Loads the data again │
                  ╰──────────────────────╯
                """, window)).Type("q"));
    }

    [Fact]
    public void Every_movement_begins_the_half_second_anew()
    {
        UiComponent page = Reload();
        Window(() => page, keys => keys.Point(2, 1).Wait(0.4).Point(3, 1).Wait(0.4).Point(4, 1).Wait(0.4).Look(window => HasNot("Loads", window))
            .Wait(0.2).Look(window => Has("Loads", window)).Type("q"));
    }

    [Fact]
    public void It_stays_at_its_place_as_long_as_the_pointer_stays_on_the_component()
    {
        UiComponent page = Reload();
        string? before = null;
        Window(() => page, keys => keys.Point(2, 1).Wait(1).Look(window => before = window.Text).Point(5, 1).Wait(1).Look(window => Assert.Equal(before, window.Text))
            .Point(30, 8).Look(window => HasNot("Loads", window)).Type("q"));
        Assert.Contains("Loads", before);
    }

    [Fact]
    public void After_ten_seconds_it_goes_and_the_next_movement_brings_it_back()
    {
        UiComponent page = Reload();
        Window(() => page, keys => keys.Point(2, 1).Wait(10).Look(window => Has("Loads", window)).Wait(1).Look(window => HasNot("Loads", window))
            .Wait(20).Look(window => HasNot("Loads", window)).Point(3, 1).Wait(1).Look(window => Has("Loads", window)).Type("q"));
    }

    [Fact]
    public void A_key_a_click_and_the_wheel_take_it_away_until_the_pointer_moves()
    {
        UiComponent page = Reload();
        foreach (Action<UiKeys> next in new Action<UiKeys>[] { keys => keys.Type("x"), keys => keys.Click(3, 1), keys => keys.RightClick(3, 1), keys => keys.Wheel(3, 1) })
        {
            Window(() => page, keys =>
            {
                keys.Point(2, 1).Wait(1).Look(window => Has("Loads", window));
                next(keys);
                keys.Look(window => HasNot("Loads", window)).Wait(5).Look(window => HasNot("Loads", window)).Point(2, 1).Wait(1).Look(window => Has("Loads", window)).Type("q");
            });
        }

        Assert.Equal(["reload"], _log);
    }

    [Fact]
    public void Whoever_reads_one_after_the_other_does_not_wait_for_each()
    {
        var page = new Stack(new Pane("Load").Hint("Loads the data"), new Pane("Save").Hint("Writes the file"), new Pane("Exit"));
        Window(() => page, keys => keys.Point("Load").Wait(1).Look(window => Has("Loads the data", window))
            .Point(2, 4).Look(window =>
            {
                Has("Writes the file", window);
                HasNot("Loads the data", window);
            })
            .Point(2, 7).Look(window => HasNot("Writes", window))
            .Point("Load").Look(window => HasNot("Loads", window)).Wait(1).Look(window => Has("Loads the data", window)).Type("q"));
    }

    // ---------- where it stands ----------

    [Theory]
    [InlineData(0, 0)]
    [InlineData(39, 0)]
    [InlineData(0, 9)]
    [InlineData(39, 9)]
    [InlineData(20, 5)]
    public void All_of_it_is_inside_of_the_window_and_the_row_below_the_pointer_can_be_read(int column, int row)
    {
        UiComponent page = new Place(new Stack(Enumerable.Range(1, 10).Select(i => UI.Line($"row {i} is as wide as the whole window")))).Fill(UiColor.Rgb(10, 10, 10)).Hint("Loads the data again");
        Window(() => page, keys => keys.Point(column, row).Wait(1).Look(window =>
        {
            string[] rows = window.Text.Split('\n');
            Assert.Contains(rows, line => line.Contains("│ Loads the data again │", StringComparison.Ordinal));
            Assert.DoesNotContain('│', rows[row]);
            Assert.All(rows, line => Assert.InRange(CharacterWidth.Width(line), 0, 40));
        }).Type("q"));
    }

    [Fact]
    public void A_long_text_has_several_rows_and_wide_characters_keep_its_side_straight()
    {
        UiComponent page = new Stack(new Pane("Reload").Hint("Loads the data again from the server, 東京 and London, and shows how old it is"));
        Window(() => page, keys => keys.Point("Reload").Wait(1).Look(window => Is("""
            ╭────────╮
            │ Reload │
            ╰─╭────────────────────────────────────────────╮
              │ Loads the data again from the server, 東京 │
              │ and London, and shows how old it is        │
              ╰────────────────────────────────────────────╯
            """, window)).Type("q"), width: 80);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    [InlineData(10, 4)]
    [InlineData(20, 5)]
    [InlineData(200, 60)]
    public void It_works_in_every_window(int width, int height)
    {
        UiComponent page = Reload();
        Window(() => page, keys => keys.Point(0, 0).Wait(1).Look(window => Assert.InRange(window.Text.Split('\n').Max(CharacterWidth.Width), 0, width)).Type("q"), width, height);
        if (width == 20) Window(() => page, keys => keys.Point(2, 1).Wait(1).Look(window => Has("Loads the data again", window)).Type("q"), width, height);
    }

    [Fact]
    public void With_plain_signs_only()
    {
        using IDisposable theme = ThemeManager.Use(UiThemes.Aurora with { Glyphs = ThemeGlyphs.Ascii });
        UiComponent page = Reload();
        Window(() => page, keys => keys.Point("Reload").Wait(1).Look(window =>
        {
            Has("| Loads the data again |", window);
            Assert.All(window.Text, sign => Assert.InRange(sign, '\n', '~'));
        }).Type("q"));
    }

    // ---------- whose hint it is ----------

    [Fact]
    public void The_nearest_one_counts()
    {
        var page = new Pane(new Stack(new Pane("Load").Hint("inner"), new Pane("Save"))).Hint("outer");
        Window(() => page, keys => keys.Point("Load").Wait(1).Look(window => Has("inner", window)).Point(4, 5).Look(window => Has("outer", window)).Type("q"));
    }

    [Fact]
    public void A_list_a_field_and_a_table_have_the_one_around_them()
    {
        var page = new Stack(
            new Pane(new Select<string>("Town").Items("Leeds", "Durham")).Hint("Where it is"),
            new Pane(new TextBox("Name")).Hint("As in the passport"),
            new Pane(new DataGrid<string>(["api-1", "api-2"]).Column("Server", name => name)).Hint("All that run"));
        Window(() => page, keys => keys.Point("Durham").Wait(1).Look(window => Has("Where it is", window)).Point("Name").Look(window => Has("As in the passport", window))
            .Point("api-2").Look(window => Has("All that run", window)).Escape(), height: 24);
    }

    [Fact]
    public void In_the_list_of_all_keys_stands_the_one_of_the_active_part()
    {
        foreach (bool mouse in new[] { false, true })
        {
            var page = new Stack(new Pane(new Select<string>("Town").Items("Leeds", "Durham")).Hint("Where it is"), new Pane(new TextBox("Name")).Hint("As in the passport"));
            Window(() => page, keys => keys.Press(ConsoleKey.F1).Look(window =>
            {
                Has("Where it is", window);
                HasNot("As in the passport", window);
            }).Escape().Press(ConsoleKey.Tab).Press(ConsoleKey.F1).Look(window => Has("As in the passport", window)).Escape().Escape(), 60, 20, mouse, own => own.On("F5", "reload", () => { }));
        }
    }

    // ---------- other things that happen meanwhile ----------

    [Fact]
    public void A_picture_that_is_made_anew_every_second_keeps_it()
    {
        int made = 0;
        Window(() => new Pane($"Picture {++made}").Hint($"Drawn {made} times"), keys => keys.Point("Picture").Wait(3.2).Look(window =>
        {
            Has("Drawn", window);
            Has($"Picture {made}", window);
            Has($"Drawn {made} times", window);
        }).Type("q"), every: TimeSpan.FromSeconds(1));
        Assert.InRange(made, 3, 9);
    }

    [Fact]
    public void It_goes_when_the_component_goes()
    {
        bool there = true;
        Window(() => there ? Reload() : UI.Line("Nothing"), keys => keys.Point("Reload").Wait(0.8).Look(window =>
        {
            Has("Loads", window);
            there = false;
        }).Wait(1).Look(window => HasNot("Loads", window)).Type("q"), every: TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void A_question_on_the_window_has_the_pointer_for_itself()
    {
        UiComponent page = Reload();
        Window(() => page, keys => keys.Type("a").Point(2, 1).Wait(1).Look(window =>
        {
            Has("Sure?", window);
            HasNot("Loads", window);
        }).Enter().Look(window => HasNot("Loads", window)).Type("q"), own: own => own.On("a", "ask", () => UI.Dialog("Sure?")));
    }

    [Fact]
    public void A_short_message_goes_beside_it()
    {
        UiComponent page = Reload();
        Window(() => page, keys => keys.Type("a").Point(2, 1).Wait(1).Look(window =>
        {
            Has("Saved", window);
            Has("Loads", window);
        }).Wait(4).Look(window =>
        {
            HasNot("Saved", window);
            Has("Loads", window);
        }).Type("q"), 60, 12, own: own => own.On("a", "save", () => UI.Toast("Saved")));
    }

    [Fact]
    public void A_loop_of_the_program_needs_nothing_for_it()
    {
        var keys = new List<char>();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Show(Reload());
            while (screen.ReadKey() is { KeyChar: not 'x' } key) keys.Add(key.KeyChar);
        }), press => press.Type("a").Point("Reload").Wait(1).Look(window => Has("Loads", window)).Type("b").Look(window => HasNot("Loads", window)).Type("x"), 40, 10);
        Assert.Equal(['a', 'b'], keys);
    }

    [Fact]
    public void Without_a_mouse_and_outside_of_a_window_the_component_looks_the_same()
    {
        UiComponent page = Reload();
        Window(() => page, keys => keys.Point(2, 1).Wait(1).Look(window => HasNot("Loads", window)).Type("q"), mouse: false);
        Shown.Is("""
            ╭────────╮
            │ Reload │
            ╰────────╯
            """, page, 40);
        Assert.Throws<ArgumentNullException>(() => page.Hint(null!));
        Assert.Throws<ArgumentException>(() => page.Hint(" "));
    }
}
