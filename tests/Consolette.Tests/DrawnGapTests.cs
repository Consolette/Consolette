using System.Diagnostics;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Small gaps in what is drawn: values that are no numbers, parts that hid their rows, shapes that vanished.</summary>
public sealed class DrawnGapTests : IDisposable
{
    private readonly bool _plain = UI.Plain;

    public void Dispose() => UI.Plain = _plain;

    // ------------------------------------------------------------------ values

    [Fact]
    public void A_duration_that_is_no_number_says_so()
    {
        Assert.Equal("Average NaN s", UI.Markup($"Average {0.0 / 0:duration}").ToText());
        Assert.Equal("Infinity s", UI.Markup($"{1.0 / 0:duration}").ToText());
        Assert.Equal("-Infinity s", UI.Markup($"{-1.0f / 0:duration}").ToText());
        Assert.Equal("Average\n───────\n  NaN s", new Table().Column("Average", c => c.Duration()).Row(double.NaN).ToText(40));
        Assert.Equal("11,574,074 days", UI.Markup($"{1e12:duration}").ToText()); // more than a TimeSpan can hold
        Assert.Equal("-11,574,074 days", UI.Markup($"{-1e12:duration}").ToText());
        Assert.Equal("1.16e15 days", UI.Markup($"{1e20:duration}").ToText());
        Assert.Equal("1 min 30 s", UI.Markup($"{90:duration}").ToText());
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void A_card_does_not_guess_a_change(double change)
    {
        Shown.Is("""
            ╭─ Sales ──────────╮
            │ 5  –             │
            ╰──────────────────╯
            """, new StatCard("Sales", 5).Change(change), 40);
        string colors = new StatCard("Sales", 5).Change(change).ToAnsi(40);
        Assert.Equal(colors, new StatCard("Sales", 5).Change(change, downIsGood: true).ToAnsi(40));
        Assert.DoesNotContain(StyleSequence.For(UI.Theme.Error, ColorMode.TrueColor).Sequence, colors, StringComparison.Ordinal);
        UI.Plain = true;
        Assert.DoesNotContain("NaN", new StatCard("Sales", 5).Change(change).ToText(40), StringComparison.Ordinal);
        Assert.DoesNotContain("Infinity", new StatCard("Sales", 5).Change(change).ToText(40), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ areas

    private static Split Servers() => new Split("head", "list").Show("head", "Servers").Show("list", new Stack("api-1", "api-2", "db-1", "db-2", "db-3"));

    [Fact]
    public void Areas_inside_of_areas_hide_nothing_when_nothing_limits_the_height()
    {
        const string expected = """
            Servers
            ────────────────────────
            api-1
            api-2
            db-1
            db-2
            db-3
            ────────────────────────
            5 servers
            """;
        Shown.Is(expected, new Split("body", "foot").Show("body", Servers()).Show("foot", "5 servers"), 24);
        Shown.Is(expected, new Split("body", "foot").Area("body", a => a.Rows("head", "list"))
            .Show("head", "Servers").Show("list", new Stack("api-1", "api-2", "db-1", "db-2", "db-3")).Show("foot", "5 servers"), 24);
    }

    [Fact]
    public void Areas_find_their_height_through_other_components_too()
    {
        UiComponent tall = new Stack([.. Enumerable.Range(1, 9).Select(i => (UiComponent)$"row {i}")]);
        UiComponent[] nested =
        [
            new Split("body", "foot").Show("body", new Pane(Servers())).Show("foot", "5 servers"),
            new Grid().Row(Servers(), tall),
            new Grid().Columns("*", "*").Row(new Pane(Servers()), tall),
            Split.Columns("left", "right").Show("left", Servers()).Show("right", tall),
            new Columns(new Pane(Servers()), new Pane(tall)).SameHeight(),
            new TabBar().Add("One", new Split("a", "b").Show("a", Servers()).Show("b", "end")),
            new Pane(Servers()).Height(12),
            new Split("body", "foot").Show("body", new Split("a", "b").Show("a", Servers()).Show("b", "x")).Show("foot", "y"),
        ];
        foreach (UiComponent one in nested)
        {
            string text = one.ToText(60);
            Assert.DoesNotContain("more rows", text, StringComparison.Ordinal);
            Assert.Contains("db-3", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Areas_in_any_order_show_all_their_rows()
    {
        var random = new Random(7);
        for (int round = 0; round < 150; round++)
        {
            int count = 0;
            string text = Nested(random, 4, ref count).ToText(100);
            for (int i = 0; i < count; i++) Assert.True(text.Contains($"<{i}>", StringComparison.Ordinal), $"{round}: {i} is missing in\n{text}");
        }

        static UiComponent Nested(Random random, int depth, ref int count)
        {
            if (depth == 0 || random.Next(4) == 0)
            {
                var rows = new UiComponent[random.Next(1, 6)];
                for (int i = 0; i < rows.Length; i++) rows[i] = $"<{count++}>";
                return new Stack(rows);
            }

            UiComponent one = Nested(random, depth - 1, ref count), two = Nested(random, depth - 1, ref count);
            return random.Next(7) switch
            {
                0 => new Pane(new Stack(one, two)),
                1 => new Grid().Row(one, two),
                2 => new Columns(one, two).SameHeight(),
                3 => new Pane(Split.Columns("a", "b").Show("a", one).Show("b", two)),
                4 => Split.Columns("a", "b").Show("a", one).Show("b", two),
                _ => new Split("a", "b").Style(SplitStyles.All[random.Next(SplitStyles.All.Count)]).Show("a", one).Show("b", two),
            };
        }
    }

    [Fact]
    public void A_real_limit_still_shares_the_height()
    {
        string[] rows = new Pane(Servers()).Height(8).ToText(30).Split('\n');
        Assert.Equal(8, rows.Length);
        Assert.Contains("more rows", string.Join('\n', rows), StringComparison.Ordinal);

        // A window keeps its areas where they are, whatever stands in them.
        List<List<TextSegment>> window = Servers().Fill(24, 11);
        Assert.StartsWith("─", window[5][0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_row_is_no_error()
    {
        string[] tags = [];
        Assert.Equal(string.Empty, new Grid().Row([.. tags.Select(tag => (UiComponent)tag)]).ToText(40));
        Assert.Equal(string.Empty, new Grid().Row([]).Row([]).ToText(40));
        Assert.Equal((0, 0), new Grid().Row([]).Measure(40));
        foreach (GridStyle style in GridStyles.All) _ = new Grid().Row([]).Style(style).ToText(40);
        foreach (GridStyle style in GridStyles.All) _ = new Grid().Row([]).Row("a").Row([]).Style(style).ToText(40);
        _ = new Grid().Columns("*", 5).Row([]).ToText(40);
    }

    // ------------------------------------------------------------------ names

    [Fact]
    public void A_line_break_in_a_name_becomes_a_blank()
    {
        Shown.Is("╭────────────╮\n│ x          │\n╰─ two rows ─╯", new Pane("x").Footer("two\nrows"), 40);
        Assert.Contains("─ two rows ─", new Pane("x").Footer("two\r\nrows").ToText(40), StringComparison.Ordinal);
        Shown.Is("q quit now", new KeyHelp(("q", "quit\nnow")), 40);
        Shown.Is("page up go", new KeyHelp(("page\nup", "go")).ShowAll(), 40);
        Assert.StartsWith(" first tab   b", new TabBar("first\ntab", "b").ToText(40), StringComparison.Ordinal);
        Assert.Contains("12 EUR ", new StatCard("Price", "12\nEUR").ToText(40), StringComparison.Ordinal);
    }

    [Fact]
    public void Words_of_a_name_never_stick_together()
    {
        const string Name = "two\nrows";
        UiComponent[] all =
        [
            new BarChart().Series(Name, "x").Add("a", 3, 4), new BarChart().Add(Name, 3), new LineChart().Add(Name, 1.0, 2.0).Labels(Name, "b"),
            new ScatterChart().Add(Name, (1, 2), (3, 4)), new ColumnChart().Add(Name, 3), new ShareChart().Add(Name, 3), new Gauge(Name, 4),
            Heatmap.From(new double[,] { { 1, 2 }, { 3, 4 } }).Rows(Name, "r").Columns(Name, "c"), new Sparkline([1, 2]).Label(Name),
            new BulletList(Name, "b").Marks(Name), new Timeline().Add(Name, Name), new Split("a", "b").Area("a", a => a.Title(Name)),
            new Section(Name, "content"), new Canvas(20, 6).Text(1, 1, Name), new Pane("x").Title(Name).Footer(Name), new Rule(Name),
            new TabBar(Name, "b"), new KeyHelp((Name, Name)), new Badge(Name, Name), new Chips(Name), new Steps(Name, "b"), new StatusBar().Left(Name),
        ];
        foreach (bool plain in new[] { false, true })
        {
            UI.Plain = plain;
            foreach (UiComponent one in all) Assert.DoesNotContain("tworows", one.ToText(50), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Codes_in_the_name_of_a_tab_take_no_room()
    {
        var bar = new TabBar("\x1b[31mred\x1b[0m", "b");
        Assert.Equal(new TabBar("red", "b").ToText(9), bar.ToText(9));
        Assert.Equal("\x1b[31mred\x1b[0m", bar.SelectedTab); // the program finds its own name again
        Assert.Equal(1, new TabBar("a", "two\nrows").Select("two\nrows").SelectedIndex);
    }

    // ------------------------------------------------------------------ tabs

    [Fact]
    public void Folder_tabs_never_lose_their_right_corner()
    {
        var bar = new TabBar("Sales", "Stock", "Orders").Select(2).Style(TabBarStyles.Folder);
        Shown.Is(string.Join('\n',
            "                ╭────────╮",
            " Sales   Stock  │ Orders │",
            "────────────────╯        ╰"), bar, 26);
        Shown.Is(string.Join('\n',
            "          ╭────────╮",
            "‹  Stock  │ Orders │",
            "──────────╯        ╰─────"), bar, 25);
        foreach (TabBarStyle style in TabBarStyles.All)
        {
            for (int selected = 0; selected < 3; selected++)
            {
                for (int width = 15; width < 40; width++)
                {
                    string text = new TabBar("Sales", "Stock", "Orders").Select(selected).Style(style).ToText(width);
                    Assert.False(text.Contains('…'), $"{selected} at {width}:\n{text}");
                    if (style.Shape == TabShape.Folder) Assert.Equal(2, text.Split('\n')[1].Count(c => c == (style.Ascii ? '|' : '│')));
                }
            }
        }
    }

    // ------------------------------------------------------------------ many items

    [Fact]
    public void Many_columns_are_quick()
    {
        UiComponent[] names = [.. Enumerable.Range(0, 8000).Select(i => (UiComponent)$"name{i}")];
        _ = new Columns(names[..100]).ToText(120);
        var clock = Stopwatch.StartNew();
        string text = new Columns(names).ToText(120);
        Assert.True(clock.ElapsedMilliseconds < 1500, $"{clock.ElapsedMilliseconds} ms"); // it was 3 to 7 seconds
        Assert.Contains("name7999", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Columns_break_at_the_same_places_as_before()
    {
        Shown.Is("one  two\n\nthree\n\nfour", new Columns("one", "two", "three", "four"), 10);
        foreach (ColumnsStyle style in ColumnsStyles.All)
        {
            var random = new Random(4);
            for (int round = 0; round < 60; round++)
            {
                UiComponent[] items = [.. Enumerable.Range(0, random.Next(1, 14)).Select(_ => (UiComponent)new string('x', random.Next(1, 30)))];
                int width = random.Next(1, 90);
                Assert.True(RowKit.Widest(new Columns(items).Style(style).RowsFor(width)) <= width);
            }
        }
    }

    // ------------------------------------------------------------------ drawings

    [Fact]
    public void Shapes_much_larger_than_the_canvas_are_still_there()
    {
        string full = new Canvas(10, 4).Disc(5, 5, 9000, UiColor.Red).ToText(20);
        Assert.Equal(20, full.Count(c => c != '\n' && c != ' ') / full.Split('\n').Length * 2);
        Assert.Equal(full, new Canvas(10, 4).Disc(5, 5, 100_000, UiColor.Red).ToText(20));
        Assert.Equal(full, new Canvas(10, 4).Disc(5, 5, int.MaxValue, UiColor.Red).ToText(20));
        Assert.Equal(new Canvas(20, 8).Line(-49_000, 0, 49_020, 7).ToText(20), new Canvas(20, 8).Line(-60_000, 0, 60_020, 7).ToText(20));
        Assert.Equal(new Canvas(20, 8).Rect(2, 2, 2000, 2000).ToText(20), new Canvas(20, 8).Rect(2, 2, 200_000, 200_000).ToText(20));
        Assert.Equal(new Canvas(20, 8).Line(10, -5, 10, 20).ToText(20), new Canvas(20, 8).Line(10, int.MinValue, 10, int.MaxValue).ToText(20));
        Assert.NotEqual(new Canvas(20, 8).ToText(20), new Canvas(20, 8).Circle(100_010, 4, 100_000).ToText(20));
        Assert.Equal(new Canvas(20, 8).ToText(20), new Canvas(20, 8).Line(-10, -10, -1000, 500_000).Disc(-500, 4, 300).Circle(5, 5, 90_000).ToText(20));
    }

    [Fact]
    public void A_very_steep_curve_goes_through_the_whole_canvas()
    {
        Func<double, double> steep = x => 200_000 * (x - 5) + 4;
        Assert.Equal(new Canvas(11, 8).Curve(x => 90_000 * (x - 5) + 4).ToText(20), new Canvas(11, 8).Curve(steep).ToText(20));
        Assert.Equal(new Canvas(11, 8).ToText(20), new Canvas(11, 8).Curve(x => x < 5 ? -1e9 : 1e9).ToText(20)); // no line where there is no value
    }

    [Fact]
    public void Large_shapes_are_quick()
    {
        _ = new Canvas(40, 20).Disc(20, 10, 5).ToText(40);
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < 20; i++) new Canvas(40, 20).Disc(20, 10, 9000).Line(-49_000, 0, 49_000, 19).Circle(9000, 10, 9000).ToText(40);
        Assert.True(clock.ElapsedMilliseconds < 1000, $"{clock.ElapsedMilliseconds} ms");
    }

    // ------------------------------------------------------------------ colors

    [Fact]
    public void Colored_words_can_be_read_on_a_selected_row()
    {
        foreach (UiTheme theme in UiThemes.All)
        {
            // With 16 colors only the theme that is made of them can promise it.
            ColorMode[] modes = theme.Name == "Classic" ? [ColorMode.Ansi16, ColorMode.Ansi256, ColorMode.TrueColor] : [ColorMode.Ansi256, ColorMode.TrueColor];
            foreach (ColorMode mode in modes)
            {
                foreach (UiStyle style in new[] { theme.TextStyle, theme.AccentStyle, theme.SuccessStyle, theme.WarningStyle, theme.ErrorStyle, theme.InfoStyle, theme.MutedStyle })
                {
                    UiStyle selected = style.OnSelection(theme);
                    if (selected.Foreground.Kind == ColorKind.None || selected.Background.Kind == ColorKind.None) continue;
                    double contrast = UiTheme.Contrast(selected.Foreground.Adapt(mode), selected.Background.Adapt(mode));
                    Assert.True(contrast >= (mode == ColorMode.Ansi256 ? 1.9 : 3), $"{theme.Name} in {mode}: {selected.Foreground} has {contrast:0.0}");
                }
            }
        }
    }

    [Fact]
    public void A_marked_line_of_code_can_be_read_with_16_colors()
    {
        using var scope = ThemeManager.Use(UiThemes.Classic);
        string code = new CodeBlock("var busy = true;\nvar free = 1;", "csharp").Highlight(1).ToAnsi(40, ColorMode.Ansi16);
        Assert.DoesNotContain("94;44", code, StringComparison.Ordinal); // blue on blue
        Assert.Contains("\x1b[0;97;44m", code, StringComparison.Ordinal);
        Assert.Contains("94", code.Split('\n')[2], StringComparison.Ordinal); // the other lines keep their colors
    }
}
