using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Lines between the areas of a <see cref="Split"/> that the user can move, and parts of a program that follow the pointer.</summary>
public sealed class MovableTests
{
    private static readonly string[] Towns = ["London", "Leeds", "Durham", "York"];

    /// <summary>A list at the left side, 18 columns wide, and two texts below each other beside it.</summary>
    private static Split Page(SplitStyle? style = null)
    {
        Split page = Split.Columns("towns", "right").Style(style ?? SplitStyles.Lines).Area("towns", a => a.Size(18));
        page["right"].Rows("text", "log");
        page["log"].Title("Log");
        return page.Show("towns", List()).Show("text", "About the town").Show("log", "one line");
    }

    private static Select<string> List() => new Select<string>("Town").Items(Towns).ShowKeys(false);

    private static void Try(Func<UiComponent> draw, Action<UiKeys> keys, int width = 60, int height = 13, bool mouse = true) => UI.Test(() => UI.FullScreen(screen =>
    {
        screen.Mouse(mouse);
        screen.Run(draw, own => own.On("F12", "leave", own.Close));
    }), all =>
    {
        keys(all);
        all.Press(ConsoleKey.F12);
    }, width, height);

    /// <summary>The column of the first of these signs in a row, or -1.</summary>
    private static int At(Recording window, int row, char sign) => window.Text.Split('\n')[row].IndexOf(sign);

    private static string Sizes(Split split) => string.Join(", ", split.Sizes.Select(size => $"{size.Key} {size.Value}"));

    // ------------------------------------------------------------------ the mouse

    [Fact]
    public void A_line_follows_the_pointer()
    {
        Split page = Page().Movable();
        Try(() => page, keys => keys
            .Look(w => Assert.Equal((18, ""), (At(w, 0, '│'), Sizes(page))))
            .Drag(18, 3, 30, 5).Look(w => Assert.Equal((30, "towns 30"), (At(w, 0, '│'), Sizes(page))))
            .Drag(30, 0, 12, 0).Look(w => Assert.Equal((12, "towns 12"), (At(w, 0, '│'), Sizes(page)))));
    }

    [Fact]
    public void A_line_between_rows_follows_the_pointer_too()
    {
        Split page = Page().Movable();
        Try(() => page, keys => keys
            .Look(w => Assert.Equal("├─ Log", w.Text.Split('\n')[6][18..24]))
            .Drag(50, 6, 40, 3).Look(w => Assert.Equal("├─ Log", w.Text.Split('\n')[3][18..24]))
            .Look(_ => Assert.Equal("text 3, log 8", Sizes(page))));
    }

    [Fact]
    public void The_line_is_strong_only_while_it_is_held()
    {
        Split page = Page().Movable();
        Try(() => page, keys => keys
            .Look(w => Assert.Equal(-1, At(w, 1, '┃')))
            .Point(1, _ => new MouseReport(MouseAction.Press, 18, 1)).Look(w => Assert.Equal(18, At(w, 1, '┃')))
            .Point(1, _ => new MouseReport(MouseAction.Drag, 21, 1)).Look(w => Assert.Equal(21, At(w, 1, '┃')))
            .Point(1, _ => new MouseReport(MouseAction.Release, 22, 1)).Look(w => Assert.Equal((-1, 22), (At(w, 1, '┃'), At(w, 1, '│'))))
            .Point(1, _ => new MouseReport(MouseAction.Drag, 40, 1)).Look(w => Assert.Equal(22, At(w, 1, '│')))); // the button is up
    }

    [Fact]
    public void A_line_stops_at_the_smallest_sizes()
    {
        Split page = Page().Movable(), own = Page().Area("towns", a => a.Min(4)).Area("right", a => a.Min(25)).Movable();
        Try(() => page, keys => keys
            .Drag(18, 1, 0, 1).Look(w => Assert.Equal(10, At(w, 0, '│')))
            .Drag(10, 1, 59, 1).Look(w => Assert.Equal(49, At(w, 0, '│'))) // 10 columns are left behind it
            .Drag(49, 1, 18, 1).Look(w => Assert.Equal(18, At(w, 0, '│'))));
        Try(() => own, keys => keys
            .Drag(18, 1, 0, 1).Look(w => Assert.Equal(4, At(w, 0, '│')))
            .Drag(4, 1, 59, 1).Look(w => Assert.Equal(34, At(w, 0, '│'))));
    }

    [Fact]
    public void Two_clicks_bring_the_first_size_back()
    {
        Split page = Page().Movable();
        Try(() => page, keys => keys
            .Drag(18, 3, 30, 3).Drag(50, 6, 50, 9).Look(_ => Assert.Equal("towns 30, text 9, log 2", Sizes(page)))
            .Drag(30, 1, 30, 1).Wait(1).Drag(30, 1, 30, 1).Look(w => Assert.Equal(30, At(w, 0, '│'))) // slow clicks change nothing
            .Wait(1).Click(30, 1, times: 2).Look(w => Assert.Equal((18, "text 9, log 2"), (At(w, 0, '│'), Sizes(page)))));
    }

    [Fact]
    public void Who_moves_a_line_goes_on_where_the_keys_were()
    {
        Select<string> towns = List();
        Split page = Page().Show("towns", towns).Movable();
        Try(() => page, keys => keys
            .Down().Drag(18, 3, 30, 3).Look(_ => Assert.True(((IKeyTaker)towns).HasFocus))
            .Down().See("❯ Durham").Look(w => Assert.Equal(30, At(w, 0, '│'))));
    }

    [Fact]
    public void A_key_lets_the_line_go()
    {
        Split page = Page().Movable();
        Try(() => page, keys => keys
            .Point(1, _ => new MouseReport(MouseAction.Press, 18, 1)).Point(1, _ => new MouseReport(MouseAction.Drag, 25, 1))
            .Down().Look(w => Assert.Equal((-1, 25), (At(w, 1, '┃'), At(w, 1, '│'))))
            .Point(1, _ => new MouseReport(MouseAction.Drag, 40, 1)).Look(w => Assert.Equal(25, At(w, 1, '│'))));
    }

    /// <summary>What can be taken hold of between two areas: the line, the frames of both, or the space.</summary>
    [Theory]
    [InlineData("Lines", 18, 18)]
    [InlineData("Dotted", 18, 18)]
    [InlineData("Heavy", 18, 18)]
    [InlineData("Framed", 19, 19)]
    [InlineData("Ascii", 19, 19)]
    [InlineData("Boxes", 17, 18)]
    [InlineData("Air", 18, 19)]
    [InlineData("Cards", 18, 19)]
    public void Every_look_with_something_between_the_areas_has_lines_to_move(string look, int first, int last)
    {
        SplitStyle style = (SplitStyle)typeof(SplitStyles).GetProperty(look)!.GetValue(null)!;
        for (int column = first - 1; column <= last + 1; column++)
        {
            Split page = Page(style).Movable();
            Try(() => page, keys => keys.Drag(column, 7, column + 5, 7));
            Assert.Equal(column >= first && column <= last ? "towns 23" : "", Sizes(page));
        }
    }

    [Fact]
    public void Without_anything_between_the_areas_nothing_moves()
    {
        Split page = Page(SplitStyles.None).Movable();
        Try(() => page, keys => keys.Drag(18, 3, 30, 3).Drag(17, 3, 30, 3).Tab().Press(ConsoleKey.RightArrow));
        Assert.Empty(page.Sizes);
    }

    // ------------------------------------------------------------------ the keys

    [Fact]
    public void Tab_goes_to_the_lines_after_all_parts_and_the_arrows_move_them()
    {
        Select<string> towns = List();
        Split page = Page().Show("towns", towns).Movable();
        Try(() => page, keys => keys
            .Down().Tab().Look(w => Assert.Equal(18, At(w, 1, '┃')))
            .Press(ConsoleKey.RightArrow, 3).Look(w => Assert.Equal(21, At(w, 1, '┃')))
            .Press(ConsoleKey.LeftArrow).Look(w => Assert.Equal(20, At(w, 1, '┃')))
            .Tab().Look(w => Assert.Equal((-1, '━'), (At(w, 1, '┃'), w.Text.Split('\n')[6][30])))
            .Press(ConsoleKey.UpArrow, 2).Look(w => Assert.Equal('━', w.Text.Split('\n')[4][30]))
            .Tab().See("❯ Leeds").Down().See("❯ Durham").Look(w => Assert.Equal(-1, w.Text.IndexOfAny(['┃', '━'])))
            .Press(ConsoleKey.Tab, with: ConsoleModifiers.Shift).Look(w => Assert.Equal('━', w.Text.Split('\n')[4][30])), mouse: false);
        Assert.Equal("towns 20, text 4, log 7", Sizes(page));
    }

    [Fact]
    public void Home_and_End_go_as_far_as_possible_and_Enter_takes_everything_back()
    {
        Split page = Page().Movable();
        Try(() => page, keys => keys
            .Tab().Press(ConsoleKey.Home).Look(w => Assert.Equal(10, At(w, 1, '┃')))
            .Press(ConsoleKey.LeftArrow).Look(w => Assert.Equal(10, At(w, 1, '┃')))
            .Press(ConsoleKey.End).Look(w => Assert.Equal(49, At(w, 1, '┃')))
            .Enter().Look(w => Assert.Equal((18, 0), (At(w, 1, '┃'), page.Sizes.Count))), mouse: false);
    }

    [Fact]
    public void The_keys_of_a_line_have_names()
    {
        Split page = Page().Movable();
        Try(() => page, keys => keys
            .Tab().See("←→ size").See("Enter original size").See("Tab next part").Tab().See("↑↓ size"), width: 100);
    }

    /// <summary>Keys that mean nothing to a line belong to the program.</summary>
    [Fact]
    public void Other_keys_go_on_to_the_program()
    {
        var heard = new List<string>();
        Split page = Page().Movable();
        UI.Test(() => UI.FullScreen(() => page, own => own.On("↑", "up", () => heard.Add("up")).On("F5", "load", () => heard.Add("load"))),
            keys => keys.Tab().Press(ConsoleKey.UpArrow).Press(ConsoleKey.F5).Press(ConsoleKey.RightArrow, with: ConsoleModifiers.Control).Type("q"), 60, 13);
        Assert.Equal(["up", "load"], heard);
        Assert.Empty(page.Sizes);
    }

    [Fact]
    public void In_a_window_without_other_parts_Tab_goes_to_the_lines_and_away_again()
    {
        Split page = Split.Columns("one", "two").Area("one", a => a.Title("One").Show("first text")).Area("two", a => a.Show("second text")).Movable();
        Try(() => page, keys => keys
            .See("Tab next part").Look(w => Assert.Equal(-1, At(w, 0, '┃')))
            .Press(ConsoleKey.RightArrow).Look(_ => Assert.Empty(page.Sizes)) // nothing has the keys
            .Tab().Look(w => Assert.Equal(30, At(w, 0, '┃'))).Press(ConsoleKey.LeftArrow, 4).Look(w => Assert.Equal(26, At(w, 0, '┃')))
            .Tab().Look(w => Assert.Equal((-1, 26), (At(w, 0, '┃'), At(w, 0, '│')))).Press(ConsoleKey.LeftArrow).Look(w => Assert.Equal(26, At(w, 0, '│')))
            .Press(ConsoleKey.Tab, with: ConsoleModifiers.Shift).Look(w => Assert.Equal(26, At(w, 0, '┃'))), mouse: false);
    }

    // ------------------------------------------------------------------ the sizes

    [Fact]
    public void A_split_that_is_made_for_every_picture_keeps_the_sizes()
    {
        Split? last = null;
        Try(() => last = Page().Movable(), keys => keys
            .Drag(18, 3, 30, 3).Look(w => Assert.Equal(30, At(w, 0, '│')))
            .Down().Look(w => Assert.Equal((30, "towns 30"), (At(w, 0, '│'), Sizes(last!))))
            .Tab().Look(w => Assert.Equal(30, At(w, 0, '┃'))).Press(ConsoleKey.RightArrow, 2).Look(w => Assert.Equal(32, At(w, 0, '┃'))));
    }

    [Fact]
    public void Another_page_between_them_changes_nothing()
    {
        bool isOther = false;
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => isOther ? "Another page" : Page().Movable(), own => own.On("F2", "page", () => isOther = !isOther));
        }), keys => keys
            .Drag(18, 3, 30, 3).Press(ConsoleKey.F2).See("Another page").Press(ConsoleKey.F2).See("London").Look(w => Assert.Equal(30, At(w, 0, '│'))).Type("q"), 60, 13);
    }

    [Fact]
    public void Two_splits_with_the_same_areas_have_sizes_of_their_own()
    {
        static Split Half(string text) => Split.Columns("a", "b").Show("a", text).Show("b", "beside").Movable();
        Try(() => new Stack(Half("above"), Half("below")), keys => keys
            .Look(w => Assert.Equal((30, 30), (At(w, 0, '│'), At(w, 6, '│'))))
            .Drag(30, 8, 15, 8).Look(w => Assert.Equal((30, 15), (At(w, 0, '│'), At(w, 6, '│'))))
            .Drag(30, 0, 40, 0).Look(w => Assert.Equal((40, 15), (At(w, 0, '│'), At(w, 6, '│')))));
    }

    [Fact]
    public void The_sizes_of_the_last_time_are_there_from_the_beginning()
    {
        Split page = Page().Movable(new Dictionary<string, int> { ["towns"] = 25, ["text"] = 2, ["log"] = 9, ["gone"] = 7, ["right"] = 0 });
        Try(() => page, keys => keys
            .Look(w => Assert.Equal((25, "├─ Log"), (At(w, 0, '│'), w.Text.Split('\n')[2][25..31])))
            .Click(25, 1, times: 2).Look(w => Assert.Equal(18, At(w, 0, '│'))));
        Split first = Page().Movable(null);
        Try(() => first, keys => keys.Look(w => Assert.Equal(18, At(w, 0, '│'))));
        Assert.Empty(first.Sizes);
    }

    [Fact]
    public void Areas_with_a_share_keep_it_in_a_window_of_another_size()
    {
        Split page = Split.Columns("a", "b", "c").Show("a", "one").Show("b", "two").Show("c", "three").Movable();
        Try(() => page, keys => keys
            .Look(w => Assert.Equal((20, 41), (At(w, 0, '│'), w.Text.Split('\n')[0].LastIndexOf('│')))) // 20, 20 and 20
            .Drag(20, 0, 10, 0).Look(_ => Assert.Equal("a 10, b 30, c 20", Sizes(page))), 62);
        Assert.Equal([10, 30, 20], Widths(62));
        Assert.Equal([20, 60, 40], Widths(122));
        Assert.Equal([10, 30, 20], Widths(62));

        int[] Widths(int width)
        {
            int[] found = [];
            Try(() => page, keys => keys.Look(w => found = [.. w.Text.Split('\n')[0].PadRight(width).Split('│').Select(part => part.Length)]), width);
            return found;
        }
    }

    [Fact]
    public void An_area_with_a_size_leaves_room_for_the_others_in_a_smaller_window()
    {
        Split page = Page().Movable();
        Try(() => page, keys => keys.Drag(18, 3, 45, 3).Look(w => Assert.Equal(45, At(w, 0, '│'))), 80);
        Try(() => page, keys => keys.Look(w => Assert.Equal(29, At(w, 0, '│'))), 40); // 10 columns are left
        Try(() => page, keys => keys.Look(w => Assert.Equal(-1, At(w, 0, '│'))), 26); // below each other, there is no such line
        Try(() => page, keys => keys.Look(w => Assert.Equal(45, At(w, 0, '│'))), 80);
    }

    [Fact]
    public void A_head_and_a_foot_keep_their_size()
    {
        Split page = new Split("head", "main", "foot").Area("head", a => a.Size(1)).Area("foot", a => a.Size(3)).Show("head", "Head").Show("main", List()).Show("foot", "Foot").Movable();
        Try(() => page, keys => keys
            .Drag(30, 1, 30, 6).Drag(30, 8, 30, 4).Tab().Look(w => Assert.Equal(-1, w.Text.IndexOfAny(['━', '┉'])))); // no line to move, so the list keeps the keys
        Assert.Empty(page.Sizes);
    }

    [Fact]
    public void A_hidden_area_comes_back_with_its_size()
    {
        Split page = Page().Movable();
        Try(() => page, keys => keys
            .Drag(18, 3, 30, 3).Look(_ => page["towns"].Hide()).Down().Look(w => Assert.Equal(-1, At(w, 1, '│')))
            .Look(_ => page["towns"].Show()).Down().Look(w => Assert.Equal(30, At(w, 0, '│'))));
    }

    // ------------------------------------------------------------------ where nothing moves

    [Fact]
    public void Everywhere_else_it_looks_as_it_did()
    {
        string plain = Page().Height(12).ToText(60);
        Assert.Equal(plain, Page().Height(12).Movable().ToText(60));
        Assert.Equal(plain, Page().Height(12).Movable().Movable(false).ToText(60));
        Assert.DoesNotContain('┋', plain);
        Assert.Equal(plain, UI.Capture(() => Page().Height(12).Movable().Print(), width: 60).TrimEnd('\n'));
    }

    [Fact]
    public void Without_Movable_a_line_stays_where_it_is()
    {
        Split page = Page();
        Try(() => page, keys => keys.Drag(18, 3, 30, 3).Look(w => Assert.Equal((18, -1), (At(w, 0, '│'), w.Text.IndexOfAny(['┋', '┉'])))));
        Assert.Empty(page.Sizes);
    }

    [Fact]
    public void In_plain_mode_there_is_no_line_to_move()
    {
        bool? plain = UI.Plain;
        UI.Plain = true;
        try
        {
            Split page = Page().Movable();
            Try(() => page, keys => keys.See("London").Look(w => Assert.Equal(-1, w.Text.IndexOfAny(['┋', '┉', '┃']))).Drag(18, 1, 30, 1).Tab().Press(ConsoleKey.RightArrow));
            Assert.Empty(page.Sizes);
        }
        finally
        {
            UI.Plain = plain ?? false;
        }
    }

    [Fact]
    public void A_question_on_the_window_lets_the_line_go()
    {
        Split page = Page().Movable();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => page, own => own.On("F2", "ask", () => UI.Confirm("Sure?")).On("F12", "leave", own.Close));
        }), keys =>
        {
            Press(keys, 18, 1);
            Move(keys, 25, 1).Press(ConsoleKey.F2).See("Sure?");
            Move(keys, 40, 1).Type("y").Look(w => Assert.Equal((25, -1), (At(w, 1, '│'), At(w, 1, '┃'))));
            Move(keys, 40, 1).Look(w => Assert.Equal(25, At(w, 1, '│'))).Press(ConsoleKey.F12);
        }, 60, 13);
    }

    [Fact]
    public void In_a_dialog_the_lines_stay()
    {
        Split page = Page().Height(6).Movable();
        UI.Test(() => new Dialog("Towns").Show(page).Button("Close").Ask(), keys => keys.See("About the town").Look(w => Assert.Equal(-1, w.Text.IndexOfAny(['┋', '┉']))).Enter(), 80, 20);
    }

    [Fact]
    public void A_loop_of_the_program_that_hands_the_keys_on_can_move_them_too()
    {
        Split page = Page().Movable();
        var pressed = new List<ConsoleKey>();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            while (true)
            {
                screen.Show(page);
                ConsoleKeyInfo key = screen.ReadKey();
                if (screen.Use(key)) continue;
                pressed.Add(key.Key);
                if (key.Key == ConsoleKey.F12) break;
            }
        }), keys => keys
            .Down().Drag(18, 3, 30, 3).Look(w => Assert.Equal(30, At(w, 1, '│')))
            .Tab().Press(ConsoleKey.LeftArrow, 5).Look(w => Assert.Equal(25, At(w, 1, '┃')))
            .Press(ConsoleKey.F5).Press(ConsoleKey.F12), 60, 13);
        Assert.Equal([ConsoleKey.F5, ConsoleKey.F12], pressed);
    }

    [Fact]
    public void A_loop_of_the_program_that_reads_the_keys_itself_has_nothing_to_move()
    {
        Split page = Page().Movable();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            do screen.Show(page);
            while (screen.ReadKey().Key != ConsoleKey.F12);
        }), keys => keys.Press(ConsoleKey.F5).Drag(18, 3, 30, 3).Look(w => Assert.Equal((18, -1), (At(w, 1, '│'), w.Text.IndexOfAny(['┋', '┉'])))).Press(ConsoleKey.F12), 60, 13);
    }

    // ------------------------------------------------------------------ every size

    public static TheoryData<string> Looks => [.. typeof(SplitStyles).GetProperties().Where(look => look.PropertyType == typeof(SplitStyle)).Select(look => look.Name)];

    /// <summary>Whatever somebody does with the lines: nothing fails, and every area that has room keeps its smallest size.</summary>
    [Theory]
    [MemberData(nameof(Looks))]
    public void Nothing_fails_at_any_size(string look)
    {
        var style = (SplitStyle)typeof(SplitStyles).GetProperty(look)!.GetValue(null)!;
        var random = new Random(7);
        Split page = Split.Columns("a", "b", "c").Style(style).Area("a", a => a.Size(15).Title("東京")).Area("c", a => a.Min(3));
        page["b"].Rows("d", "e", "f");
        page["f"].Size(4).Title("A title that is longer than the area");
        page.Show("a", List()).Show("c", "right").Show("d", "one\ntwo\nthree").Show("e", "middle").Show("f", "below").Movable();
        foreach (int width in (int[])[1, 2, 3, 5, 8, 13, 21, 34, 40, 55, 89, 120, 200])
        {
            foreach (int height in (int[])[1, 2, 3, 4, 6, 9, 14, 40])
            {
                UI.Test(() => UI.FullScreen(screen =>
                {
                    screen.Mouse();
                    screen.Run(() => page, own => own.ShowKeys(false).On("F12", "leave", own.Close)); // a click on a name in the last row would close it
                }), keys =>
                {
                    for (int i = 0; i < 12; i++)
                    {
                        switch (random.Next(5))
                        {
                            case 0: keys.Tab(random.Next(1, 4)); break;
                            case 1: keys.Press((ConsoleKey[])[ConsoleKey.LeftArrow, ConsoleKey.RightArrow, ConsoleKey.UpArrow, ConsoleKey.DownArrow, ConsoleKey.Home, ConsoleKey.End] is var all ? all[random.Next(all.Length)] : default, random.Next(1, 9)); break;
                            case 2: keys.Click(random.Next(width), random.Next(height), random.Next(1, 3)); break;
                            default: keys.Drag(random.Next(width), random.Next(height), random.Next(-3, width + 3), random.Next(-3, height + 3)); break;
                        }

                        keys.Look(w => Assert.All(w.Text.Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width, row)));
                    }

                    keys.Press(ConsoleKey.F12);
                }, width, height);
            }
        }

        Assert.All(page.Sizes, size => Assert.True(size.Value > 0, size.Key));
        if (look != "None") Assert.NotEmpty(page.Sizes);
    }

    /// <summary>The whole picture, with the line that has the keys and the grips of the others.</summary>
    [Fact]
    public void A_line_with_the_keys_is_strong_and_every_other_one_has_a_grip()
    {
        Split page = Page(SplitStyles.Framed).Movable();
        page["towns"].Title("Towns");
        Try(() => page, keys => keys.Tab().Look(w => Assert.Equal("""
            ╭─ Towns ──────────┰─────────────────────╮
            │ ? Town           ┃ About the town      │
            │ ❯ London         ┃                     │
            │   Leeds          ┃                     │
            │   Durham         ┠─ Log ───┉┉┉─────────┤
            │   York           ┃ one line            │
            │                  ┃                     │
            ╰──────────────────┸─────────────────────╯
            """, string.Join('\n', w.Text.Split('\n')[..8]))).Tab().Look(w => Assert.Equal("""
            ╭─ Towns ──────────┬─────────────────────╮
            │ ? Town           │ About the town      │
            │ ❯ London         ┋                     │
            │   Leeds          ┋                     │
            │   Durham         ┝━ Log ━━━━━━━━━━━━━━━┥
            │   York           │ one line            │
            │                  │                     │
            ╰──────────────────┴─────────────────────╯
            """, string.Join('\n', w.Text.Split('\n')[..8]))), 42, 9);
    }

    // ------------------------------------------------------------------ parts of a program

    /// <summary>A field that a program has made in one of the three ways. It notes where it was hit, and where the pointer goes then.</summary>
    private interface IField : IKeyTaker
    {
        List<string> Heard { get; }

        Action<UiDrag>? Follow { get; set; }

        bool IKeyTaker.TakeKey(ConsoleKeyInfo key) => false;

        bool IKeyTaker.TakeClick(UiClick click)
        {
            Heard.Add($"{(HasFocus ? "" : "no focus, ")}click {click.Column} {click.Row}{(click.IsDouble ? " double" : "")}");
            return true;
        }

        bool IKeyTaker.TakeDrag(UiDrag drag)
        {
            Heard.Add($"{(drag.IsOver ? "over" : "drag")} {drag.Column} {drag.Row}");
            Follow?.Invoke(drag);
            return true;
        }
    }

    /// <summary>It is made of other components. The first row is empty.</summary>
    private sealed class Made : UiPart, IField
    {
        public List<string> Heard { get; } = [];
        public Action<UiDrag>? Follow { get; set; }
        public bool HasFocus { get; set; }

        protected override UiComponent Build() => new Stack(UI.Line(" "), "field", "  below");
    }

    /// <summary>It draws with a pen.</summary>
    private sealed class Drawn : UiDrawing, IField
    {
        public List<string> Heard { get; } = [];
        public Action<UiDrag>? Follow { get; set; }
        public bool HasFocus { get; set; }

        protected override void Draw(Pen pen) => pen.Text(0, 1, "field").Text(2, 2, "below");
    }

    /// <summary>It writes the cells itself.</summary>
    private sealed class Written : UiComponent, IField
    {
        public List<string> Heard { get; } = [];
        public Action<UiDrag>? Follow { get; set; }
        public bool HasFocus { get; set; }

        public override (int Width, int Height) Measure(int availableWidth) => (Math.Min(7, availableWidth), 3);

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        {
            buffer.WriteText(x, y + 1, "field", UiStyle.Plain);
            buffer.WriteText(x + 2, y + 2, "below", UiStyle.Plain);
            return 3;
        }
    }

    public static TheoryData<string, string> Fields
    {
        get
        {
            var all = new TheoryData<string, string>();
            foreach (string kind in (string[])["made", "drawn", "written"])
                foreach (string place in (string[])["below", "pane", "split", "columns"]) all.Add(kind, place);
            return all;
        }
    }

    private static IField New(string kind) => kind switch { "made" => new Made(), "drawn" => new Drawn(), _ => new Written() };

    private static UiKeys Press(UiKeys keys, int column, int row) => keys.Point(1, _ => new MouseReport(MouseAction.Press, column, row));

    private static UiKeys Move(UiKeys keys, int column, int row) => keys.Point(1, _ => new MouseReport(MouseAction.Drag, column, row));

    private static UiKeys LetGo(UiKeys keys, int column, int row) => keys.Point(1, _ => new MouseReport(MouseAction.Release, column, row));

    [Theory]
    [MemberData(nameof(Fields))]
    public void A_part_of_the_program_knows_where_the_pointer_is(string kind, string place)
    {
        IField field = New(kind);
        Select<string> towns = List();
        UiComponent own = (UiComponent)field, page = place switch
        {
            "below" => new Stack(towns, own),
            "pane" => new Stack(towns, new Pane(own)),
            "split" => Split.Columns("a", "b").Show("a", towns).Show("b", own),
            _ => new Columns(new Pane(towns), own),
        };
        (int x, int y) = (0, 0);
        Try(() => page, keys =>
        {
            keys.Look(w =>
            {
                Assert.False(field.HasFocus);
                (x, y) = keys.Find(w, "field");
                y--; // the first row is empty
            });
            UiKeys Point(MouseAction action, int column, int row) => keys.Point(1, _ => new MouseReport(action, x + column, y + row));
            Point(MouseAction.Press, 0, 0);
            keys.Look(_ => Assert.Equal((true, false), (field.HasFocus, ((IKeyTaker)towns).HasFocus)));
            Point(MouseAction.Drag, 9, 2);
            keys.Point(1, _ => new MouseReport(MouseAction.Drag, 0, 0)); // the corner of the window, there is nothing further left or above
            Point(MouseAction.Release, 1, 7);
            Point(MouseAction.Drag, 1, 1); // the button is up
            Point(MouseAction.Press, 3, 1);
            Point(MouseAction.Release, 3, 1);
            Point(MouseAction.Press, 3, 1);
            Point(MouseAction.Release, 3, 1);
            Point(MouseAction.Press, 4, 2);
        });
        Assert.True(x + y > 0);
        Assert.Equal(["click 0 0", "drag 9 2", $"drag {-x} {-y}", "over 1 7", "click 3 1", "over 3 1", "click 3 1 double", "over 3 1", "click 4 2"], field.Heard[..9]);
    }

    [Fact]
    public void A_key_another_part_and_a_question_end_it()
    {
        IField field = New("drawn"), other = New("drawn");
        bool? sure = null;
        field.Follow = drag => sure = drag is { Column: 7, IsOver: false } ? UI.Confirm("Sure?") : sure;
        Try(() => new Stack((UiComponent)field, (UiComponent)other), keys =>
        {
            Press(keys, 1, 1);
            Move(keys, 2, 1).Down().Look(_ => Assert.Equal(["click 1 1", "drag 2 1", "over 2 1"], field.Heard));
            Move(keys, 3, 1).Look(_ => Assert.Equal(3, field.Heard.Count));

            Press(keys, 1, 2);
            Press(keys, 2, 4).Look(_ => Assert.Equal(["click 1 2", "over 1 2"], field.Heard[3..])); // the end of the first one was lost
            LetGo(keys, 2, 4).Look(_ => Assert.Equal(["click 2 1", "over 2 1"], other.Heard));

            Press(keys, 1, 1);
            Move(keys, 7, 1).See("Sure?");
            Move(keys, 8, 1).Type("y").Look(_ => Assert.Equal(["click 1 1", "drag 7 1", "over 8 1"], field.Heard[5..])).Look(_ => Assert.True(sure));
            Move(keys, 9, 1).Look(_ => Assert.Equal(8, field.Heard.Count));

            Press(keys, 1, 1).Point(6, 1).Look(_ => Assert.Equal("over 1 1", field.Heard[^1])); // it moves without a button, so that one is up
        });
    }

    [Fact]
    public void Without_a_mouse_a_part_of_the_program_costs_nothing()
    {
        IField field = New("made");
        Try(() => (UiComponent)field, keys => keys.See("field").Click(1, 1), mouse: false);
        Assert.Empty(field.Heard);
    }
}
