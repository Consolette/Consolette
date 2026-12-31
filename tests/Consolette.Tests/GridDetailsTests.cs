using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>The details of a row in the place of the table: in a low window, and for an entry that is longer than the window.</summary>
public sealed class GridDetailsTests
{
    private sealed record Entry(string Time, string Text, string Story);

    private static string Story(int lines) => string.Join("\n", Enumerable.Range(1, lines).Select(i => $"at Shop.Step{i}()"));

    private static readonly Entry[] Log = [new("08:31", "Order 1041 failed", Story(46)), new("08:32", "Order 1042 paid", "It was paid at once."), new("08:33", "Slow answer", Story(3))];

    private static DataGrid<Entry> Grid() => new DataGrid<Entry>("Log", Log).Column("Time", e => e.Time).Column("Text", e => e.Text).Details(e => e.Story);

    private const ConsoleModifiers Control = ConsoleModifiers.Control;

    private static void WindowIs(string expected, Recording window) =>
        Assert.Equal(expected.Replace("\r\n", "\n"), string.Join("\n", window.Text.Split('\n').Select(line => line.TrimEnd())));

    [Fact]
    public void In_a_low_window_Enter_shows_them_in_the_place_of_the_table() => UI.Test(() => Grid().Browse(), keys => keys
        .Look(w => WindowIs("""
            Log
              Time    Text
              ─────────────────────────
            ❯ 08:31   Order 1041 failed
              08:32   Order 1042 paid
              08:33   Slow answer

             1 of 3    Enter details   q close   / to filter
            """, w))
        .Enter().Look(w => WindowIs("""
            Log
            ── 08:31 ─────────────────────────────────────────
            at Shop.Step1()                                  ┃
            at Shop.Step2()                                  │
            at Shop.Step3()                                  │
            at Shop.Step4()                                  │
            at Shop.Step5()                                  │
             1–5 of 46  10 %    Esc back   Space next page
            """, w))
        .Escape().Down().Enter().Look(w => WindowIs("""
            Log
            ── 08:32 ─────────────────────────────────────────
            It was paid at once.




             1–1 of 1  100 %    / search   Esc back
            """, w))
        .Escape().See("❯ 08:32").Escape(), 50, 8);

    [Fact]
    public void A_long_entry_can_be_read_to_its_end()
    {
        // Below the table there is room for some rows, and beside it for some more.
        UI.Test(() => Grid().Browse(), keys => keys.See("── 08:31 ").See("… 40 more rows").See("Enter all details")
            .Enter().See("at Shop.Step16()").Look(w => Assert.DoesNotContain("Order 1041", w.Text))
            .Press(ConsoleKey.End).See("at Shop.Step46()").See("100 %").Escape().See("… 40 more rows").Escape(), 50, 20);
        UI.Test(() => Grid().Browse(), keys => keys.See("│ at Shop.Step1()").See("│ … 37 more rows").See("Enter all details")
            .Enter().Press(ConsoleKey.Spacebar, 5).See("at Shop.Step46()").Escape().See("❯ 08:31").Escape(), 100, 12);
    }

    [Fact]
    public void The_key_shows_more_and_more_and_then_nothing()
    {
        UI.Test(() => Grid().Browse(), keys => keys.See("… 40 more rows")
            .Enter().See("Esc back").Look(w => Assert.DoesNotContain("Order 1041", w.Text))
            .Enter().See("Order 1041").Look(w => Assert.DoesNotContain("Shop.Step", w.Text))
            .Enter().See("… 40 more rows").See("Order 1041").Escape().See("Order 1041").Look(w => Assert.DoesNotContain("Shop.Step", w.Text)).Escape(), 50, 20);
        // All of these have room, so there is nothing between them and nothing.
        UI.Test(() => Grid().Browse(), keys => keys.Down(2).See("│ at Shop.Step3()").See("Enter details")
            .Enter().See("Slow answer").Look(w => Assert.DoesNotContain("Shop.Step", w.Text)).Escape(), 100, 12);
    }

    [Fact]
    public void A_table_that_asks_takes_nothing_while_nobody_sees_it()
    {
        Entry? taken = null;
        UI.Test(() => taken = Grid().Ask(), keys => keys.See("Ctrl+D details").Down()
            .Press(ConsoleKey.D, with: Control).See("It was paid at once.").Look(w => Assert.DoesNotContain("take", w.Text))
            .Enter().See("❯ 08:32").See("Enter take").Look(_ => Assert.Null(taken))
            .Press(ConsoleKey.D, with: Control).See("It was paid at once.").Press(ConsoleKey.D, with: Control).See("❯ 08:32").Enter(), 56, 9);
        Assert.Equal("08:32", taken!.Time);
        UI.Test(() => Grid().Ask(), keys => keys.See("Ctrl+D all details").Press(ConsoleKey.D, with: Control).See("at Shop.Step16()").Escape().Enter(), 56, 20);
    }

    [Fact]
    public void Where_letters_are_commands_they_are_the_ones_of_a_long_text() => UI.Test(() => Grid().Filter(false).Ask(), keys => keys.See("d details")
        .Type("d").See("at Shop.Step1()").Type("d").Look(w => Assert.DoesNotContain("Step1()", w.Text)).Type("G").See("at Shop.Step46()").Type("g").See("at Shop.Step1()")
        .Type("q").See("Order 1041").Enter(), 50, 9);

    [Fact]
    public void A_text_is_looked_for_in_the_details_and_not_in_the_table()
    {
        UI.Test(() => Grid().Browse(), keys => keys.Enter().See("at Shop.Step1()")
            .Type("xy").See("at Shop.Step1()").Type("/step4").See("1 of 8").Enter().See("n next").Type("n").See("2 of 8")
            .Escape().Look(w => Assert.DoesNotContain("of 8", w.Text)).See("Esc back").Escape().See("1 of 3").Escape(), 50, 9);
        // The filter is still there afterwards.
        UI.Test(() => Grid().Browse(), keys => keys.Type("order").See("/order   2 of 3").Enter().See("at Shop.Step1()").Type("/step46").See("at Shop.Step46()")
            .Escape().Escape().See("/order   2 of 3").Escape().See("1 of 3").Escape(), 50, 9);
    }

    [Fact]
    public void A_pasted_text_goes_into_the_search_and_never_into_the_filter()
    {
        DataGrid<Entry> grid = Grid().ViewOnly();
        Assert.Contains("Order 1041", Shown());
        grid.Press(ConsoleKey.Enter);
        Assert.Contains("Step1()", Shown());
        Paste("step46");
        Assert.Contains("Step1()", Shown());
        grid.Type("/");
        Paste("step46");
        Assert.Contains("Step46()", Shown());
        grid.Press(ConsoleKey.Escape).Press(ConsoleKey.Escape);
        Assert.Contains("1 of 3", Shown());

        string Shown() => string.Join('\n', grid.Fill(50, 9).Select(row => string.Concat(row.Select(part => part.Text))));

        void Paste(string text)
        {
            KeyBurst.Paste = KeyBurst.NewPaste();
            foreach (char c in text) grid.HandleKey(new ConsoleKeyInfo(c, ConsoleKey.None, false, false, false));
            KeyBurst.End();
            grid.HandleKey(default); // the mark behind the text
        }
    }

    [Fact]
    public void The_list_of_all_keys_says_how_to_go_back() =>
        UI.Test(() => Grid().Browse(), keys => keys.Enter().Type("?").See("── Keys").See("Esc      back").Enter().See("at Shop.Step9()").Escape().Escape(), 50, 13);

    [Fact]
    public void In_a_window_of_the_program_the_last_line_names_the_keys()
    {
        DataGrid<Entry> grid = Grid().ViewOnly();
        var other = new TextBox("Name");
        Split screen = new Split("grid", "name").Area("name", a => a.Size(2)).Show("grid", grid).Show("name", other);
        UI.Test(() => UI.FullScreen(screen), keys => keys
            .Enter().See("at Shop.Step1()").See("/ search   Esc back").Look(w => Assert.DoesNotContain("Enter", w.Text))
            .Type("/step3").See("Enter go there").Enter().See("n next").Escape().See("Esc back")
            .Tab().Type("Ann").See("Ann").Tab().Look(_ => Assert.True(grid.IsFocused)) // two parts: the text is no third one
            .Escape().See("Order 1041").Type("q"), 80, 12);

        // The same where the details stand below the table.
        UI.Test(() => UI.FullScreen(new DataGrid<Entry>("Log", Log).Column("Time", e => e.Time).Column("Text", e => e.Text).ViewOnly()), keys => keys
            .Down().Look(w => Assert.DoesNotContain("Esc", w.Text)).Enter().See("── 08:32").See("Esc back").Escape().Look(w => Assert.DoesNotContain("── 08:32", w.Text)).Type("q"), 56, 20);
    }

    [Fact]
    public void A_row_that_is_read_stays_while_new_ones_come()
    {
        DataGrid<Entry> grid = Grid().Follow();
        UI.Test(() => grid.Browse(), keys => keys.See("❯ 08:33").Enter().See("at Shop.Step3()")
            .Look(_ => grid.Add(new Entry("08:34", "Order 1043 paid", "It took a while."))).Wait(0.2).See("at Shop.Step3()").See("── 08:33")
            .Escape().See("❯ 08:33").See("1 new row")
            .Look(_ => grid.Add(new Entry("08:35", "Order 1044 paid", "It took a while."))).Wait(0.2).See("❯ 08:35").Escape(), 50, 10);
    }

    [Fact]
    public void It_shows_new_values_of_the_row_at_the_same_place()
    {
        DataGrid<Entry> grid = Grid().Id(e => e.Time);
        UI.Test(() => grid.Browse(), keys => keys.Enter().Down(20).See("at Shop.Step21()")
            .Look(_ => grid.Replace(new Entry("08:30", "Start", "It begins."), Log[0] with { Story = Story(46).Replace("Shop", "Store") })).Wait(0.2).See("at Store.Step21()")
            .Escape().See("❯ 08:31").Escape(), 50, 10);
        // Without an Id nobody knows which row is which, so the one at this place counts.
        DataGrid<Entry> without = Grid();
        UI.Test(() => without.Browse(), keys => keys.Down().Enter().See("It was paid at once.")
            .Look(_ => without.Replace(Log[0], new Entry("08:32", "Order 1042 paid", "It was paid at last."))).Wait(0.2).See("It was paid at last.").Escape().Escape(), 50, 10);
    }

    [Fact]
    public void A_text_stays_when_the_program_takes_its_row_out()
    {
        int done = 0;
        DataGrid<Entry> grid = Grid().On("Ctrl+R", "retry", (_, _) => done++);
        UI.Test(() => grid.Browse(), keys => keys.Down().Enter().See("It was paid at once.").See("Ctrl+R retry")
            .Press(ConsoleKey.R, with: Control).Look(_ => Assert.Equal(1, done))
            .Look(_ => grid.Remove(Log[1])).Wait(0.2).See("It was paid at once.").See("── 08:32")
            .Press(ConsoleKey.R, with: Control).Look(_ => Assert.Equal(1, done)) // it is not done for the next row, which nobody sees
            .Escape().See("❯ 08:33").Press(ConsoleKey.R, with: Control).Look(_ => Assert.Equal(2, done)).Escape(), 56, 9);
    }

    [Fact]
    public void After_the_user_takes_out_the_row_that_is_read_the_table_is_back()
    {
        DataGrid<Entry> grid = Grid().On("Delete", "remove", (table, entry) => table.Remove(entry));
        UI.Test(() => grid.Browse(), keys => keys.Enter().See("at Shop.Step1()").Press(ConsoleKey.Delete).See("❯ 08:32").See("1 of 2").Escape(), 50, 9);
        Assert.Equal(2, grid.VisibleItems.Count);
    }

    [Fact]
    public void The_menu_of_the_row_opens_there_too()
    {
        string retried = "";
        UI.Test(() => Grid().OnMenu((menu, entry) => menu.Add("Retry", () => retried = entry.Time)).Browse(), keys => keys
            .Down().Enter().See("It was paid at once.").Press(ConsoleKey.F10, with: ConsoleModifiers.Shift).See("Retry").Enter().See("It was paid at once.").Escape().Escape(), 50, 12);
        Assert.Equal("08:32", retried);
    }

    [Fact]
    public void Marked_rows_are_still_marked_afterwards()
    {
        DataGrid<Entry> grid = Grid().ViewOnly();
        UI.Test(() => UI.FullScreen(grid), keys => keys.Press(ConsoleKey.DownArrow, with: ConsoleModifiers.Shift).See("2 marked")
            .Enter().See("It was paid at once.").Look(w => Assert.DoesNotContain("copy", w.Text)).Escape().See("2 marked").Escape().Type("q"), 50, 9);
        Assert.Empty(grid.MarkedItems);
    }

    [Fact]
    public void The_mouse_opens_and_scrolls_them() => UI.Test(() => UI.FullScreen(Grid().ViewOnly(), keys => keys.Mouse()), keys => keys
        .Click("Order 1041", times: 2).See("at Shop.Step1()").Wheel(5, 3).See("at Shop.Step8()").Look(w => Assert.DoesNotContain("Step1()", w.Text))
        .Click("Step8()").See("at Shop.Step8()").Escape().See("Order 1041").Type("q"), 50, 9);

    [Fact]
    public void Any_component_can_be_read_and_a_wide_one_moves_sideways()
    {
        var wide = new Table([.. Enumerable.Range(1, 12).Select(i => $"Column {i}")]);
        for (int i = 1; i <= 30; i++) wide.Row([.. Enumerable.Range(1, 12).Select(c => (object)(i * c))]);
        UI.Test(() => Grid().Details(_ => wide).Browse(), keys => keys.Enter().See("Column 1 ").See("columns 1–54 of 121").Right(20).See("Column 12").Press(ConsoleKey.End).See("360").Escape().Escape(), 56, 10);
        UI.Test(() => Grid().Details(e => new KeyValueList().Add("Written", e.Time)).Browse(), keys => keys.Enter().See("Written ··· 08:31").Escape().Escape(), 50, 9);
        UI.Test(() => Grid().Details(_ => null).Browse(), keys => keys.Enter().See("(no text)").Escape().Escape(), 50, 9);
        UI.Test(() => UI.Browse(Log), keys => keys.Enter().See("Time ···· 08:31").See("Story ··· at Shop.Step1()").Escape().Escape(), 50, 9); // all columns
    }

    [Fact]
    public void It_fits_into_every_window()
    {
        foreach (int width in new[] { 1, 2, 7, 20, 40, 100, 200 })
        {
            foreach (int height in new[] { 1, 2, 3, 4, 5, 9, 14, 40 })
            {
                DataGrid<Entry> grid = Grid().ViewOnly();
                Fits(); // the first picture says how much room there is
                foreach (ConsoleKey key in new[] { ConsoleKey.Enter, ConsoleKey.DownArrow, ConsoleKey.End, ConsoleKey.Enter, ConsoleKey.Enter, ConsoleKey.DownArrow, ConsoleKey.Enter, ConsoleKey.Escape })
                {
                    grid.Press(key);
                    Fits();
                }

                foreach (string text in new[] { "/step9", "\r", "?", "?" })
                {
                    foreach (char c in text) grid.HandleKey(new ConsoleKeyInfo(c, c == '\r' ? ConsoleKey.Enter : ConsoleKey.None, false, false, false));
                    Fits();
                }

                void Fits()
                {
                    var rows = grid.Fill(width, height);
                    Assert.InRange(rows.Count, 1, height);
                    Assert.All(rows, row => Assert.InRange(row.Columns(), 0, width));
                }
            }
        }
    }
}
