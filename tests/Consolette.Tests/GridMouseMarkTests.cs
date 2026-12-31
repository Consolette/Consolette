using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>The mouse marks rows of a table with its button down.</summary>
public sealed class GridMouseMarkTests
{
    private const ConsoleModifiers Shift = ConsoleModifiers.Shift, Control = ConsoleModifiers.Control;

    private sealed record Town(string Name, int People, string Country);

    private static readonly Town[] Towns =
        [new("London", 8900, "England"), new("Leeds", 790, "England"), new("Cardiff", 370, "Wales"), new("York", 210, "England"), new("日本の町", 85, "日本")];

    private static readonly Town[] Many = [.. Enumerable.Range(1, 300).Select(i => new Town($"n{i}.", i, "England"))];

    private static DataGrid<Town> Grid(params IEnumerable<Town> towns) => new("Towns", towns);

    private static string Names(IEnumerable<Town> towns) => string.Join(" ", towns.Select(town => town.Name));

    /// <summary>A window with the mouse. Its row of keys is not there, so a click cannot hit one of them.</summary>
    private static void Try(UiComponent page, Action<UiKeys> keys, int width = 60, int height = 14) =>
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => page, own => own.On("F12", "leave", own.Close).ShowKeys(false));
        }), keys, width, height);

    /// <summary>What is marked now, as names of the towns.</summary>
    private static UiKeys Has(UiKeys keys, DataGrid<Town> grid, string marked) => keys.Look(_ => Assert.Equal(marked, Names(grid.MarkedItems)));

    [Theory]
    [InlineData("Leeds", "York", "Leeds Cardiff York", "York")]
    [InlineData("York", "Leeds", "Leeds Cardiff York", "Leeds")]
    [InlineData("8900", "Wales", "London Leeds Cardiff", "Cardiff")] // the whole row can be pressed
    [InlineData("York", "日本", "York 日本の町", "日本の町")]
    [InlineData("Leeds", "790", "", "Leeds")] // the pointer has not left the row, so it is a click
    public void The_mark_goes_from_the_row_that_was_pressed_to_the_pointer(string from, string to, string marked, string current)
    {
        foreach (int width in new[] { 20, 60, 80, 200 })
        {
            if (width == 20 && to == "Wales") continue; // this column has no room there
            DataGrid<Town> grid = Grid(Towns);
            Try(grid, keys => Has(keys.Drag(from, to), grid, marked).Look(_ => Assert.Equal(current, grid.CurrentItem!.Name)).Leave(), width);
        }
    }

    /// <summary>The program was busy, so all of it waits: the press, the way of the mouse and the wish of a browser to copy.</summary>
    [Fact]
    public void Rows_that_were_marked_while_the_program_worked_are_copied()
    {
        DataGrid<Town> grid = Grid(Towns);
        var keys = new StreamKeys();
        using var codes = new MemoryStream();
        var terminal = new RemoteTerminal(codes, keys, () => (60, 14), ColorMode.TrueColor, new TerminalInfo { CanCopy = true });
        bool isFirst = true;
        UI.RunIn(terminal, terminal, null, () => UI.FullScreen(() =>
        {
            if (!isFirst) return grid;
            isFirst = false;
            string[] rows = grid.ToText(60).Split('\n');
            int from = Array.FindIndex(rows, row => row.Contains("Leeds")) + 1, to = Array.FindIndex(rows, row => row.Contains("York")) + 1;
            keys.Take(Encoding.ASCII.GetBytes($"\e[<0;4;{from}M\e[<32;4;{from + 1}M\e[<32;4;{to}M\e[<0;4;{to}m"), whole: true);
            keys.Copy(cuts: false);
            keys.Take("\e[17~"u8, whole: true);
            return grid;
        }, own => own.Mouse().On("F6", "close", own.Close)));
        Assert.Contains(Convert.ToBase64String("Leeds\t790\tEngland\nCardiff\t370\tWales\nYork\t210\tEngland"u8), Encoding.UTF8.GetString(codes.ToArray()));
    }

    [Fact]
    public void It_can_turn_around_and_goes_on_beside_the_table()
    {
        DataGrid<Town> grid = Grid(Towns);
        Try(grid, keys =>
        {
            Has(keys.Down("Cardiff"), grid, string.Empty);
            Has(keys.To("York"), grid, "Cardiff York");
            Has(keys.To("London"), grid, "London Leeds Cardiff");
            Has(keys.To("Leeds"), grid, "Leeds Cardiff");
            Has(keys.To("Cardiff"), grid, "Cardiff"); // back at the first one, which stays marked
            Has(keys.To(59, 6), grid, "Cardiff York");
            Has(keys.Release().To("London"), grid, "Cardiff York"); // the button is up
            keys.Leave();
        });
    }

    [Fact]
    public void What_was_marked_is_copied_and_a_click_takes_the_mark_away()
    {
        DataGrid<Town> grid = Grid(Towns);
        var notes = new TextBox("Notes");
        Try(new Stack(grid, notes), keys => Has(keys
            .Drag("Leeds", "Cardiff").See("2 marked").Press(ConsoleKey.C, with: Control).See("2 rows copied").Tab().Press(ConsoleKey.V, with: Control)
            .Look(_ => Assert.Equal("Leeds 790 England Cardiff 370 Wales", notes.Text)).Drag("London", "Leeds"), grid, "London Leeds").Click("York")
            .Look(window => Assert.DoesNotContain("marked", window.Text)).Leave());
    }

    [Fact]
    public void What_was_said_about_a_copy_goes_with_the_next_click_or_mark()
    {
        DataGrid<Town> grid = Grid(Towns);
        void Copy(UiKeys keys) => keys.Drag("Leeds", "York").Press(ConsoleKey.C, with: Control).See("3 rows copied");
        Try(grid, keys =>
        {
            Copy(keys);
            keys.Click("Leeds").Look(window => Assert.DoesNotContain("copied", window.Text)).Wait(1); // else the next press is the second one of two
            Copy(keys);
            keys.Drag("York", "Cardiff").See("2 marked").Leave(); // the cursor stood on this row, so the press alone changed nothing
        });
    }

    [Fact]
    public void A_click_whose_pointer_moves_a_little_stays_a_click()
    {
        Town? taken = null;
        DataGrid<Town> grid = Grid(Towns).OnAnswer(town => taken = town);
        Try(grid, keys => Has(keys.Down("Leeds").To("eeds").Release().Down("Leeds"), grid, string.Empty).Look(_ => Assert.Equal("Leeds", taken?.Name)).Leave());
        taken = null;
        Try(grid, keys => keys.Down("Leeds").To("York").Release().Click("Leeds").Look(_ => Assert.Null(taken)).Leave());
    }

    [Fact]
    public void Shift_and_a_click_mark_from_the_cursor()
    {
        DataGrid<Town> grid = Grid(Towns);
        Try(grid, keys =>
        {
            Has(keys.Click("Leeds").Down("York", Shift), grid, "Leeds Cardiff York");
            Has(keys.To("Cardiff"), grid, "Leeds Cardiff");
            Has(keys.Release().Down("London", Shift), grid, "London Leeds");
            keys.Release().Leave();
        });
    }

    [Theory]
    [InlineData(20)]
    [InlineData(80)]
    [InlineData(200)]
    public void Above_and_below_the_rows_the_table_scrolls_with_the_pointer(int width)
    {
        DataGrid<Town> grid = Grid(Many);
        Try(grid, keys =>
        {
            Has(keys.Down("n9.").To(5, 13), grid, "n9. n10. n11."); // the last row of the table has the 10
            Has(keys.To(5, 13).To(5, 13).See("n13.").Look(window => Assert.DoesNotContain("n3.", window.Text)), grid, "n9. n10. n11. n12. n13.");
            Has(keys.To("n6."), grid, "n6. n7. n8. n9.");
            Has(keys.To(5, 1).See("n2."), grid, "n2. n3. n4. n5. n6. n7. n8. n9."); // the heads of the columns are two rows above the first one
            Has(keys.To(5, 0).To(5, 0).To(5, 0).Release().See("n1."), grid, "n1. n2. n3. n4. n5. n6. n7. n8. n9.");
            keys.Leave();
        }, width);
    }

    [Fact]
    public void A_table_that_was_scrolled_marks_the_rows_that_are_seen()
    {
        DataGrid<Town> grid = Grid(Many);
        Try(grid, keys => Has(keys.Press(ConsoleKey.End).Drag("n296.", "n298."), grid, "n296. n297. n298.").Leave());
    }

    [Fact]
    public void The_check_mark_of_the_pressed_row_is_as_before()
    {
        MultiDataGrid<Town> grid = new MultiDataGrid<Town>("Towns", Towns).Preselect(Towns[1]);
        Try(grid, keys => keys.Down("York").Look(_ => Assert.Equal("Leeds York", Names(grid.SelectedItems))).To("Cardiff").Look(_ => Assert.Equal(("Leeds", "Cardiff York"), (Names(grid.SelectedItems), Names(grid.MarkedItems))))
            .Release().Space().Look(_ => Assert.Equal("Leeds Cardiff York", Names(grid.SelectedItems)))
            .Click("London").Look(_ => Assert.Equal("London Leeds Cardiff York", Names(grid.SelectedItems)))
            .Click("York").Look(_ => Assert.Equal("London Leeds Cardiff", Names(grid.SelectedItems))).Leave());
    }

    [Fact]
    public void At_the_most_rows_a_press_that_changed_nothing_is_not_taken_back()
    {
        MultiDataGrid<Town> grid = new MultiDataGrid<Town>("Towns", Towns).Max(1).Preselect(Towns[1]);
        Try(grid, keys => keys.Drag("York", "Cardiff").Look(_ => Assert.Equal(("Leeds", "Cardiff York"), (Names(grid.SelectedItems), Names(grid.MarkedItems)))).Leave());
    }

    [Fact]
    public void A_table_that_does_something_after_a_click_does_it_once()
    {
        var clicked = new List<string>();
        DataGrid<Town> grid = Grid(Towns).OnClick(town => clicked.Add(town.Name));
        Try(grid, keys => Has(keys.Drag("Leeds", "York"), grid, "Leeds Cardiff York").Down("London", Shift).Release().Leave());
        Assert.Equal(["Leeds"], clicked);
    }

    [Fact]
    public void In_every_look_the_pointer_can_go_over_the_lines_between_the_rows()
    {
        foreach (TableStyle style in TableStyles.All)
        {
            DataGrid<Town> grid = Grid(Towns).Style(style);
            Try(grid, keys => Has(keys.Down("London").To(4, 6).To("Cardiff").Release(), grid, "London Leeds Cardiff").Leave(), 60, 20);
        }
    }

    [Fact]
    public void The_menu_of_a_marked_row_is_for_all_of_them()
    {
        string seen = string.Empty;
        DataGrid<Town> grid = Grid(Towns);
        grid.OnMenu((menu, town) => menu.Add($"Remove {town.Name}", () => seen += Names(grid.MarkedItems) + "|"));
        Try(grid, keys =>
        {
            Has(keys.Drag("Leeds", "York").RightClick("Cardiff").See("Remove Cardiff").Enter(), grid, "Leeds Cardiff York");
            Has(keys.RightClick("London").See("Remove London").Enter(), grid, string.Empty).Leave();
        });
        Assert.Equal("Leeds Cardiff York||", seen);
    }

    [Fact]
    public void In_a_form_and_in_a_dialog_it_works_too()
    {
        DataGrid<Town> grid = Grid(Towns);
        var form = new Form().Text("name", "Name").Question("town", grid);
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => "below", own => own.On("F5", "ask", () => new Dialog("Trip").Show(form).Button("Save").Cancel("Leave").Ask()).On("F12", "leave", own.Close));
        }), keys =>
        {
            keys.Press(ConsoleKey.F5).Click("London").Wait(1); // without the cursor it is one line
            Has(keys.Drag("8900", "Cardiff"), grid, "London Leeds Cardiff");
            Has(keys.Press(ConsoleKey.C, with: Control).See("Trip").See("3 rows copied"), grid, string.Empty);
            Has(keys.Drag("Leeds", "York").Escape().See("Trip"), grid, string.Empty).Escape().Leave();
        }, 70, 24);
    }

    [Fact]
    public void A_program_with_a_loop_of_its_own_gets_it_with_Use()
    {
        DataGrid<Town> grid = Grid(Towns);
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            while (true)
            {
                screen.Show(() => grid);
                ConsoleKeyInfo key = screen.ReadKey();
                if (key.Key == ConsoleKey.F12) return;
                screen.Use(key);
            }
        }), keys => Has(keys.Press(ConsoleKey.DownArrow).Drag("Leeds", "York"), grid, "Leeds Cardiff York").Press(ConsoleKey.C, with: Control).See("3 rows copied").Leave(), 60, 14);
    }
}
