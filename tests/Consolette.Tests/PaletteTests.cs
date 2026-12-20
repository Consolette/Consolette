using Xunit;

namespace Consolette.Tests;

public sealed class PaletteTests
{
    private readonly List<string> _log = [];

    private Palette Commands() => new Palette()
        .Add("Open file", "o", () => _log.Add("open"))
        .Add("Save", "Ctrl+S", () => _log.Add("save"))
        .Add("Find in files", "F3", () => _log.Add("find"))
        .Add("Close", () => _log.Add("close"));

    private static ConsoleKeyInfo Key(char typed, ConsoleKey key, ConsoleModifiers with = 0) =>
        new(typed, key, with.HasFlag(ConsoleModifiers.Shift), with.HasFlag(ConsoleModifiers.Alt), with.HasFlag(ConsoleModifiers.Control));

    [Fact]
    public void Every_item_of_a_list_can_be_a_command()
    {
        int seen = 0;
        Palette palette = new Palette("Go to").Add([10, 20, 30], n => $"Number {n}", n => seen = n, n => n == 20 ? "F2" : "");
        UI.Test(() => palette.Run(), keys => keys.See("Number 10").Type("30").Enter());
        Assert.Equal(30, seen);
        Assert.True(palette.Run(new ConsoleKeyInfo('\0', ConsoleKey.F2, false, false, false)));
        Assert.Equal(20, seen);
        UI.Test(() => Assert.False(new Palette().Run()), keys => keys.See("Nothing found").Escape());
    }

    [Fact]
    public void It_shows_the_commands_and_their_keys() => Shown.Is("""
        ╭─ Commands ───────────────────────────────────╮
        │ ❯ type to search                             │
        ├──────────────────────────────────────────────┤
        │ ▐ Open file                               o▌ │
        │   Save                               Ctrl+S  │
        │   Find in files                          F3  │
        │   Close                                      │
        ╰──────────────────────────────────────────────╯
          ↑↓ move   Enter run   Esc close
        """, Commands());

    [Fact]
    public void Enter_runs_the_command_and_Esc_does_nothing()
    {
        UI.Test(() =>
        {
            Assert.True(Commands().Run());
            Assert.False(Commands().Run());
        }, keys => keys.Down().Enter().Escape());
        Assert.Equal(["save"], _log);
    }

    [Fact]
    public void Letters_may_be_left_out_while_searching()
    {
        UI.Test(() => Commands().Run(), keys => keys.Type("fif").Look(x => Assert.DoesNotContain("Open file", x.Text)).Enter());
        Assert.Equal(["find"], _log);
        UI.Test(() => Assert.False(Commands().Run()), keys => keys.Type("xyz").See("Nothing found").Enter().Escape());
        Assert.Equal(["find"], _log);
    }

    [Fact]
    public void It_can_be_used_again_and_begins_without_the_old_search()
    {
        Palette palette = Commands();
        UI.Test(() =>
        {
            Assert.True(palette.Run());
            Assert.True(palette.Run());
        }, keys => keys.Type("save").Enter().See("type to search").See("Close").Press(ConsoleKey.Home).Enter());
        Assert.Equal(["save", "open"], _log);
    }

    [Fact]
    public void Its_own_keys_and_the_keys_of_the_commands_work_in_a_main_loop()
    {
        Palette palette = Commands().OpenWith("Ctrl+K", ":");
        UI.Test(() =>
        {
            Assert.True(palette.Run(Key('o', ConsoleKey.O)));
            Assert.True(palette.Run(Key('\x13', ConsoleKey.S, ConsoleModifiers.Control)));
            Assert.False(palette.Run(Key('s', ConsoleKey.S)));
            Assert.False(palette.Run(Key('O', ConsoleKey.O, ConsoleModifiers.Shift)));
            Assert.False(palette.Run(Key('\x10', ConsoleKey.P, ConsoleModifiers.Control)));
            Assert.True(palette.Run(Key('\0', ConsoleKey.F3)));
            Assert.True(palette.Run(Key(':', ConsoleKey.Oem1, ConsoleModifiers.Shift)));
            Assert.True(palette.Run(Key('\x0b', ConsoleKey.K, ConsoleModifiers.Control)));
        }, keys => keys.Type("close").Enter().Escape());
        Assert.Equal(["open", "save", "find", "close"], _log);
    }

    [Fact]
    public void In_a_full_screen_it_lies_on_the_picture()
    {
        List<string> looks = Screen.Looks(screen =>
        {
            Assert.True(Commands().Run(screen.ReadKey()));
            screen.ReadKey();
        }, (keys, look) => keys.Press(ConsoleKey.P, with: ConsoleModifiers.Control).Look(look).Type("sa").Look(look).Enter().Look(look).Enter(), 60, 14);
        Assert.Contains("│ ▐ Open file", looks[0]);
        Assert.Contains("Below", looks[0]);
        Assert.Contains("▐ Save", looks[1]);
        Assert.DoesNotContain("Commands", looks[2]);
        Assert.Equal(["save"], _log);
        // The frame stands still while somebody types.
        Assert.Equal(looks[0].Split('\n').Count(row => row.Contains('│')), looks[1].Split('\n').Count(row => row.Contains('│')));
    }

    [Fact]
    public void Groups_have_names_and_long_lists_scroll()
    {
        Palette Many() => new Palette("Go to").Group("Pages", g =>
        {
            for (int i = 1; i <= 40; i++)
            {
                int number = i;
                g.Add($"Page {i}", () => _log.Add($"page {number}"));
            }
        }).Group("Themes", g => g.Add("Dark", () => _log.Add("dark")));
        UI.Test(() =>
        {
            Many().Run();
            Many().Run();
        }, keys => keys.See("Pages").Press(ConsoleKey.End).See("Dark").Up().See("▐   Page 40").Enter().Type("dark").Enter(), 60, 12);
        Assert.Equal(["page 40", "dark"], _log);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(6, 3)]
    [InlineData(12, 5)]
    [InlineData(20, 6)]
    [InlineData(48, 9)]
    [InlineData(200, 60)]
    public void It_works_in_every_window(int width, int height)
    {
        foreach (PaletteStyle style in PaletteStyles.All)
        {
            _log.Clear();
            UI.Test(() =>
            {
                Commands().Style(style).Run();
                UI.FullScreen(screen =>
                {
                    screen.Show(Screen.Below);
                    Commands().Style(style).Run();
                });
            }, keys => keys.Look(Fits).Down().Look(Fits).Enter().Look(Fits).Type("clo").Look(Fits).Enter(), width, height);
            Assert.Equal(["save", "close"], _log);
        }

        void Fits(Recording window) => Assert.True(window.Height <= height, $"{window.Height} rows of {height}");
    }

    [Fact]
    public void A_picture_that_just_fits_shows_everything()
    {
        foreach (PaletteStyle style in PaletteStyles.All)
        {
            foreach (int width in new[] { 2, 11, 12, 30, 60 })
            {
                Palette palette = Commands().Style(style);
                string all = Shown.Text(palette, width);
                Assert.DoesNotContain("\n\n", all);
            }
        }
    }

    [Fact]
    public void A_pipe_takes_the_name_of_the_command()
    {
        PipeTests.With("Save\n", () => Assert.True(Commands().Run()));
        Assert.Equal(["save"], _log);
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<PaletteStyle>(typeof(PaletteStyles), style => Commands().Style(style));

    [Fact]
    public void Wrong_values_say_what_is_wrong()
    {
        Assert.Throws<ArgumentException>(() => new Palette().Add(" ", () => { }));
        Assert.Throws<ArgumentNullException>(() => new Palette().Add("a", null!));
        Assert.Throws<ArgumentNullException>(() => UI.Palette(null!));
    }

    [Fact]
    public void Signs_work_together_with_Alt_and_Ctrl()
    {
        Palette palette = new Palette().OpenWith("Alt+-").Add("Next", "Alt+.", () => _log.Add("next")).Add("Larger", "Ctrl++", () => _log.Add("larger")).Add("Umlaut", "Alt+Ö", () => _log.Add("ö"));
        UI.Test(() =>
        {
            Assert.True(palette.Run(Key('.', ConsoleKey.OemPeriod, ConsoleModifiers.Alt)));
            Assert.True(palette.Run(Key('.', ConsoleKey.None, ConsoleModifiers.Alt))); // the keys of a terminal that is read directly
            Assert.True(palette.Run(Key('+', ConsoleKey.OemPlus, ConsoleModifiers.Control | ConsoleModifiers.Shift)));
            Assert.True(palette.Run(Key('\0', ConsoleKey.OemPlus, ConsoleModifiers.Control))); // Windows gives no character with Ctrl
            Assert.True(palette.Run(Key('ö', ConsoleKey.Oem3, ConsoleModifiers.Alt)));
            Assert.False(palette.Run(Key('.', ConsoleKey.OemPeriod)));
            Assert.False(palette.Run(Key('.', ConsoleKey.OemPeriod, ConsoleModifiers.Alt | ConsoleModifiers.Control)));
            Assert.False(palette.Run(Key(',', ConsoleKey.OemComma, ConsoleModifiers.Alt)));
            Assert.True(palette.Run(Key('-', ConsoleKey.OemMinus, ConsoleModifiers.Alt)));
        }, keys => keys.See("Commands").Escape());
        Assert.Equal(["next", "next", "larger", "larger", "ö"], _log);
    }

    [Theory]
    [InlineData("Ctrl+Pos1")]
    [InlineData("Strg-S")]
    [InlineData("Hyper+a")]
    [InlineData("F25")]
    [InlineData("gg")]
    public void A_key_that_nobody_can_press_is_told_at_once(string key)
    {
        Assert.Contains(key, Assert.Throws<ArgumentException>(() => new Palette().Add("x", key, () => { })).Message);
        Assert.Contains(key, Assert.Throws<ArgumentException>(() => new Palette().OpenWith("Ctrl+K", key)).Message);
        Assert.Contains(key, Assert.Throws<ArgumentException>(() => new PaletteCommand("x", key, () => { })).Message);
        Assert.Contains(key, Assert.Throws<ArgumentException>(() => new PaletteCommand("x", "", () => { }) with { Keys = key }).Message);
    }

    [Fact]
    public void All_ways_to_write_a_key_are_known()
    {
        foreach (string key in new[] { "o", "?", "ž", " ", "+", "Ctrl+S", "ctrl+s", "Ctrl++", "Alt+Enter", "Alt+.", "Shift+Tab", "Ctrl+Alt+Del", "Ctrl + K", "F5", "F24", "Esc", "↑", "PgUp", "" })
            Assert.Equal(key, new PaletteCommand("x", key, () => { }).Keys);
    }
}
