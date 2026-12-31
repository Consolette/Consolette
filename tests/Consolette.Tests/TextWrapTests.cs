using System.Text;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>
/// How text is wrapped, aligned, cut and measured. These checks belonged to the class StyledText; its work is done
/// by <c>UI.Line</c>, <see cref="Place"/> and <see cref="CharacterWidth"/> now.
/// </summary>
public sealed class TextWrapTests
{
    private static UiStyle Red => UiStyle.Plain.Color(UiColor.Rgb(255, 0, 0));
    private static UiStyle Blue => UiStyle.Plain.Color(UiColor.Rgb(0, 0, 255));

    private static string Row(ScreenBuffer b, int row)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < b.Width; i++)
        {
            Cell cell = b.ReadCell(i, row);
            if (!cell.IsContinuation) sb.Append(cell.Rune == default ? " " : cell.Rune.ToString());
        }

        return sb.ToString().TrimEnd();
    }

    private static List<string> Wrap(string text, int width)
    {
        (_, int height) = UI.Line(text).Measure(width);
        // Wider than allowed, so that everything outside of the width is found.
        var buffer = ScreenBuffer.Create(Math.Max(1, width) + 4, Math.Max(1, height));
        Assert.Equal(height, UI.Line(text).RenderComponent(buffer, 0, 0, Math.Max(1, width), height));
        return [.. Enumerable.Range(0, height).Select(row => Row(buffer, row))];
    }

    // ---------- Wrapping ----------

    [Fact]
    public void Wrap_breaks_on_word_boundaries() => Assert.Equal(["the quick", "brown fox"], Wrap("the quick brown fox", 9));

    [Fact]
    public void Wrap_empty_text_is_one_empty_row() => Assert.Equal([""], Wrap("", 10));

    [Fact]
    public void Wrap_handles_newlines_as_paragraphs() => Assert.Equal(["ab", "cd"], Wrap("ab\ncd", 10));

    [Fact]
    public void Wrap_hard_breaks_word_longer_than_width()
    {
        List<string> lines = Wrap("abcdefghijklm", 5);
        Assert.All(lines, l => Assert.InRange(CharacterWidth.Width(l), 1, 5));
        Assert.Equal("abcdefghijklm", string.Concat(lines));
    }

    [Fact]
    public void Wrap_cjk_counts_two_columns_per_character()
    {
        // 10 characters = 20 columns; the width 9 makes 4 + 4 + 2 of them.
        List<string> lines = Wrap("日本語のテキストです", 9);
        Assert.Equal(3, lines.Count);
        Assert.All(lines, l => Assert.InRange(CharacterWidth.Width(l), 1, 9));
        Assert.Equal("日本語のテキストです", string.Concat(lines));
    }

    [Fact]
    public void Wrap_never_splits_a_letter_from_its_accent()
    {
        // e + combining acute accent = one character with the width 1.
        string text = UI.Line("e\u0301e\u0301e\u0301").ToText(2).TrimEnd('\n');
        string[] lines = text.Split('\n');
        Assert.Equal(2, lines.Length);
        Assert.Equal("e\u0301e\u0301", lines[0].TrimEnd());
        Assert.Equal("e\u0301", lines[1].TrimEnd());
    }

    [Theory]
    [InlineData(40)]
    [InlineData(80)]
    [InlineData(120)]
    public void Wrap_loses_nothing_of_a_very_long_text(int width)
    {
        List<string> lines = Wrap(string.Join(' ', Enumerable.Repeat("word", 500)), width);
        Assert.All(lines, line => Assert.InRange(CharacterWidth.Width(line), 0, width));
        Assert.Equal(500, string.Join(' ', lines).Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Theory]
    [InlineData("a\tb", "a   b")] // tab at column 1: 3 blanks to column 4
    [InlineData("abcd\te", "abcd    e")]
    [InlineData("\tx", "    x")]
    [InlineData("a\t\tb", "a       b")]
    public void Wrap_expands_tabs_to_four_column_stops(string text, string expected) => Assert.Equal([expected], Wrap(text, 20));

    [Fact]
    public void A_width_of_nothing_draws_nothing_and_does_not_throw()
    {
        var buffer = ScreenBuffer.Create(5, 2);
        Assert.Equal(0, UI.Line("x").RenderComponent(buffer, 0, 0, 0, 2));
        Assert.Equal("", Row(buffer, 0));
        Assert.Equal("x", UI.Line("x").ToText(0).Trim());
    }

    // ---------- Alignment ----------

    [Theory]
    [InlineData(TextAlignment.Left, "abcd", 20, 0)]
    [InlineData(TextAlignment.Center, "abcd", 20, 8)] // (20 - 4) / 2
    [InlineData(TextAlignment.Right, "abcd", 20, 16)]
    [InlineData(TextAlignment.Left, "ab", 8, 0)]
    [InlineData(TextAlignment.Center, "ab", 8, 3)]
    [InlineData(TextAlignment.Right, "ab", 8, 6)]
    public void Text_is_aligned_within_the_width(TextAlignment alignment, string text, int width, int expectedColumn)
    {
        UiComponent line = alignment switch
        {
            TextAlignment.Center => UI.Line(text).Center(),
            TextAlignment.Right => UI.Line(text).ToTheRight(),
            _ => UI.Line(text),
        };
        var buffer = ScreenBuffer.Create(40, 5);
        Assert.Equal(1, line.RenderComponent(buffer, 0, 0, width, 5));
        Assert.Equal(expectedColumn, FirstNonSpaceColumn(buffer, 0));
    }

    // ---------- Drawing ----------

    [Fact]
    public void Drawing_wraps_and_returns_the_rows_used()
    {
        var buffer = ScreenBuffer.Create(20, 10);
        // Width 10: "one two" (7) fits, then "three four" (10) fits exactly.
        Assert.Equal(2, UI.Line("one two three four").RenderComponent(buffer, 0, 0, 10, 10));
        Assert.Equal("one two", Row(buffer, 0));
        Assert.Equal("three four", Row(buffer, 1));
    }

    [Fact]
    public void Drawing_does_not_overflow_the_width()
    {
        var buffer = ScreenBuffer.Create(14, 5);
        UI.Line("aaaaaaaaaaaaaaaaaaaa").RenderComponent(buffer, 0, 0, 10, 5);
        Assert.Equal(10, Row(buffer, 0).Length);
    }

    [Fact]
    public void Drawing_stops_at_the_height()
    {
        var buffer = ScreenBuffer.Create(10, 3);
        Assert.Equal(2, UI.Line("a b c d e").RenderComponent(buffer, 0, 0, 3, 2));
        Assert.Equal("", Row(buffer, 2));
    }

    [Fact]
    public void Empty_text_draws_nothing()
    {
        var buffer = ScreenBuffer.Create(10, 5);
        UI.Line().RenderComponent(buffer, 0, 0, 10, 5);
        Assert.Equal("", Row(buffer, 0));
    }

    [Fact]
    public void Every_part_keeps_its_style()
    {
        var buffer = ScreenBuffer.Create(30, 3);
        UI.Line().Styled("red", Red).Styled("blue", Blue).RenderComponent(buffer, 0, 0, 30, 3);
        Assert.Equal(Red.Foreground, buffer.ReadCell(0, 0).Style.Foreground);
        Assert.Equal(Red.Foreground, buffer.ReadCell(2, 0).Style.Foreground);
        Assert.Equal(Blue.Foreground, buffer.ReadCell(4, 0).Style.Foreground);
    }

    [Fact]
    public void Wide_characters_do_not_overlap()
    {
        var buffer = ScreenBuffer.Create(20, 3);
        UI.Line("日本").RenderComponent(buffer, 0, 0, 20, 3);
        Assert.Equal(new Rune('日'), buffer.ReadCell(0, 0).Rune);
        Assert.Equal(new Rune('本'), buffer.ReadCell(2, 0).Rune);
        Assert.Equal(default(Rune), buffer.ReadCell(4, 0).Rune);
    }

    [Fact]
    public void Cutting_counts_columns_and_not_characters()
    {
        var buffer = ScreenBuffer.Create(20, 3);
        // "日本語" has 6 columns; in 5 columns there is room for two of them and the sign for "there is more".
        UI.Line("日本語").Shorten().RenderComponent(buffer, 0, 0, 5, 3);
        Assert.Equal(new Rune('日'), buffer.ReadCell(0, 0).Rune);
        Assert.Equal(new Rune('本'), buffer.ReadCell(2, 0).Rune);
        Assert.Equal(new Rune('…'), buffer.ReadCell(4, 0).Rune);
        Assert.Equal(default(Rune), buffer.ReadCell(5, 0).Rune);
    }

    [Fact]
    public void A_shortened_text_has_one_row_also_when_it_has_line_breaks()
    {
        Shown.Is("first second", UI.Line("first\nsecond").Shorten(), 40);
        Shown.Is("first se…", UI.Line().Accent("first").Muted("\r\nsecond").Shorten(), 9);
        Shown.Is("""
            first
            second
            """, UI.Line("first\nsecond"), 40);
    }

    [Fact]
    public void Paragraphs_keep_their_styles()
    {
        var buffer = ScreenBuffer.Create(40, 10);
        int rows = UI.Line().Styled("first paragraph", Red).Text("\n").Styled("second paragraph", Blue).RenderComponent(buffer, 0, 0, 20, 10);
        Assert.Equal(2, rows);
        Assert.Equal("first paragraph", Row(buffer, 0));
        Assert.Equal("second paragraph", Row(buffer, 1));
        Assert.Equal(Red.Foreground, buffer.ReadCell(0, 0).Style.Foreground);
        Assert.Equal(Blue.Foreground, buffer.ReadCell(0, 1).Style.Foreground);
    }

    [Fact]
    public void Long_words_are_broken_and_keep_their_style()
    {
        var buffer = ScreenBuffer.Create(20, 10);
        Assert.Equal(3, UI.Line().Styled("abcdefghijklm", Red).RenderComponent(buffer, 0, 0, 5, 10));
        Assert.Equal("abcde", Row(buffer, 0));
        Assert.Equal("fghij", Row(buffer, 1));
        Assert.Equal("klm", Row(buffer, 2));
        Assert.Equal(Red.Foreground, buffer.ReadCell(2, 2).Style.Foreground);
    }

    // ---------- Widths and parts ----------

    [Theory]
    [InlineData("日本", 4)]
    [InlineData("e\u0301", 1)]
    [InlineData("\U0001F469\u200D\U0001F4BB", 2)] // three code points, one picture
    public void Width_counts_columns(string text, int columns) => Assert.Equal(columns, CharacterWidth.Width(text));

    [Fact]
    public void Parts_with_the_same_style_are_written_together()
    {
        string codes = UI.Line().Styled("ab", Red).Styled("cd", Red).Styled("ef", Blue).ToAnsi(20);
        Assert.Contains("abcd", codes);
        Assert.DoesNotContain("abcdef", codes);
        Assert.Contains("ef", codes);
    }

    [Fact]
    public void Empty_parts_leave_nothing_behind() =>
        Assert.Equal(UI.Line().Styled("x", Red).ToAnsi(20), UI.Line().Styled("", Blue).Styled("x", Red).ToAnsi(20));

    private static int FirstNonSpaceColumn(ScreenBuffer b, int row)
    {
        for (int i = 0; i < b.Width; i++)
        {
            Rune rune = b.ReadCell(i, row).Rune;
            if (rune != default && rune != (Rune)' ') return i;
        }

        return -1;
    }
}
