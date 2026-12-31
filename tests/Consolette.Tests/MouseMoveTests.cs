using System.Text.RegularExpressions;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A terminal tells every movement of the pointer only while something shows what is below it. Over a slow line these are many messages.</summary>
public sealed class MouseMoveTests
{
    private static readonly string[] Names = ["clicks", "", "drags", "moves"];

    private readonly List<string> _log = [];

    /// <summary>What a terminal tells after these codes: nothing, clicks, also movements with the button down, or every movement.</summary>
    private static string Told(string codes)
    {
        // For some terminals the numbers are one setting, and the last one counts. In others each of them stands for itself.
        string one = "nothing";
        var several = new SortedSet<int>();
        foreach (Match code in Regex.Matches(codes, @"\e\[\?100([023])([hl])"))
        {
            int number = code.Groups[1].Value[0] - '0';
            bool on = code.Groups[2].Value == "h";
            one = on ? Names[number] : "nothing";
            _ = on ? several.Add(number) : several.Remove(number);
        }

        Assert.Equal(one, several.Count == 0 ? "nothing" : Names[several.Max]);
        return one;
    }

    /// <summary>What the terminal tells at every look of the test, and after the program.</summary>
    private static string Told(Action<UiScreen> program, Action<UiKeys, Action<Recording>> press)
    {
        var memory = new MemoryScreen(60, 14);
        var told = new List<string>();
        var keys = new UiKeys(new MemoryOutput(60, 14, interactive: true), null);
        press(keys, _ => told.Add(Told(memory.Codes)));
        UI.RunIn(memory, memory, keys, () => UI.FullScreen(program));
        told.Add(Told(memory.Codes));
        return string.Join(' ', told);
    }

    private UiComponent Page(Action<Menu>? more = null)
    {
        DataGrid<string> grid = new DataGrid<string>(["api-1", "api-2", "db-1"]).Column("Name", name => name).OnMenu((menu, name) =>
        {
            menu.Add("Open", () => _log.Add("open " + name));
            more?.Invoke(menu);
        });
        return new Pane(grid);
    }

    [Fact]
    public void Only_an_open_menu_wants_every_movement()
    {
        UiComponent page = Page();
        void Run(UiScreen screen)
        {
            screen.Mouse();
            screen.Run(() => page);
        }

        // The menu opens at the pointer with a border, so its first entry is two rows below.
        Assert.Equal("drags moves drags nothing", Told(Run, (keys, look) => keys.Look(look).RightClick(6, 3).Look(look).Escape().Look(look).Type("q")));
        Assert.Equal("moves drags nothing", Told(Run, (keys, look) => keys.RightClick(6, 3).Look(look).Enter().Look(look).Type("q")));
        Assert.Equal("moves drags nothing", Told(Run, (keys, look) => keys.RightClick(6, 3).Look(look).Click(8, 5).Look(look).Type("q")));
        Assert.Equal("moves drags nothing", Told(Run, (keys, look) => keys.RightClick(6, 3).Look(look).Click(50, 12).Look(look).Type("q")));
        Assert.Equal("moves moves drags nothing", Told(Run, (keys, look) => keys.RightClick(6, 3).Look(look).RightClick(20, 5).Look(look).Escape().Look(look).Type("q")));
        Assert.Equal("moves drags nothing", Told(Run, (keys, look) => keys.Press(ConsoleKey.F10, with: ConsoleModifiers.Shift).Look(look).Escape().Look(look).Type("q")));
        Assert.Equal(["open api-1", "open api-1"], _log);
    }

    [Fact]
    public void Without_a_mouse_the_terminal_is_never_asked()
    {
        UiComponent page = Page();
        Assert.Equal("nothing nothing nothing nothing", Told(screen => screen.Run(() => page),
            (keys, look) => keys.Look(look).Press(ConsoleKey.F10, with: ConsoleModifiers.Shift).Look(look).Enter().Look(look).Type("q")));
        Assert.Equal(["open api-1"], _log);
    }

    [Fact]
    public void A_window_without_a_menu_never_wants_them()
    {
        var memory = new MemoryScreen(60, 14);
        UiKeys keys = new UiKeys(new MemoryOutput(60, 14, interactive: true), null).Click(6, 3).RightClick(6, 3).Type("q");
        UI.RunIn(memory, memory, keys, () => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => new DataGrid<string>(["api-1", "api-2"]).Column("Name", name => name));
        }));
        Assert.Contains("\e[?1002h", memory.Codes);
        Assert.DoesNotContain("1003h", memory.Codes);
    }

    [Fact]
    public void However_a_menu_ends_the_terminal_is_quiet_afterwards()
    {
        string Open(Action<ScreenKeys, Menu> more, Action<UiKeys, Action<Recording>> press)
        {
            return Told(screen =>
            {
                ScreenKeys? own = null;
                UiComponent page = Page(menu => more(own!, menu));
                screen.Mouse();
                try
                {
                    screen.Run(() => page, (ScreenKeys keys) => own = keys);
                }
                catch (InvalidOperationException error)
                {
                    _log.Add(error.Message);
                }
            }, press);
        }

        // The work of an entry closes the window, ends with an error, or needs the terminal for something else.
        Assert.Equal("moves nothing", Open((own, menu) => menu.Add("Leave", own.Close), (keys, look) => keys.RightClick(6, 3).Look(look).Down().Enter()));
        Assert.Equal("moves nothing", Open((_, menu) => menu.Add("Break", () => throw new InvalidOperationException("broken")), (keys, look) => keys.RightClick(6, 3).Look(look).Down().Enter()));
        Assert.Equal("nothing", Open((_, _) => throw new InvalidOperationException("no menu"), (keys, _) => keys.RightClick(6, 3)));
        Assert.Equal(["broken", "no menu"], _log);

        Action<Recording>? inside = null;
        Assert.Equal("moves nothing drags nothing", Open((_, menu) => menu.Add("Shell", () =>
        {
            using (UI.Pause()) inside!(null!);
        }), (keys, look) =>
        {
            inside = look;
            keys.RightClick(6, 3).Look(look).Down().Enter().Look(look).Type("q");
        }));
    }

    [Fact]
    public void A_window_in_a_window_gives_back_what_was_there()
    {
        string Nested(bool outer, bool inner) => Told(screen =>
        {
            screen.Mouse(outer);
            screen.Run(() => Page(menu => menu.Add("More", () => UI.FullScreen(two =>
            {
                two.Mouse(inner);
                two.Run(() => Page());
            }))));
        }, (keys, look) => keys.Look(look).Press(ConsoleKey.F10, with: ConsoleModifiers.Shift).Look(look).Down().Enter()
            .Look(look).Press(ConsoleKey.F10, with: ConsoleModifiers.Shift).Look(look).Escape().Look(look).Type("q").Look(look).Type("q"));

        Assert.Equal("drags moves drags moves drags drags nothing", Nested(outer: true, inner: true));
        Assert.Equal("drags moves drags moves drags drags nothing", Nested(outer: true, inner: false));
        Assert.Equal("nothing nothing drags moves drags nothing nothing", Nested(outer: false, inner: true));
        Assert.Equal("nothing nothing nothing nothing nothing nothing nothing", Nested(outer: false, inner: false));
    }

    // ---------- hints ----------

    [Fact]
    public void Only_a_picture_with_a_hint_wants_every_movement()
    {
        bool hint = false;
        UiComponent Draw() => hint ? new Pane("Reload").Hint("Loads the data again") : new Pane("Reload");
        void Run(UiScreen screen)
        {
            screen.Mouse();
            screen.Run(Draw, own => own.On("a", "hint", () => hint = !hint).On("d", "ask", () => UI.Dialog("Sure?")));
        }

        // A question on the window needs only the clicks.
        Assert.Equal("drags moves drags moves drags nothing", Told(Run, (keys, look) => keys.Look(look).Type("a").Look(look).Type("d").Look(look).Escape().Look(look).Type("a").Look(look).Type("q")));
        hint = true;
        Assert.Equal("moves nothing", Told(Run, (keys, look) => keys.Look(look).Type("q")));
        Assert.Equal("nothing nothing", Told(screen => screen.Run(Draw), (keys, look) => keys.Look(look).Type("q")));
    }

    [Theory]
    [InlineData(true, true, "moves moves moves nothing")]
    [InlineData(true, false, "moves moves moves nothing")]
    [InlineData(false, true, "drags moves drags nothing")]
    [InlineData(false, false, "drags drags drags nothing")]
    public void A_window_on_another_one_takes_no_movements_away_from_it(bool below, bool above, string told)
    {
        UiComponent Draw(bool hint) => hint ? new Pane("Reload").Hint("Loads the data again") : new Pane("Reload");
        Assert.Equal(told, Told(screen =>
        {
            screen.Mouse();
            screen.Run(() => Draw(below), own => own.On("w", "window", () => UI.FullScreen(inner => inner.Run(() => Draw(above)))));
        }, (keys, look) => keys.Look(look).Type("w").Look(look).Type("q").Look(look).Type("q")));
    }
}
