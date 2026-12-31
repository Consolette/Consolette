using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>The menu itself: how it looks, its keys, and how it is asked like every other question.</summary>
public sealed class MenuTests
{
    private readonly List<string> _log = [];

    private Menu Things(StyledLine? title = null) => new Menu(title)
        .Add("Open", () => _log.Add("open"))
        .Add("Restart", "Ctrl+R", () => _log.Add("restart"))
        .Line()
        .Add("Remove", "Del", () => _log.Add("remove"), Tone.Error);

    [Fact]
    public void It_shows_its_entries_their_keys_and_its_lines() => Shown.Is("""
        ╭─ api-1 ──────────╮
        │ Open             │
        │ Restart   Ctrl+R │
        ├──────────────────┤
        │ Remove       Del │
        ╰──────────────────╯
          ↑↓ move   Enter run   Esc close
        """, Things("api-1"));

    [Fact]
    public void Without_colors_an_arrow_shows_the_current_entry() => Assert.Equal("""
        ╭─ api-1 ───────────╮
        │▸ Open             │
        │  Restart   Ctrl+R │
        ├───────────────────┤
        │  Remove       Del │
        ╰───────────────────╯
        """.ReplaceLineEndings("\n"), Things("api-1").ShowKeys(false).ToText(60));

    [Fact]
    public void Looks_without_a_frame_and_with_plain_signs()
    {
        Shown.Is("""
            What now?
             Open
             Restart   Ctrl+R
            ──────────────────
             Remove       Del
              ↑↓ move   Enter run   Esc close
            """, Things("What now?").Style(MenuStyles.Soft));
        Shown.Is("""
            +-------------------+
            |> Open             |
            |  Restart   Ctrl+R |
            |-------------------|
            |  Remove       Del |
            +-------------------+
            """, Things().Style(MenuStyles.Ascii));
        Shown.Is("""
            ╔══════════════════╗
            ║ Open             ║
            ║ Restart   Ctrl+R ║
            ╟──────────────────╢
            ║ Remove       Del ║
            ╚══════════════════╝
            """, Things().Style(MenuStyles.Classic));
    }

    [Fact]
    public void A_narrow_window_leaves_the_keys_out_first_and_then_the_frame()
    {
        Shown.Is("""
            ╭─ api-1 ──╮
            │ Open     │
            │ Restart  │
            ├──────────┤
            │ Remove   │
            ╰──────────╯
              Enter run
            """, Things("api-1"), 12);
        Shown.Is("""
             Open
             Restart
            ────────
             Remove
            """, Things("api-1"), 8);
        Shown.Is("""
             Op…
             Re…
            ────
             Re…
            """, Things("api-1"), 4);
    }

    [Fact]
    public void Wide_characters_keep_the_right_side_straight() => Shown.Is("""
        ╭──────────────╮
        │ 開く      F2 │
        │ Remove   Del │
        ╰──────────────╯
        """, new Menu().Add("開く", "F2", () => { }).Add("Remove", "Del", () => { }).ShowKeys(false));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 3)]
    [InlineData(11, 4)]
    [InlineData(12, 5)]
    [InlineData(20, 6)]
    [InlineData(80, 24)]
    [InlineData(200, 60)]
    public void It_works_in_every_window_and_every_look(int width, int height)
    {
        foreach (MenuStyle style in MenuStyles.All)
        {
            _log.Clear();
            UI.Test(() => Things("What now?").Style(style).Run(), keys => keys.Down().Look(window =>
            {
                Assert.All(window.Text.Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width, row));
                Assert.True(window.Text.Split('\n').Length <= height, window.Text);
            }).Down().Enter(), width, height);
            Assert.Equal(["remove"], _log);
        }
    }

    [Fact]
    public void In_a_low_window_the_entries_scroll()
    {
        Menu menu = new();
        for (int i = 1; i <= 30; i++)
        {
            int number = i;
            if (i % 10 == 1) menu.Line();
            menu.Add($"Entry {i}", () => _log.Add($"entry {number}"));
        }

        UI.Test(() => menu.Run(), keys => keys.See("Entry 1").Up().See("Entry 30").Up(9).See("Entry 21").Look(window => Assert.DoesNotContain("Entry 1 ", window.Text)).Enter(), 40, 8);
        Assert.Equal(["entry 21"], _log);
    }

    // ---------- keys ----------

    [Fact]
    public void Enter_runs_the_entry_and_Esc_does_nothing()
    {
        UI.Test(() =>
        {
            Assert.True(Things().Run());
            Assert.False(Things().Run());
        }, keys => keys.Down().Enter().Down().Escape());
        Assert.Equal(["restart"], _log);
    }

    [Fact]
    public void The_arrows_go_around_and_never_stop_at_a_line()
    {
        UI.Test(() => Things().Run(), keys => keys.Down(2).Enter());
        UI.Test(() => Things().Run(), keys => keys.Down(3).Enter());
        UI.Test(() => Things().Run(), keys => keys.Up().Enter());
        UI.Test(() => Things().Run(), keys => keys.Press(ConsoleKey.End).Press(ConsoleKey.Home).Enter());
        Assert.Equal(["remove", "open", "remove", "open"], _log);
    }

    [Fact]
    public void The_key_of_an_entry_runs_it_at_once()
    {
        UI.Test(() => Things().Run(), keys => keys.Press(ConsoleKey.Delete));
        UI.Test(() => Things().Run(), keys => keys.Press(ConsoleKey.R, with: ConsoleModifiers.Control));
        UI.Test(() => new Menu().Add("Open", () => _log.Add("open")).Add("Close", "x", () => _log.Add("close")).Run(), keys => keys.Type("x"));
        Assert.Equal(["remove", "restart", "close"], _log);
    }

    [Fact]
    public void A_letter_goes_to_the_next_entry_that_begins_with_it()
    {
        UI.Test(() => Things().Run(), keys => keys.Type("r").Enter());
        UI.Test(() => Things().Run(), keys => keys.Type("rR").Enter());
        UI.Test(() => Things().Run(), keys => keys.Type("rrr").Enter());
        UI.Test(() => Things().Run(), keys => keys.Type("rx").Enter()); // nothing begins with it
        UI.Test(() => new Menu().Add("Copy", () => { }).Add("Élan", () => _log.Add("élan")).Run(), keys => keys.Type("e").Enter());
        Assert.Equal(["restart", "remove", "restart", "restart", "élan"], _log);
    }

    // ---------- what the program gives ----------

    [Fact]
    public void It_leaves_one_line_like_every_other_question()
    {
        Recording shown = UI.Test(() => Things("What now?").Run(), keys => keys.Enter(), 60, 10);
        Assert.Equal("✓ What now?  Open", shown.Text.TrimEnd());
        Assert.Equal(string.Empty, UI.Test(() => Things("What now?").LeaveNothing().Run(), keys => keys.Enter(), 60, 10).Text.Trim());
    }

    [Fact]
    public void Without_entries_it_does_not_open()
    {
        Recording shown = UI.Test(() => Assert.False(new Menu("What now?").Line().Run()), _ => { });
        Assert.Equal(string.Empty, shown.Text.Trim());
    }

    [Fact]
    public void Work_that_waits_is_done_before_the_program_goes_on()
    {
        UI.Test(() =>
        {
            new Menu().Add("Load", async () =>
            {
                await Task.Yield();
                _log.Add("loaded");
            }).Run();
            _log.Add("next");
        }, keys => keys.Enter());
        Assert.Equal(["loaded", "next"], _log);
    }

    [Fact]
    public void An_error_of_an_entry_reaches_the_program() =>
        Assert.Throws<InvalidDataException>(() => UI.Test(() => new Menu().Add("Load", () => throw new InvalidDataException("no")).Run(), keys => keys.Enter()));

    [Fact]
    public void An_entry_needs_a_text_work_and_a_key_that_exists()
    {
        Assert.Throws<ArgumentException>(() => new Menu().Add(" ", () => { }));
        Assert.Throws<ArgumentNullException>(() => new Menu().Add(null!, () => { }));
        Assert.Throws<ArgumentNullException>(() => new Menu().Add("Open", (Action)null!));
        Assert.Throws<ArgumentNullException>(() => new Menu().Add("Open", (Func<Task>)null!));
        Assert.Throws<ArgumentException>(() => new Menu().Add("Open", "Hyper+X", () => { }));
        Assert.Throws<ArgumentNullException>(() => new Menu().Style(null!));
        Assert.Throws<ArgumentNullException>(() => new Pane("x").OnMenu(null!));
        Assert.Throws<ArgumentNullException>(() => new Select<int>("x").OnMenu((Action<Menu, int>)null!));
        Assert.Throws<ArgumentNullException>(() => new DataGrid<int>([1]).OnMenu((Action<Menu, int>)null!));
        Assert.Throws<ArgumentNullException>(() => new Select<int>("x").OnMenu((Action<Menu, Select<int>, int>)null!));
        Assert.Throws<ArgumentNullException>(() => new DataGrid<int>([1]).OnMenu((Action<Menu, DataGrid<int>, int>)null!));
    }
}
