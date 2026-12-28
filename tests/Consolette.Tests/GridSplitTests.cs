using Xunit;

namespace Consolette.Tests;

/// <summary>Grid and Split, and how the other containers fill an area.</summary>
public sealed class GridSplitTests
{
    private static Grid Servers() => new Grid().Row("Name", "Region", "CPU").Row("api-1", "London", "41.5").Row("worker-1", "語 Durham", "9");

    private static Split Screen() => new Split("head", "main", "foot")
        .Area("head", a => a.Size(1))
        .Area("main", a => a.Columns("menu", "body"))
        .Area("menu", a => a.Size(8))
        .Area("foot", a => a.Size(1))
        .Show("head", "Shop").Show("menu", "one\ntwo").Show("body", "text that is a little longer").Show("foot", "q quit");

    // ------------------------------------------------------------------ Grid

    [Fact]
    public void A_column_is_as_wide_as_it_needs()
    {
        Shown.Is("""
            Name      Region     CPU
            api-1     London     41.5
            worker-1  語 Durham  9
            """, Servers());
        Shown.Is("""
            Name      Region                  CPU
            api-1     London                  41.5
            worker-1  語 Durham               9
            """, Servers().Columns("auto", "*", 6), 40);
        Shown.Is("""
            Name      Region         CPU
            api-1     London        41.5
            worker-1  語 Durham        9
            """, Servers().Columns("auto", "12", GridColumn.Auto.Right()), 40);
    }

    [Fact]
    public void Shares_divide_what_is_left()
    {
        Shown.Is("""
            ╭───────╮  ╭─────────────────╮
            │ a     │  │ b               │
            │       │  │ c               │
            ╰───────╯  ╰─────────────────╯
            """, new Grid().Columns("1*", "2*").Row(new Pane("a"), new Pane("b\nc")), 30);
        // The same with the typed form.
        Assert.Equal(new Grid().Columns("1*", "2*").Row("a", "b").ToText(30), new Grid().Columns(GridColumn.Share(1), GridColumn.Share(2)).Row("a", "b").ToText(30));
    }

    [Fact]
    public void A_narrow_window_gives_one_column()
    {
        Shown.Is("""
            Name
            Region
            CPU

            api-1
            London
            41.5

            worker-1
            語 Durham
            9
            """, Servers(), 20);
        Shown.Is("""
            ╭─ Orders ─────────╮
            │ 1,420            │
            ╰──────────────────╯
            ╭─ Returns ────────╮
            │ 38               │
            ╰──────────────────╯
            """, new Grid().Columns("*", "*").Row(new Pane("1,420").Title("Orders"), new Pane("38").Title("Returns")), 20);
    }

    [Fact]
    public void Cells_over_several_columns()
    {
        Shown.Is("""
            ╭───────────────────────────────╮  b
            │ a                             │
            ╰───────────────────────────────╯
            one  two                           three
            alone in a row
            """, new Grid().Row(new Pane("a").Expand().Span(2), "b").Row("one", "two", "three").Row("alone in a row"), 40);
    }

    [Fact]
    public void Low_cells_stand_where_the_column_says() =>
        Shown.Is("""
            1
            2  mid
            3       low
            """, new Grid().Columns(GridColumn.Auto, GridColumn.Auto.Middle(), GridColumn.Auto.Bottom()).Row("1\n2\n3", "mid", "low"));

    [Fact]
    public void Grid_looks_and_gaps()
    {
        Shown.Is("""
            Name     │ Region    │ CPU
            ─────────┼───────────┼─────
            api-1    │ London    │ 41.5
            ─────────┼───────────┼─────
            worker-1 │ 語 Durham │ 9
            """, Servers().Style(GridStyles.Crossed));
        Shown.Is("""
            Name        Region       CPU

            api-1       London       41.5

            worker-1    語 Durham    9
            """, Servers().Gap(4, 1));
        Shown.Presets<GridStyle>(typeof(GridStyles), style => new Grid().Row("a", "b").Row("c", "d").Row("e", "f").Style(style));
    }

    [Fact]
    public void An_empty_grid_is_nothing_and_wrong_columns_are_told()
    {
        Shown.Is("", new Grid());
        Shown.Is("a", new Grid().Row().Row("a"));
        Shown.Is("one    two\nthree", new Grid().Cells(2, "one", "two", "three"));
        Shown.Is("one\ntwo\nthree", new Grid().Cells(0, "one", "two", "three")); // a number that was counted from a narrow window
        Shown.Is("one\ntwo\nthree", new Grid().Cells(-2, "one", "two", "three"));
        Assert.Throws<FormatException>(() => new Grid().Columns("wide"));
    }

    // ------------------------------------------------------------------ Split

    [Fact]
    public void Printed_a_split_is_as_high_as_its_content()
    {
        Shown.Is("""
            Shop
            ────────┬─────────────────────
            one     │ text that is a
            two     │ little longer
            ────────┴─────────────────────
            q quit
            """, Screen(), 30);
        Shown.Is("""
            Shop
            ──────────────
            one
            two
            ──────────────
            text that is a
            little longer
            ──────────────
            q quit
            """, Screen(), 14);
    }

    [Fact]
    public void With_a_height_it_fills_it()
    {
        Shown.Is("""
            Shop
            ────────┬─────────────────────
            one     │ text that is a
            two     │ little longer
                    │
                    │
                    │
            ────────┴─────────────────────
            q quit
            """, Screen().Height(9), 30);
        Shown.Is("""
            ╭─ App ──────────────────────────╮
            │ Shop                           │
            │ ────────┬───────────────────── │
            │ one     │ text that is a       │
            │ two     │ little longer        │
            │         │                      │
            │ ────────┴───────────────────── │
            │ q quit                         │
            ╰────────────────────────────────╯
            """, new Pane(Screen()).Title("App").Height(9), 34);
        foreach (int height in Enumerable.Range(1, 12)) Assert.Equal(height, Screen().Height(height).Measure(30).Height);
    }

    [Fact]
    public void A_hidden_area_gives_its_room_to_the_others()
    {
        Split screen = Screen().Height(6);
        screen["menu"].Hide();
        Shown.Is("""
            Shop
            ──────────────────────────────
            text that is a little longer

            ──────────────────────────────
            q quit
            """, screen, 30);
        screen["menu"].Show();
        Assert.Contains("two     │", screen.ToText(30));
        screen["body"].Show("new");
        Assert.Contains("one     │ new", screen.ToText(30));
    }

    [Fact]
    public void Shares_and_smallest_sizes()
    {
        Split parts = Split.Columns("a", "b", "c").Area("a", a => a.Share(2)).Area("c", a => a.Min(12)).Height(2);
        Assert.Contains("a  28 × 2", parts.ToText(60));
        Assert.Contains("b  13 × 2", parts.ToText(60));
        Assert.Contains("c  13 × 2", parts.ToText(60));
        // "c" keeps its smallest size, with the space beside the line.
        Assert.Contains("a  19 × 2", parts.ToText(44));
        Assert.Contains("c  11 × 2", parts.ToText(44));
    }

    [Fact]
    public void What_does_not_fit_into_an_area_is_told() =>
        Shown.Is("""
            1
            … 3 more rows
            ────────────────────
            x

            """, new Split("a", "b").Area("a", a => a.Size(2)).Show("a", "1\n2\n3\n4").Show("b", "x").Height(5), 20);

    private static Split Four() => new Split("a", "b", "c", "d").Area("a", x => x.Size(3).Show("AAA")).Area("b", x => x.Size(3).Show("BBB"))
        .Area("c", x => x.Show("CCC")).Area("d", x => x.Size(3).Show("DDD"));

    [Fact]
    public void An_area_without_a_row_disappears_with_one_of_its_lines()
    {
        Shown.Is("""
            AAA


            ────────────
            BBB


            ────────────
            DDD



            """, Four().Height(12), 12);
        Shown.Is("""
            AAA


            ────────────
            BBB


            ────────────
            CCC
            ────────────
            DDD


            """, Four().Height(13), 12);
        for (int height = 1; height < 20; height++)
        {
            string text = Four().Style(SplitStyles.Lines with { Frame = true }).Height(height).ToText(12);
            Assert.DoesNotContain("┬", text);
            Assert.DoesNotContain("┴", text);
        }
    }

    [Fact]
    public void In_a_low_window_an_area_without_a_row_disappears_too() =>
        UI.Test(() => UI.FullScreen(Four()), keys => keys.Look(window =>
        {
            Assert.Equal(2, window.Text.Split('\n').Count(row => row == new string('─', 12)));
            Assert.DoesNotContain("┬", window.Text);
        }).Type("q"), 12, 10);

    [Fact]
    public void An_area_without_a_column_disappears_with_one_of_its_lines() => Shown.Is("""
        AAA                 │ CCC
                            │
        """, Split.Columns("a", "b", "c").Area("a", x => x.Share(100).Show("AAA")).Area("b", x => x.Share(1).Show("B")).Area("c", x => x.Share(100).Show("CCC")).Height(2), 40);

    [Fact]
    public void Titles_stand_in_the_lines()
    {
        Split screen = new Split("a", "b").Area("a", a => a.Title("First")).Area("b", a => a.Title("Second")).Show("a", "1").Show("b", "2");
        Shown.Is("""
            ╭─ First ──────────────╮
            │ 1                    │
            ├─ Second ─────────────┤
            │ 2                    │
            ╰──────────────────────╯
            """, screen.Style(SplitStyles.Framed), 24);
        Shown.Presets<SplitStyle>(typeof(SplitStyles), style => Screen().Style(style));
    }

    [Fact]
    public void A_wrong_name_says_which_names_there_are()
    {
        var error = Assert.Throws<KeyNotFoundException>(() => new Split("head", "main")["hed"]);
        Assert.Contains("\"hed\"", error.Message);
        Assert.Contains("head, main", error.Message);
        Assert.Throws<ArgumentException>(() => new Split("a", "a"));
    }

    // ------------------------------------------------------------------ the other containers

    [Fact]
    public void Columns_of_the_same_height()
    {
        var pair = new Columns(new Pane("1\n2\n3"), new Pane("1"));
        Shown.Is("""
            ╭───╮  ╭───╮
            │ 1 │  │ 1 │
            │ 2 │  ╰───╯
            │ 3 │
            ╰───╯
            """, pair);
        Shown.Is("""
            ╭───╮  ╭───╮
            │ 1 │  │ 1 │
            │ 2 │  │   │
            │ 3 │  │   │
            ╰───╯  ╰───╯
            """, pair.SameHeight());
        Shown.Is("1\n2  x\n3", new Columns("1\n2\n3", "x").Middle());
        Shown.Is("1\n2\n3  x", new Columns("1\n2\n3", "x").Bottom());
    }

    [Fact]
    public void Stack_and_footer_have_sides()
    {
        Shown.Is("         a long line\n                   x", new Stack("a long line", "x").Align(TextAlignment.Right), 20);
        Shown.Is("""
            ╭─ T ────────╮
            │ x          │
            ╰──────── f ─╯
            """, new Pane("x").Title("T").Footer("f").FooterAt(TextAlignment.Right).Width(14).Expand());
    }

    [Fact]
    public void Live_gives_a_split_the_height_of_the_window()
    {
        Recording shown = UI.Test(() => UI.Live(live =>
        {
            live.Show(Screen());
            live.Show(Screen().Show("body", "done"));
        }), width: 30, height: 9);
        Assert.Equal("""
            Shop
            ────────┬─────────────────────
            one     │ done
            two     │
                    │
                    │
            ────────┴─────────────────────
            q quit
            """, shown.Text);
    }
}
