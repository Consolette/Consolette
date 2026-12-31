using System.Text;

namespace Consolette.Tests;

/// <summary>Rows of a table can be marked and copied, with the keys and with the mouse, in every place where a table is.</summary>
public sealed class GridMarkTests
{
    private const ConsoleModifiers Shift = ConsoleModifiers.Shift, Control = ConsoleModifiers.Control;
    private const ConsoleKey Up = ConsoleKey.UpArrow, Down = ConsoleKey.DownArrow;

    private sealed record Town(string Name, int People, string Country);

    private static readonly Town[] Towns =
        [new("London", 8900, "England"), new("Leeds", 790, "England"), new("Cardiff", 370, "Wales"), new("York", 210, "England"), new("Derry", 85, "Ireland")];

    private static readonly Town[] Many = [.. Enumerable.Range(1, 300).Select(i => new Town($"town-{i}", i, "England"))];

    private static DataGrid<Town> Grid(params IEnumerable<Town> towns) => new("Towns", towns);

    private static string Names(IEnumerable<Town> towns) => string.Join(" ", towns.Select(town => town.Name));

    /// <summary>The picture with [ and ] around everything that is marked.</summary>
    private static string Look(UiComponent grid, int width = 60) => string.Join('\n', MarkedTextTests.Look(grid, width).Split('\n').Select(line => line.TrimEnd()));

    /// <summary>Copies what is marked in the table with Ctrl+C and puts it into a text beside it.</summary>
    private static string Copied(UiComponent grid)
    {
        var notes = new TextArea("Notes");
        InAWindow(new Stack(grid, notes), keys => keys.Press(ConsoleKey.C, with: Control).Tab().Press(ConsoleKey.V, with: Control).Press(ConsoleKey.F12));
        return notes.Text;
    }

    // ---------- the keys ----------

    [Fact]
    public void Shift_and_the_arrows_mark_rows()
    {
        DataGrid<Town> grid = Grid(Towns).Press(Down).Press(Down, Shift).Press(Down, Shift);
        Assert.Equal("""
            ? Towns
              Name       People  Country
              ────────────────────────────
              London       8900  England
              [Leeds         790  England  ]
              [Cardiff       370  Wales    ]
            ❯ [York          210  England  ]
              Derry          85  Ireland
            3 marked  4 of 5    Ctrl+C copy
            """.ReplaceLineEndings("\n"), Look(grid));
        Assert.Equal("Leeds Cardiff York", Names(grid.MarkedItems));
    }

    [Theory]
    [InlineData("v v", "London Leeds Cardiff")]
    [InlineData("v ^", "London")] // back at the row where it began: that one alone
    [InlineData("^", "London")]
    [InlineData("d d v v ^ ^ ^", "Leeds Cardiff")] // it turns around
    [InlineData("d d ^ ^ ^ ^", "London Leeds Cardiff")]
    [InlineData("d d e", "Cardiff York Derry")]
    [InlineData("d d h", "London Leeds Cardiff")]
    [InlineData("d d e h", "London Leeds Cardiff")]
    [InlineData("d >", "Leeds Cardiff York Derry")]
    [InlineData("d d d <", "London Leeds Cardiff York")]
    [InlineData("a", "London Leeds Cardiff York Derry")]
    [InlineData("d a", "London Leeds Cardiff York Derry")]
    [InlineData("u v", "London")] // the heads of the columns are above the first row
    [InlineData("u v v", "London Leeds")]
    [InlineData("u ^", "London")]
    public void Every_key_that_moves_marks_with_shift(string keys, string expected)
    {
        DataGrid<Town> grid = Pressed(Grid(Towns), keys);
        Assert.Equal(expected, Names(grid.MarkedItems));
        Assert.Contains($"{expected.Split(' ').Length} marked", Look(grid));
    }

    /// <summary>v, ^, &lt;, &gt;, h and e mark; d and u move; a is Ctrl+A.</summary>
    private static DataGrid<Town> Pressed(DataGrid<Town> grid, string keys)
    {
        foreach (string key in keys.Split(' '))
        {
            _ = key switch
            {
                "v" => grid.Press(Down, Shift),
                "^" => grid.Press(Up, Shift),
                "<" => grid.Press(ConsoleKey.PageUp, Shift),
                ">" => grid.Press(ConsoleKey.PageDown, Shift),
                "h" => grid.Press(ConsoleKey.Home, Shift),
                "e" => grid.Press(ConsoleKey.End, Shift),
                "d" => grid.Press(Down),
                "u" => grid.Press(Up),
                _ => grid.Press(ConsoleKey.A, Control),
            };
        }

        return grid;
    }

    /// <summary>A window with these parts that closes with F12.</summary>
    private static void InAWindow(UiComponent page, Action<UiKeys> keys, int width = 70, int height = 20) =>
        UI.Test(() => UI.FullScreen(() => page, own => own.On("F12", "leave", own.Close)), keys, width, height);

    [Theory]
    [InlineData(Up)]
    [InlineData(Down)]
    [InlineData(ConsoleKey.Home)]
    [InlineData(ConsoleKey.End)]
    [InlineData(ConsoleKey.PageUp)]
    [InlineData(ConsoleKey.PageDown)]
    public void Who_moves_without_shift_marks_nothing_any_more(ConsoleKey key)
    {
        DataGrid<Town> grid = Pressed(Grid(Towns), "d v").Press(key);
        Assert.Empty(grid.MarkedItems);
        Assert.DoesNotContain("marked", Look(grid));
    }

    [Theory]
    [InlineData(ConsoleKey.LeftArrow, ConsoleModifiers.None)]
    [InlineData(ConsoleKey.RightArrow, ConsoleModifiers.None)]
    [InlineData(ConsoleKey.D, Control)]
    public void Who_looks_at_other_columns_or_at_the_details_keeps_the_mark(ConsoleKey key, ConsoleModifiers with) =>
        Assert.Equal("Leeds Cardiff", Names(Pressed(Grid(Towns), "d v").Press(key, with).MarkedItems));

    [Fact]
    public void Other_rows_or_another_order_take_the_mark_away()
    {
        Assert.Empty(Pressed(Grid(Towns), "d v").Type("n").MarkedItems);
        Assert.Empty(Pressed(Grid(Towns).Filter("n").Press(ConsoleKey.End), "^").Press(ConsoleKey.Backspace).MarkedItems);
        Assert.Empty(Pressed(Grid(Towns), "d v").Press(ConsoleKey.S, Control).MarkedItems);
        Assert.Empty(Pressed(Grid(Towns).Filter(false), "d v").Type("s").MarkedItems);
        Assert.Empty(Pressed(Grid(Towns).Filter(false), "d v").Type("j").MarkedItems);
    }

    [Fact]
    public void Ctrl_A_goes_to_the_start_of_the_filter_and_then_marks_the_rows_that_fit()
    {
        DataGrid<Town> grid = Grid(Towns).Type("n").Press(ConsoleKey.A, Control);
        Assert.Empty(grid.MarkedItems);
        Assert.Equal("London Leeds York Derry", Names(grid.Press(ConsoleKey.A, Control).MarkedItems)); // not the one in Wales
        Assert.Equal("London", grid.CurrentItem!.Name);
        Assert.Contains("/n", Look(grid));
        Assert.Contains("4 marked  4 of 5", Look(grid));
    }

    [Fact]
    public void Home_and_End_belong_to_the_filter_but_with_shift_to_the_rows()
    {
        DataGrid<Town> grid = Grid(Towns).Type("n").Press(ConsoleKey.Home);
        Assert.Equal("London", grid.CurrentItem!.Name);
        Assert.Equal("London Leeds York Derry", Names(grid.Press(ConsoleKey.End, Shift).MarkedItems));
    }

    [Fact]
    public void Esc_takes_the_mark_away_first_then_the_filter_then_it_cancels()
    {
        DataGrid<Town> grid = Pressed(Grid(Towns).Type("n"), "v");
        grid.Press(ConsoleKey.Escape);
        Assert.Equal((0, 4, false), (grid.MarkedItems.Count, grid.VisibleItems.Count, grid.IsCancelled));
        grid.Press(ConsoleKey.Escape);
        Assert.Equal((5, false), (grid.VisibleItems.Count, grid.IsCancelled));
        Assert.True(grid.Press(ConsoleKey.Escape).IsCancelled);
    }

    [Fact]
    public void Nothing_can_be_marked_where_no_row_is()
    {
        DataGrid<Town> grid = Pressed(Grid(), "v ^ > e h a");
        Assert.Empty(grid.MarkedItems);
        Assert.DoesNotContain("marked", Look(grid));
        Assert.True(grid.Press(ConsoleKey.C, Control).IsCancelled);
        Assert.Empty(Pressed(Grid(Towns).Type("xyz"), "v e a").MarkedItems);
    }

    [Fact]
    public void Enter_takes_the_row_with_the_cursor()
    {
        Town? taken = null;
        UI.Test(() => taken = Grid(Towns).Ask(), keys => keys.Down().Press(Down, with: Shift).See("2 marked").Enter());
        Assert.Equal("Cardiff", taken!.Name);
    }

    // ---------- to copy ----------

    [Fact]
    public void Ctrl_C_copies_the_cells_with_tabs_and_the_next_one_cancels()
    {
        DataGrid<Town> grid = Pressed(Grid(Towns), "d v");
        Assert.Equal("Leeds\t790\tEngland\nCardiff\t370\tWales", Copied(grid));
        Assert.Empty(grid.MarkedItems);
        Assert.Contains("2 rows copied  3 of 5", Look(grid));
        Assert.DoesNotContain("copied", Look(grid.Press(Down)));
        Assert.False(grid.IsCancelled);
        Assert.True(grid.Press(ConsoleKey.C, Control).IsCancelled);
    }

    [Fact]
    public void Somebody_at_a_terminal_copies_in_a_window_and_the_next_Ctrl_C_ends_it()
    {
        DataGrid<Town> grid = Grid(Towns);
        MarkedTextTests.With(new RemotePerson(60), () => UI.FullScreen(() => grid, keys => { }), person => person
            .Sees("London").Types("\e[1;2B").Sees("2 marked").Sees("Ctrl+C copy").Types("\x03").Sees("2 rows copied").Misses("Ctrl+C copy").Types("\e[B").Misses("copied").Types("\x03"));
        Assert.Equal("Cardiff", grid.CurrentItem!.Name);
    }

    [Fact]
    public void A_cell_stays_one_cell()
    {
        (string, double)[] rows = [("two\nlines", 0.5), ("a\ttab", 12), ("日本", 0), ("", 7)];
        DataGrid<(string, double)> grid = new DataGrid<(string, double)>(rows).Column("Text", row => row.Item1).Column("Share", row => row.Item2, c => c.Format("0.0 '%'"));
        grid.Press(ConsoleKey.A, Control);
        Assert.Equal("two lines\t0.5 %\na tab\t12.0 %\n日本\t0.0 %\n\t7.0 %", Copied(grid));
    }

    [Fact]
    public void Columns_without_room_are_copied_too()
    {
        DataGrid<Town> grid = Pressed(Grid(Towns), "v");
        Assert.DoesNotContain("England", Look(grid, 20));
        Assert.Equal("London\t8900\tEngland\nLeeds\t790\tEngland", Copied(grid));
    }

    [Fact]
    public void Too_many_rows_for_the_clipboard_are_not_lost_in_silence()
    {
        DataGrid<Town> grid = Grid(Enumerable.Range(1, 9000).Select(i => new Town($"town-{i}", i, "England")));
        grid.Press(ConsoleKey.A, Control);
        Assert.Equal(8999, Copied(grid).Count(c => c == '\n'));
        Assert.Contains("Ctrl+V has the text, the clipboard does not", Look(grid, 100));
    }

    // ---------- check marks, keys of the program, other data ----------

    [Fact]
    public void Space_chooses_all_marked_rows()
    {
        MultiDataGrid<Town> grid = new MultiDataGrid<Town>("Towns", Towns).Press(Down).Press(Down, Shift).Press(Down, Shift);
        Assert.Contains("3 marked  0 chosen  4 of 5    Space choose   Ctrl+C copy", Look(grid, 80));
        grid.Press(ConsoleKey.Spacebar);
        Assert.Equal(("Leeds Cardiff York", 0), (Names(grid.SelectedItems), grid.MarkedItems.Count));
        grid.Press(Up, Shift).Press(ConsoleKey.Spacebar); // all of them were chosen, so now none is
        Assert.Equal("Leeds", Names(grid.SelectedItems));
        Assert.Contains("at most 2", Look(new MultiDataGrid<Town>("Towns", Towns).Max(2).Press(ConsoleKey.End, Shift).Press(ConsoleKey.Spacebar), 80));
    }

    [Fact]
    public void Ctrl_A_still_chooses_in_a_table_with_check_marks()
    {
        MultiDataGrid<Town> grid = new MultiDataGrid<Town>("Towns", Towns).Press(ConsoleKey.A, Control);
        Assert.Equal((5, 0), (grid.SelectedItems.Count, grid.MarkedItems.Count));
    }

    [Fact]
    public void A_key_of_the_program_works_with_all_marked_rows()
    {
        var seen = new List<string>();
        DataGrid<Town> grid = Grid(Towns).On("F5", "restart", table => seen.Add(Names(table.MarkedItems))).On("Delete", "remove", table =>
        {
            foreach (Town town in table.MarkedItems) table.Remove(town);
        });
        InAWindow(grid, keys => keys
            .Down().Press(Down, with: Shift).Press(ConsoleKey.F5).See("2 marked").Press(ConsoleKey.Delete).Look(window => Assert.DoesNotContain("marked", window.Text)).Press(ConsoleKey.F12));
        Assert.Equal(["Leeds Cardiff"], seen);
        Assert.Equal(("London York Derry", "York"), (Names(grid.VisibleItems), grid.CurrentItem!.Name));
    }

    [Fact]
    public void The_mark_stays_on_its_rows_when_the_data_is_loaded_again()
    {
        DataGrid<Town> grid = Pressed(Grid(Towns), "d v");
        Assert.Equal("Leeds Cardiff", Names(grid.Replace(Towns).MarkedItems));
        Assert.Equal("Leeds Cardiff", Names(grid.Replace([new("Bath", 94, "England"), .. Towns]).MarkedItems));
        Assert.Equal("Leeds Cardiff York", Names(grid.Press(Down, Shift).MarkedItems)); // it goes on from the same end
        Assert.Equal("Leeds Cardiff", Names(Pressed(Grid(Towns), "d d ^").Replace(Towns).MarkedItems));
        Assert.Equal("London Leeds Cardiff", Names(Pressed(Grid(Towns), "d d ^").Replace(Towns).Press(Up, Shift).MarkedItems));
    }

    [Fact]
    public void Nothing_is_marked_that_the_user_has_not_marked()
    {
        Assert.Empty(Pressed(Grid(Towns), "d v").Remove(Towns[1]).MarkedItems);
        Assert.Empty(Pressed(Grid(Towns), "d v").Replace(Towns[0], Towns[1], new("Bath", 94, "England"), Towns[2]).MarkedItems); // another one is between them
        Assert.Empty(Pressed(Grid(Towns), "d v").Replace(Towns[0], Towns[1], Towns[3]).MarkedItems);
        Assert.Equal("Leeds Cardiff", Names(Pressed(Grid(Towns), "d v").Remove(Towns[0]).MarkedItems));
    }

    // ---------- in a form, a dialog and a window with other parts ----------

    [Fact]
    public void In_a_form_the_marked_rows_hold_the_cursor_in_the_table()
    {
        DataGrid<Town> grid = Grid(Towns);
        string seen = string.Empty;
        string? name = null;
        UI.Test(() => name = new Form("Trip").Question("town", grid).Text("name", "Name").Ask().Text("name"), keys => keys
            .Press(ConsoleKey.End, with: Shift).Press(Down, with: Shift).Look(window => seen = window.Text + Names(grid.MarkedItems)).Press(ConsoleKey.C, with: Control)
            .Look(window => Assert.DoesNotContain("Ctrl+C copy", window.Text)).Enter().Type("Ann").Enter().Enter(), height: 24);
        Assert.Contains("Ctrl+C copy", seen);
        Assert.EndsWith("London Leeds Cardiff York Derry", seen);
        Assert.Equal("Ann", name);
    }

    [Fact]
    public void Another_part_of_the_window_takes_the_mark_away()
    {
        DataGrid<Town> grid = Grid(Towns);
        InAWindow(new Stack(grid, new TextBox("Name")), keys => keys
            .Press(Down, with: Shift).See("2 marked").See("Ctrl+C copy").Tab().Look(window => Assert.DoesNotContain("marked", window.Text)).Press(ConsoleKey.F12));
        Assert.Empty(grid.MarkedItems);
    }

    // ---------- how it looks ----------

    [Fact]
    public void Every_look_shows_which_rows_are_marked()
    {
        foreach (TableStyle table in TableStyles.All)
        {
            foreach (SelectStyle list in SelectStyles.All)
            {
                string look = Look(Pressed(Grid(Towns).Style(table).Style(list), "d v v"), 70);
                Assert.True(look.Split('\n').Count(line => line.Contains('[')) >= 2, look); // the row with the cursor can be filled instead
                Assert.DoesNotContain("[London", look);
                Assert.DoesNotContain("[Derry", look);
            }
        }
    }

    [Fact]
    public void Nothing_fails_at_any_width()
    {
        foreach (int width in new[] { 1, 2, 5, 8, 12, 20, 24, 40, 80, 200 })
        {
            string look = Look(Pressed(Grid(Towns.Append(new Town("日本の町", 5, "日本"))), "v v"), width);
            if (width >= 20) Assert.Contains("[London", look);
        }
    }

    [Theory]
    [InlineData(ColorMode.Ansi16)]
    [InlineData(ColorMode.None)]
    public void With_few_colors_the_marked_rows_are_reversed(ColorMode colors)
    {
        List<List<TextSegment>> rows = PlainText.Draw(colors, () => Pressed(Grid(Towns), "d v").RowsFor(40), asked: true);
        string marked = string.Join(" ", rows.Where(row => row.Exists(part => part.Style.IsReverse)).Select(row => string.Concat(row.Select(part => part.Text)).Trim(' ', '❯').Split(' ')[0]));
        Assert.Equal("Leeds Cardiff", marked);
    }
}
