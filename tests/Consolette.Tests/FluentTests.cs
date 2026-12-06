using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>What one expression gives: components in components, cells over several columns, data from text.</summary>
public sealed class FluentTests
{
    [Fact]
    public void A_cell_holds_any_component() => Shown.Is("""
        ┌─────────┬────────────────┬───────┐
        │ Service │ Load           │ State │
        ├─────────┼────────────────┼───────┤
        │ api     │ ███░░░░░░  41% │ ╭───╮ │
        │         │                │ │ ok│ │
        │         │                │ ╰───╯ │
        └─────────┴────────────────┴───────┘
        """, new Table("Service", "Load", "State")
            .Column("Load", c => c.Width(14))
            .Row("api", new ProgressBar(value: 41), new Pane(" ok").Pad(0))
            .Style(TableStyles.Grid));

    [Fact]
    public void Cells_can_go_over_several_columns() => Shown.Is("""
        ┌───┬───┬───┐
        │ A │ B │ C │
        ├───┴───┼───┤
        │ two   │ 3 │
        ├───┬───┴───┤
        │ 1 │   two │
        ├───┴───────┤
        │   three   │
        └───────────┘
        """, new Table("A", "B", "C")
            .Row(new TableCell("two").Span(2), 3)
            .Row(1, new TableCell("two").Span(2).Right())
            .Row(new TableCell("three").Span(3).Center())
            .Style(TableStyles.Grid));

    [Fact]
    public void A_table_has_sections_and_a_footer() => Shown.Is("""
        Item     Count
        ──────────────
        Hardware
        Laptop       2

        Services
        Hosting      1
        ──────────────
        Total        3
        """, new Table("Item", "Count").Section("Hardware").Row("Laptop", 2).Section("Services").Row("Hosting", 1).Footer("Total", 3));

    [Fact]
    public void A_table_becomes_a_list_when_the_window_is_too_narrow() => Shown.Is("""
        Name    api-1
        Region  London
        Load    41.5
        ────────────────
        Name    worker-1
        Region  Durham
        Load    12.0
        """, new Table("Name", "Region", "Load").Row("api-1", "London", 41.5).Row("worker-1", "Durham", 12.0), 16);

    [Fact]
    public void Csv_with_quotes_and_another_separator()
    {
        Shown.Is("""
            name   size
            ───────────
            a,b      12
            c "d"     7
            """, Table.FromCsv("name,size\n\"a,b\",12\n\"c \"\"d\"\"\",7\n"));
        Assert.Equal(Shown.Text(Table.FromCsv("a,b\n1,2")), Shown.Text(Table.FromCsv("a;b\r\n1;2", ';')));
    }

    [Fact]
    public void Json_with_missing_values() => Shown.Is("""
        name    cpu  ok
        ───────────────
        api   41.50  ✓
        db        –  –
        """, Table.FromJson("""[{"name":"api","cpu":41.50,"ok":true},{"name":"db"}]"""));

    [Fact]
    public void Columns_stand_on_a_line()
    {
        Shown.Is("""
             4
            ███  2
            ███ ▄▄▄
            ███ ███
            ───────
            Mon Tue
            """, new ColumnChart().Add("Mon", 4).Add("Tue", 2).Height(3).Format("0"));
    }

    [Fact]
    public void Only_the_selected_tab_shows_its_content()
    {
        TabBar tabs = new TabBar().Add("One", "first").Add("Two", new Pane("second"));
        Assert.EndsWith("first", Shown.Text(tabs));
        Assert.Contains("│ second │", Shown.Text(tabs.Select("Two")));
        Assert.DoesNotContain("first", Shown.Text(tabs));
        Assert.Equal("Two", tabs.SelectedTab);
    }

    [Fact]
    public void Tabs_that_do_not_fit_scroll_to_the_selected_one()
    {
        var tabs = new TabBar(Enumerable.Range(1, 30).Select(i => $"Tab {i}").ToArray()).Select("Tab 20");
        string row = Shown.Text(tabs, 30).Split('\n')[0];
        Assert.Contains("Tab 20", row);
        Assert.True(CharacterWidth.Width(row) <= 30);
    }

    [Fact]
    public void Every_component_can_be_framed_moved_and_put_beside_others()
    {
        Shown.Is("""
            ╭─ Note ─╮
            │ text   │
            ╰────────╯
            """, UI.Line("text").InPane("Note"));
        Shown.Is("  ab", UI.Line("ab").Centered(), 6);
        Shown.Is("    ab", UI.Line("ab").ToTheRight(), 6);
        Shown.Is("a  b", UI.Line("a").Beside("b"));
        Shown.Is("a\nb", UI.Line("a").Above("b"));
    }

    [Fact]
    public void Characters_of_several_code_points_stay_whole()
    {
        const string text = "👩‍💻 🇭🇷 e\u0301 👍🏽 ok";
        Assert.Equal(text, UI.Line(text).ToText());
        Assert.Contains(text, new Table("A").Row(text).Style(TableStyles.Rounded).ToText());
        Assert.Equal(13, CharacterWidth.Width(text));
    }

    [Theory]
    [InlineData(" 🇭🇷", 3)]
    [InlineData("🇭🇷🇸🇮", 4)]
    [InlineData("1️⃣", 2)]
    [InlineData("❤️", 2)]
    [InlineData("👨‍👩‍👧‍👦!", 3)]
    [InlineData("각", 2)]
    [InlineData("čć", 2)]
    [InlineData("c\u030Cz\u030C", 2)]
    public void Width_of_pictures_and_letters(string text, int columns) => Assert.Equal(columns, CharacterWidth.Width(text));

    [Fact]
    public void A_wide_character_that_goes_away_leaves_its_neighbours_alone()
    {
        ScreenBuffer before = ScreenBuffer.Create(8, 1), after = ScreenBuffer.Create(8, 1);
        before.WriteText(0, 0, "a語b👩‍💻c", default);
        after.WriteText(0, 0, "axyb👩‍💻d", default);
        var terminal = new TestTerminal(8, 1);
        var diff = new FrameDiff();
        diff.Compute(ScreenBuffer.Create(8, 1), before, ColorMode.None);
        terminal.Write(diff.Bytes);
        terminal.Write("\r"); // every frame starts at its first column
        diff.Compute(before, after, ColorMode.None);
        terminal.Write(diff.Bytes);
        Assert.StartsWith("axyb", terminal.GetRows()[0]);
        Assert.EndsWith("d", terminal.GetRows()[0].TrimEnd());
    }

    [Fact]
    public void Markup_never_fails_and_never_eats_values()
    {
        static string Plain(string text) => UI.Line().Markup(text).ToText();
        Assert.Equal("Build done in 3 s", Plain("Build <bold green>done</> in <muted>3 s</muted>"));
        Assert.Equal("a < b and <T> and </div>", Plain("a < b and <T> and </div>"));
        Assert.Equal("open", Plain("<bold>open"));
        Assert.Equal("<bold>", Plain("\\<bold>"));
        string name = "<red>x</>";
        Assert.Equal("Hello <red>x</>!", UI.Line().Markup($"Hello <bold>{name}</>!").ToText());
    }

    [Fact]
    public void Everything_that_is_printed_can_be_captured()
    {
        string text = UI.Capture(() =>
        {
            UI.Heading("Report");
            UI.Ok("ready");
            new Rule().Width(4).Print();
            UI.Table(new[] { new { A = 1 } });
        });
        Assert.Equal("Report\n✓ ready\n────\nA\n─\n1\n", text.ReplaceLineEndings("\n"));
        Assert.Contains("\u001b[", UI.Capture(() => UI.Ok("ready"), colors: ColorMode.TrueColor));
    }

    [Fact]
    public void Html_is_safe_and_keeps_links()
    {
        string html = UI.Line("<script>").Link("docs", "https://example.com/?a=1&b=2").Link("bad", "javascript:alert(1)").ToHtml();
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("href=\"https://example.com/?a=1&amp;b=2\"", html);
        Assert.DoesNotContain("javascript:", html);
    }

    [Fact]
    public void Words_on_a_filled_background_can_be_read_in_every_theme()
    {
        foreach (UiTheme theme in UiThemes.All)
        {
            using var scope = ThemeManager.Use(theme);
            foreach (StatusLevel level in Enum.GetValues<StatusLevel>())
            {
                var buffer = ScreenBuffer.Create(20, 1);
                new StatusIndicator("x", level).Style(StatusStyles.Pills).RenderComponent(buffer, 0, 0, 20, 1);
                UiStyle filled = buffer.ReadCell(2, 0).Style;
                Assert.NotEqual(ColorKind.None, filled.Background.Kind);
                Assert.True(UiTheme.Contrast(filled.Foreground, filled.Background) >= 3, $"{theme.Name} {level}");
            }
        }
    }

    [Fact]
    public void Output_of_other_programs_keeps_its_colors()
    {
        const string output = "\u001b[1;31mred\u001b[0m plain \u001b[38;2;1;2;3mrgb\u001b[39m \u001b]8;;https://example.com\u001b\\link\u001b]8;;\u001b\\\u001b[2K\r\n10%\r100%\n";
        Shown.Is("red plain rgb link\n100%", UI.Ansi(output));
        var buffer = ScreenBuffer.Create(30, 2);
        UI.Ansi(output).RenderComponent(buffer, 0, 0, 30, 2);
        Assert.Equal(UiColor.Ansi16(1), buffer.ReadCell(0, 0).Style.Foreground);
        Assert.True(buffer.ReadCell(0, 0).Style.IsBold);
        Assert.Equal(default, buffer.ReadCell(4, 0).Style);
        Assert.Equal(UiColor.Rgb(1, 2, 3), buffer.ReadCell(10, 0).Style.Foreground);
        Assert.Equal("https://example.com", buffer.ReadCell(14, 0).Style.LinkAddress);
        foreach (string broken in (string[])["", "\u001b", "\u001b[", "\u001b[31", "\u001b]8;;x", "\u001b[999;5;38m", "a\u001b[38;5mb"]) UI.Ansi(broken).ToText(5);
    }
}
