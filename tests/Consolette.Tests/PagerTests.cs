using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Something long on the whole window: UI.Pager and new Pager.</summary>
public sealed class PagerTests
{
    private static string Log(int lines) => string.Join("\n", Enumerable.Range(1, lines).Select(i => i % 7 == 0 ? $"Line {i}: error: no connection to db-2" : $"Line {i}: all is well"));

    /// <summary>The window while the pager is open, after these keys.</summary>
    private static string Window(UiComponent content, Action<UiKeys> press, int width = 60, int height = 8, string title = "", PagerStyle? style = null)
    {
        string seen = string.Empty;
        Pager pager = new Pager(content).Title(title);
        if (style is not null) pager.Style(style);
        UI.Test(() => pager.Show(), keys =>
        {
            press(keys);
            keys.Look(window => seen = window.Text).Type("q");
        }, width, height);
        return string.Join("\n", seen.Split('\n').Select(line => line.TrimEnd()));
    }

    private static void WindowIs(string expected, UiComponent content, Action<UiKeys> press, int width, int height, string title = "", PagerStyle? style = null) =>
        Assert.Equal(expected.Replace("\r\n", "\n"), Window(content, press, width, height, title, style));

    [Fact]
    public void It_shows_one_page_and_the_position() => WindowIs("""
        app.log
        Line 1: all is well                                        ┃
        Line 2: all is well                                        │
        Line 3: all is well                                        │
        Line 4: all is well                                        │
        Line 5: all is well                                        │
        Line 6: all is well                                        │
         1–6 of 60  10 %    Space next page   / search   q close
        """, Log(60), _ => { }, 60, 8, "app.log");

    [Fact]
    public void The_key_that_closes_is_named_also_where_there_is_little_room()
    {
        var wide = new Table([.. Enumerable.Range(1, 20).Select(i => $"Column {i}")]);
        for (int i = 0; i < 40; i++) wide.Row([.. Enumerable.Range(1, 20).Select(c => (object)(i * c))]);
        for (int width = 31; width <= 100; width++)
        {
            Assert.Contains("q close", Window(Log(60), _ => { }, width));
            Assert.Contains("q close", Window(Log(60), keys => keys.Type("G"), width));
            if (width >= 48) Assert.Contains("q close", Window(wide, _ => { }, width));
        }
    }

    [Fact]
    public void The_keys_move()
    {
        void Starts(string row, Action<UiKeys> keys) => Assert.StartsWith(row + ":", Window(Log(100), keys, 60, 11)); // 10 rows of text

        Starts("Line 1", keys => keys.Up().Press(ConsoleKey.PageUp).Type("bug"));
        Starts("Line 4", keys => keys.Down(3));
        Starts("Line 3", keys => keys.Type("jjjk"));
        Starts("Line 11", keys => keys.Space());
        Starts("Line 21", keys => keys.Type("ff"));
        Starts("Line 11", keys => keys.Press(ConsoleKey.PageDown, 2).Press(ConsoleKey.PageUp));
        Starts("Line 6", keys => keys.Type("d"));
        Starts("Line 91", keys => keys.Press(ConsoleKey.End).Down().Space());
        Starts("Line 91", keys => keys.Type("G"));
        Starts("Line 1", keys => keys.Type("G").Press(ConsoleKey.Home));
        Starts("Line 2", keys => keys.Enter());
    }

    [Fact]
    public void Search_goes_to_the_match_and_n_to_the_next_one()
    {
        WindowIs("""
            Line 13: all is well                                       │
            Line 14: error: no connection to db-2                      ┃
            Line 15: all is well                                       │
            Line 16: all is well                                       │
            Line 17: all is well                                       │
             13–17 of 60  28 %  "error"  2 of 8    n next   N previous
            """, Log(60), keys => keys.Type("/error").Enter().Type("n"), 60, 6);
    }

    [Fact]
    public void Search_keeps_the_place_until_there_is_a_match_and_goes_around()
    {
        string typed = Window(Log(60), keys => keys.Type("/nothing here").Enter(), 60, 8);
        Assert.StartsWith("Line 1:", typed);
        Assert.Contains("not found", typed);
        Assert.Contains("8 of 8", Window(Log(60), keys => keys.Type("/error").Enter().Type("N"), 60, 8)); // from the first one back to the last one
        Assert.Contains("1 of 8", Window(Log(60), keys => keys.Type("/error").Enter().Type("nnnnnnnn"), 60, 8));
        Assert.StartsWith("Line 1:", Window(Log(60), keys => keys.Type("/error").Escape(), 60, 8)); // Esc goes back to where it started
    }

    [Fact]
    public void Q_is_a_letter_while_searching_and_escape_goes_back_one_step()
    {
        UI.Test(() => new Pager(Log(60)).Show(), keys => keys.Type("/q").See("not found").Escape().Type("/error").Enter().See("1 of 8")
            .Escape().Type("?").See("── Keys").Escape().See("Space").Escape(), 80, 14);
    }

    [Fact]
    public void Matches_are_marked_also_over_a_line_break()
    {
        Pager pager = new Pager("one two three four five six").Search("three four");
        var buffer = ScreenBuffer.Create(16, 8);
        pager.RenderComponent(buffer, 0, 0, 16, 8);
        UiColor plain = buffer.ReadCell(0, 0).Style.Background;
        Assert.Equal("one two three", Shown.Row(buffer, 0));
        Assert.NotEqual(plain, buffer.ReadCell(8, 0).Style.Background); // three
        Assert.NotEqual(plain, buffer.ReadCell(0, 1).Style.Background); // four
        Assert.Equal(plain, buffer.ReadCell(5, 1).Style.Background);    // five
    }

    [Fact]
    public void Wide_content_moves_sideways_and_the_header_stays()
    {
        var table = new Table("Name", "Region", "Zone", "Address");
        for (int i = 1; i <= 40; i++) table.Row($"srv-{i}", "London", $"zone {i}", $"10.0.0.{i}");
        string text = Window(table, keys => keys.Down(5).Right(), 24, 8);
        Assert.Matches("(?s)^\\S* *Region.*\n─+.*\n.*London", text);
        var wide = new Table([.. Enumerable.Range(1, 20).Select(i => $"Column {i}")]);
        for (int i = 0; i < 40; i++) wide.Row([.. Enumerable.Range(1, 20).Select(c => (object)(i * c))]);
        Assert.Contains("1–5 of 40", Window(wide, _ => { }, 70, 8));
        Assert.Matches(@"columns 1–68 of \d+", Window(wide, _ => { }, 70, 8));
        Assert.Contains("6–", text);
        Assert.Contains("10.0.0.6", Window(table, keys => keys.Down(5).Right(20), 24, 8));
        Assert.StartsWith("Name", Window(table, keys => keys.Down(5).Right(3).Left(20), 24, 8));
    }

    [Fact]
    public void Long_lines_break_or_move_with_w()
    {
        string text = "short\n" + string.Join(" ", Enumerable.Repeat("word", 30)) + "\n" + Log(20);
        Assert.Equal("word word word word", Window(text, _ => { }, 24, 8).Split('\n')[1].TrimEnd(' ', '│', '┃'));
        string whole = Window(text, keys => keys.Type("w"), 24, 8);
        Assert.StartsWith("Line 1:", whole.Split('\n')[2]);
        Assert.NotEqual(whole, Window(text, keys => keys.Type("w").Right(), 24, 8));
    }

    [Fact]
    public void Tabs_and_line_ends_of_windows_are_fine()
    {
        Shown.Is("""
            a   b
            abc d
            1–2 of 2  100 %
            """, new Pager("a\tb\r\nabc\td\r\n").ShowKeys(false));
    }

    [Fact]
    public void As_a_component_it_is_a_picture_of_the_first_rows()
    {
        string text = new Pager(Log(60)).Title("app.log").ToText(60);
        Assert.StartsWith("app.log", text);
        Assert.Contains("Line 10:", text);
        Assert.DoesNotContain("Line 11:", text);
        Assert.Contains("1–10 of 60", text);
        Assert.Contains("Line 60:", new Pager(Log(60)).StartAtEnd().ToText(60));
        Assert.StartsWith("Line 20:", new Pager(Log(60)).StartAt(20).ToText(60));
    }

    [Fact]
    public void What_fits_and_a_pipe_are_simply_printed()
    {
        Recording shown = UI.Test(() => UI.Pager("Title", "two\nlines"), _ => { }, 60, 10);
        Assert.Null(shown.FullScreen);
        Assert.Equal("Title\ntwo\nlines", string.Join("\n", shown.Text.Split('\n').Select(line => line.TrimEnd())));
        string printed = UI.Capture(() => UI.Pager(Log(500)));
        Assert.Contains("Line 1:", printed);
        Assert.Contains("Line 500:", printed);
        Assert.DoesNotContain("of 500", printed);
    }

    [Fact]
    public void Every_look_is_different_and_works_in_every_size()
    {
        Shown.Presets<PagerStyle>(typeof(PagerStyles), style => new Pager(Log(60)).Title("app.log").Style(style));
        foreach (PagerStyle style in PagerStyles.All)
        {
            foreach (int width in new[] { 1, 2, 5, 9, 24, 60, 200 })
            {
                foreach (int height in new[] { 1, 2, 3, 5, 12, 40 })
                {
                    UI.Test(() => new Pager(Log(60)).Title("app.log").Style(style).Show(),
                        keys => keys.Space().Type("/error").Enter().Type("n?").Escape().Type("w").Right().Escape().Press(ConsoleKey.End).Type("q"), width, height);
                }
            }
        }
    }

    [Fact]
    public void A_look_can_have_line_numbers()
    {
        string text = Window(Log(60), keys => keys.Down(8), 60, 6, style: PagerStyles.Numbered);
        Assert.StartsWith("  9 │ Line 9: all is well", text);
        Assert.Contains(" 10 │ Line 10:", text);
    }

    [Fact]
    public void Nothing_is_no_problem()
    {
        Assert.Contains("(no text)", new Pager("").ToText(40));
        Assert.Null(UI.Test(() => UI.Pager(""), _ => { }).FullScreen);
    }

    [Fact]
    public void It_can_stand_in_an_area_of_a_layout()
    {
        Pager pager = new(Log(60));
        string text = new Split("top", "bottom").Show("top", pager).Show("bottom", "side").Height(13).ToText(60);
        Assert.Contains("Line 5:", text);
        Assert.Contains("of 60", text);
        Assert.True(pager.HandleKey(new ConsoleKeyInfo('G', ConsoleKey.G, true, false, false)));
        Assert.False(pager.HandleKey(new ConsoleKeyInfo('q', ConsoleKey.Q, false, false, false)));
    }

    /// <summary>The colors are made again for a new theme, and the reader must not notice more than this.</summary>
    [Fact]
    public void A_new_theme_leaves_the_text_where_it_is()
    {
        var pager = new Pager(new Stack([.. Enumerable.Range(1, 55).Select(i => (UiComponent)$"Row {i}")]));
        for (int row = 1; row <= 40; row++)
        {
            foreach (UiTheme theme in new[] { UiThemes.Nord, UiThemes.Ember, UiThemes.Paper })
            {
                using IDisposable scope = ThemeManager.Use(theme);
                var buffer = ScreenBuffer.Create(30, 10);
                pager.RenderComponent(buffer, 0, 0, 30, 10);
                Assert.StartsWith($"Row {row} ", ScreenText.Plain(buffer));
            }

            pager.HandleKey(new ConsoleKeyInfo('\0', ConsoleKey.DownArrow, false, false, false));
        }
    }

    [Fact]
    public void A_long_file_opens_and_moves_at_once()
    {
        string text = Log(100_000);
        Speed.AssertFast(3000, () => UI.Test(() => UI.Pager(text), keys => keys.Press(ConsoleKey.Spacebar, 5).Type("G/error 9").Enter().Type("nnn").Type("q")));
    }

    [Fact]
    public void Color_codes_of_a_log_are_colors_and_not_letters()
    {
        string log = string.Join('\n', Enumerable.Range(1, 60).Select(i => $"\e[32m12:00:01\e[0m \e[1;31mERROR\e[0m payment {i} failed, \e[36mretry\e[0m"));
        string text = "";
        UI.Test(() => UI.Pager(log), keys => keys.Look(x => text = x.Text).Type("/error payment").Enter().See("1 of 60").Type("q"), 60, 6);
        Assert.StartsWith("12:00:01 ERROR payment 1 failed, retry", text);
        Assert.Contains("\n12:00:01 ERROR payment 2 failed, retry", text);

        Pager pager = new(log);
        var buffer = ScreenBuffer.Create(50, 6);
        pager.RenderComponent(buffer, 0, 0, 50, 6);
        Assert.Equal(UiColor.Ansi16(2), buffer.ReadCell(0, 0).Style.Foreground);
        Assert.Equal(UiColor.Ansi16(1), buffer.ReadCell(9, 0).Style.Foreground);
    }

    [Fact]
    public void Color_codes_do_not_come_back_when_the_text_moves_sideways()
    {
        string log = string.Join('\n', Enumerable.Range(1, 60).Select(i => $"\e[38;2;255;100;0mERROR\e[0m something {i} " + new string('x', 80)));
        string seen = "";
        UI.Test(() => new Pager(log).Wrap(false).Show(), keys => keys.Right().Look(x => seen = x.Text).Type("q"), 40, 6);
        Assert.StartsWith("mething 1 xx", seen);
    }

    [Theory]
    [InlineData("日本語のとても長い文章がここにあります。検索したい言葉は東京駅です。", "東京駅")]
    [InlineData("sha256 9f8e7d6c5b4a392817066554433221100ffeeddccbbaa99887766554436f5e4d3c2b1a0998", "6f5e4d3c2b1a0998")]
    [InlineData("see https://example.com/a/very/long/way/to/the/needle/in/the/haystack/of/paths for more", "needle")]
    [InlineData("one two  three   four", "two  three   four")]
    [InlineData("          behind many spaces", "  behind many")]
    public void A_word_is_found_wherever_the_row_ends(string line, string word)
    {
        for (int width = 2; width <= 90; width++)
        {
            PagerText text = PagerText.Of(line + "\nend", width, wraps: true);
            PagerMatch match = Assert.Single(text.Find(word));
            Assert.Equal(word.Replace(" ", ""), Marked(text, match).Replace(" ", ""));
        }
    }

    [Fact]
    public void Only_what_stands_in_the_text_is_found()
    {
        PagerText text = PagerText.Of("ab cd\nef", 2, wraps: true);
        Assert.Equal(3, text.Rows.Count);
        Assert.Empty(text.Find("abcd")); // there is a space
        Assert.Empty(text.Find("cdef")); // there is a new line
        Assert.Single(text.Find("ab cd"));
        Assert.Single(text.Find("b c"));
        Assert.Equal([0, 0, 1], PagerText.Of("aaaa aa", 4, wraps: true).Find("aa").Select(match => match.Row));
    }

    [Fact]
    public void A_match_over_several_rows_is_marked_in_all_of_them()
    {
        Pager pager = new Pager("0123456789abcdefghijklmnopqrstuvwxyz").Search("89abcdefghijklmn").Style(PagerStyles.Band with { ScrollBar = false });
        var buffer = ScreenBuffer.Create(6, 8);
        pager.RenderComponent(buffer, 0, 0, 6, 8);
        UiColor plain = buffer.ReadCell(0, 0).Style.Background;
        string marks = string.Concat(Enumerable.Range(0, 36).Select(i => buffer.ReadCell(i % 6, i / 6).Style.Background == plain ? '.' : '#'));
        Assert.Equal("........################............", marks);
    }

    /// <summary>The text that a match marks.</summary>
    private static string Marked(PagerText text, PagerMatch match)
    {
        var marked = new System.Text.StringBuilder();
        for (int row = 0; row < text.Rows.Count; row++)
        {
            string all = string.Concat(text.Rows[row].Select(part => part.Text));
            for (int i = 0; i < all.Length; i++)
            {
                if (match.Has(row, i)) marked.Append(all[i]);
            }
        }

        return marked.ToString();
    }

    [Fact]
    public void In_a_loop_of_the_program_the_wheel_scrolls_and_a_click_does_nothing()
    {
        Pager pager = new Pager(string.Join('\n', Enumerable.Range(1, 60).Select(i => $"line {i}"))).Style(PagerStyles.Bare);
        var open = new List<bool>();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            do
            {
                screen.Show(() => pager);
                open.Add(pager.HandleKey(screen.ReadKey()));
            }
            while (open[^1]);
        }), keys => keys.See("line 1").Wheel(2, 3).Look(window => Assert.StartsWith("line 4 ", window.Text)).Wheel(2, 3, 2).Look(window => Assert.StartsWith("line 10 ", window.Text))
            .Click(2, 3).Look(window => Assert.StartsWith("line 10 ", window.Text)).Wheel(2, 3, -3).Look(window => Assert.StartsWith("line 1 ", window.Text)).Type("q"), 40, 8);
        Assert.Equal([.. Enumerable.Repeat(true, 7), false], open);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_line_behind_the_end_starts_at_the_end(bool wraps)
    {
        string text = string.Join('\n', Enumerable.Range(1, 100).Select(i => $"Line {i}"));
        string seen = "";
        UI.Test(() => new Pager(text).Wrap(wraps).StartAt(500).Show(), keys => keys.Look(x => seen = x.Text).Type("q"), 60, 6);
        Assert.StartsWith("Line 96 ", seen);
        Assert.Contains("96–100 of 100", seen);
        Assert.StartsWith("Line 1 ", Shown.Text(new Pager(text).Wrap(wraps).StartAt(-3)));
    }
}
