using System.Reflection;
using System.Text;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Helpers: a component as the text a reader sees.</summary>
internal static class Shown
{
    /// <summary>The rows at this width, without the spaces at the end.</summary>
    public static string Text(UiComponent component, int width = 60)
    {
        int height = component.Measure(width).Height;
        if (height == 0) return string.Empty;
        var buffer = ScreenBuffer.Create(width, height);
        component.RenderComponent(buffer, 0, 0, width, height);
        return string.Join("\n", Enumerable.Range(0, height).Select(y => Row(buffer, y)));
    }

    public static string Row(ScreenBuffer buffer, int y)
    {
        var text = new StringBuilder();
        for (int x = 0; x < buffer.Width; x++)
        {
            Cell cell = buffer.ReadCell(x, y);
            if (!cell.IsContinuation) text.Append(cell.Rune.Value == 0 ? " " : cell.Rune.ToString());
        }

        return text.ToString().TrimEnd();
    }

    /// <summary>Text and colors of every cell: two looks are different only when this is different.</summary>
    public static string Cells(UiComponent component, int width = 60)
    {
        int height = Math.Max(1, component.Measure(width).Height);
        var buffer = ScreenBuffer.Create(width, height);
        component.RenderComponent(buffer, 0, 0, width, height);
        var text = new StringBuilder();
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Cell cell = buffer.ReadCell(x, y);
                text.Append(cell.Rune.Value).Append(':').Append(cell.Style.GetHashCode()).Append(' ');
            }
        }

        return text.ToString();
    }

    public static void Is(string expected, UiComponent component, int width = 60) =>
        Assert.Equal(expected.Replace("\r\n", "\n"), Text(component, width));

    /// <summary>Checks that there are enough presets, that no two look the same and that the ASCII one is ASCII.</summary>
    public static void Presets<TStyle>(Type presets, Func<TStyle, UiComponent> build, int least = 6)
    {
        var all = presets.GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(TStyle))
            .Select(p => (p.Name, Style: (TStyle)p.GetValue(null)!)).ToList();
        Assert.True(all.Count >= least, $"{presets.Name} has {all.Count} presets");
        var listed = (IReadOnlyList<TStyle>)presets.GetProperty("All")!.GetValue(null)!;
        Assert.Equal(all.Count, listed.Count);

        var seen = new Dictionary<string, string>();
        foreach (var (name, style) in all)
        {
            string cells = Cells(build(style));
            Assert.False(seen.TryGetValue(cells, out string? twin), $"{presets.Name}.{name} looks like {twin}");
            seen[cells] = name;
        }

        string ascii = Text(build(all.Single(p => p.Name == "Ascii").Style));
        Assert.True(Ascii.IsValid(ascii), $"{presets.Name}.Ascii prints {string.Concat(ascii.Where(c => c > 127).Distinct())}");
    }
}

public sealed class ContainerTests
{
    private static readonly UiComponent[] Everything =
    [
        new Table("Name", "Region").Row("worker-1 with a long name", "London and Durham"),
        new BarChart().Add("api", 82).Add("worker", 45),
        new ColumnChart().Add("api", 82).Add("worker", 45),
        new ShareChart().Add("Static", 42).Add("Dynamic", 33),
        new LineChart().Add("CPU", 12, 80, 45).Add("Memory", 30, 31, 33).Limit(70, "limit"),
        new ScatterChart().Add("a", (1, 2), (3, 4)).Trend(),
        Heatmap.From(new double[,] { { 1, 2, 3 }, { 4, 5, 6 } }).Rows("a long name", "b"),
        Heatmap.Year(2026, d => d.Day),
        new Gauge("Disk", 72).Style(GaugeStyles.Arc),
        new BarChart().Series("a", "b").Add("api", 82, 12).Add("worker", 45, -5).Stacked(),
        Tree.From("shop", f => f, f => f == "shop" ? ["a folder with a long name", "README.md"] : Array.Empty<string>()),
        new ProgressBar("Deploying", 40),
        new Spinner("Loading the whole list of servers"),
        new StatusIndicator("Everything works as it should today", StatusLevel.Success),
        new TabBar().Tabs(["Overview", "Logs", "Settings", "Users"]),
        new Pane().Title("A title that is long").Add("some content that has to break"),
        UI.Line("A line of text that is longer than the rectangle"),
        new Columns(new Pane().Add("a"), new Pane().Add("b")),
        new Stack(UI.Line("one"), UI.Line("two")),
    ];

    public static TheoryData<int> Components => [.. Enumerable.Range(0, Everything.Length)];

    [Theory]
    [MemberData(nameof(Components))]
    public void A_component_never_draws_outside_its_rectangle(int index)
    {
        UiComponent component = Everything[index];
        foreach ((int width, int height) in new[] { (24, 6), (12, 3), (5, 2), (1, 1) })
        {
            var buffer = ScreenBuffer.Create(40, 12);
            int rows = component.RenderComponent(buffer, 3, 2, width, height);
            Assert.True(rows <= height, $"{component.GetType().Name} says {rows} rows in {height}");
            for (int y = 0; y < 12; y++)
            {
                for (int x = 0; x < 40; x++)
                {
                    bool inside = x >= 3 && x < 3 + width && y >= 2 && y < 2 + height;
                    Assert.True(inside || buffer.ReadCell(x, y).IsEmpty, $"{component.GetType().Name} at {width}x{height} draws at {x},{y}");
                }
            }
        }
    }

    [Fact]
    public void Stack_puts_components_below_each_other()
    {
        Shown.Is("""
            Servers

            api-1

            2 online
            """, new Stack(UI.Line("Servers"), UI.Line("api-1")).Add("2 online").Gap(1));
        Assert.Equal("", Shown.Text(new Stack()));
        Shown.Is("Title\none", new Stack(UI.Line("one")).Title("Title"));
    }

    [Fact]
    public void A_table_in_a_pane_stays_inside_the_border()
    {
        Shown.Is("""
            ╭─ Servers ──────────────────╮
            │ Name   CPU                 │
            │ ───────────                │
            │ api-1  41.5                │
            ╰────────────────────────────╯
            """, new Pane().Title("Servers").Add(new Table("Name", "CPU").Row("api-1", "41.5")).Expand(), 30);
    }

    [Fact]
    public void A_pane_is_as_wide_as_its_content_or_its_title()
    {
        Shown.Is("""
            ╭─ Servers ─╮
            │ api-1     │
            ╰───────────╯
            """, new Pane("api-1").Title("Servers"), 60);
        Shown.Is("""
            ╭──────────────╮
            │ a longer row │
            │ short        │
            ╰──────────────╯
            """, new Pane("a longer row", "short"), 60);
    }

    [Fact]
    public void Columns_are_side_by_side_and_move_below_when_there_is_no_room()
    {
        var columns = new Columns().Add("build\n12 s").Add("tests\n334 passed");
        Shown.Is("""
            build  tests
            12 s   334 passed
            """, columns);

        var wide = new Columns(new Pane().Title("A").Add("one two three four five"), new Pane().Title("B").Add("six"));
        Assert.Equal(3, wide.Measure(60).Height);
        Assert.Equal(4, wide.Measure(28).Height); // side by side, the text of A breaks
        Assert.Equal(8, wide.Measure(20).Height); // below each other, with an empty row between them
    }

    [Fact]
    public void Columns_share_the_width_when_all_want_more()
    {
        const string text = "words that need much more room than one half of the window has";
        var columns = new Columns(UI.Line(text), UI.Line(text));
        Assert.All(Shown.Text(columns, 50).Split('\n'), row => Assert.True(row.Length <= 50, row));
        Assert.StartsWith("words that need much", Shown.Text(columns, 50));
        Assert.Equal(2, Shown.Text(columns, 50).Split('\n')[0].Split("words").Length - 1);
    }

    [Fact]
    public void Columns_presets() => Shown.Presets<ColumnsStyle>(typeof(ColumnsStyles),
        style => new Columns().Add("build\n12 s").Add("tests\n334 passed").Style(style));

    [Fact]
    public void Tree_levels_start_below_their_parent()
    {
        var tree = new Tree();
        TreeNode src = tree.Add("shop").Add("src");
        src.Add("Cart.cs");
        src.Add("Checkout.cs");
        tree.Add("docs").Add("a name that is much too long for this window");
        const string expected = """
            shop
            ╰─ src
               ├─ Cart.cs
               ╰─ Checkout.cs
            docs
            ╰─ a name that is…
            """;
        Shown.Is(expected, tree.Shorten(), 19);
        Assert.Equal((18, 6), tree.Measure(19));
        Assert.EndsWith("╰─ a name that is\n   much too long\n   for this window", Shown.Text(tree.Shorten(false), 19), StringComparison.Ordinal);
        Assert.Equal("shop\n`- src\n   +- Cart.cs", string.Join("\n", Shown.Text(tree.Style(TreeStyles.Ascii)).Split('\n')[..3]));
    }

    [Fact]
    public void Ascii_theme_reaches_every_block_component()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs());
        Shown.Is("a | š", new Columns().Add("a").Add("š").Style(ColumnsStyles.Divided));
    }
}

/// <summary>The components that show how far or how good something is.</summary>
public sealed class ProgressLookTests
{
    [Theory]
    [InlineData(0, "Copy ░░░░░░░░░░   0%")]
    [InlineData(55, "Copy █████░░░░░  55%")]
    [InlineData(57, "Copy █████░░░░░  57%")] // 0.57 * 100 is a little less than 57
    [InlineData(99.9, "Copy █████████░  99%")]
    [InlineData(100, "Copy ██████████ 100%")]
    public void Bar_uses_the_whole_width(double progress, string expected) =>
        Shown.Is(expected, new ProgressBar("Copy", progress), 20);

    [Fact]
    public void Bar_shows_its_value_also_when_the_end_is_set_later()
    {
        Shown.Is("Files ██████░░░░  68%", new ProgressBar("Files", 137).Max(200), 21);
        Shown.Is("Files ██████░░░░  68%", new ProgressBar("Files").Max(200).Value(137), 21);
        Shown.Is("Files ██████████ 100%", new ProgressBar("Files", 137).Max(50), 21);
    }

    [Fact]
    public void Bar_in_a_narrow_window_keeps_the_bar()
    {
        var bar = new ProgressBar("Copying files", 50);
        Shown.Is("Copyi… ██░░  50%", bar, 16);
        Shown.Is("███░░░", bar, 6);
        Shown.Is("Copy ██▌", new ProgressBar("Copy", 25).Style(ProgressBarStyles.Smooth with { ShowPercentage = false }), 15);
        Shown.Is("Copy [===>----]  50%", new ProgressBar("Copy", 50).Style(ProgressBarStyles.Ascii), 20);
    }

    [Fact]
    public void Bar_set_by_hand_wins_over_the_preset() =>
        Shown.Is("####....", new ProgressBar(value: 50).Fill('#').Empty('.').Percent(false).Style(ProgressBarStyles.Dots), 8);

    [Fact]
    public void Spinner_label_does_not_move()
    {
        var spinner = new Spinner("Loading").Style(SpinnerStyles.Line);
        Assert.Equal(4, spinner.FrameCount);
        for (int i = 0; i < 9; i++) Shown.Is("|/-\\"[i % 4] + " Loading", spinner.ShowFrame(i));
        Shown.Is("[=   ] Loading", spinner.Style(SpinnerStyles.Ascii));
        Shown.Is("[=   ] Lo>", spinner, 10); // an ASCII look has no "…"
    }

    [Fact]
    public void Shares_are_parts_of_the_total()
    {
        ShareChart chart = new ShareChart().Add("Shop", 75).Add("Blog", 25);
        Shown.Is("""
            Shop █████████████ 75 (75.0%)
            Blog ████ 25 (25.0%)
            """, chart, 33);
        Shown.Is("Shop ██████\nBlog ██", chart, 13);
        Shown.Is("Shop ######\nBlog ##", chart.Style(ShareChartStyles.Ascii with { ShowValues = false }), 13);
    }

    [Fact]
    public void A_card_can_use_all_the_width()
    {
        var card = new StatCard("Orders", 12).Trend(1, 2, 3);
        Assert.True(card.Measure(60).Width < 30);
        Assert.Equal((60, 4), card.Expand().Measure(60));
    }

    [Fact]
    public void The_space_at_the_right_belongs_to_the_size()
    {
        Assert.Equal((8, 1), UI.Line("Aurora").Pad(1).Measure(40));
        Assert.Equal(6, UI.Line("Aurora").Pad(1).Measure(6).Width);
        // So a column that is as wide as its content does not break the text.
        Assert.Contains(" Aurora", new Grid().Columns("*", GridColumn.Auto.Right()).Row("Table", UI.Line("Aurora").Pad(1)).ToText(30));
    }
}
