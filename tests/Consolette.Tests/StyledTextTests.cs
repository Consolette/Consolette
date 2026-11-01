using System.Text;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;
using Xunit;

namespace Consolette.Tests;

public sealed class StyledTextTests
{
    private static UiStyle Red => UiStyle.Plain.WithForeground(UiColor.Rgb(255, 0, 0));
    private static UiStyle Blue => UiStyle.Plain.WithForeground(UiColor.Rgb(0, 0, 255));

    private static string Row(ScreenBuffer b, int row)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < b.Width; i++)
        {
            Rune r = b.ReadCell(i, row).Rune;
            sb.Append(r == default ? ' ' : r);
        }
        return sb.ToString().TrimEnd();
    }

    // ---------- Wrap ----------

    [Fact]
    public void Wrap_breaks_on_word_boundaries()
    {
        var lines = StyledText.Wrap("the quick brown fox", 9);
        Assert.Equal(["the quick", "brown fox"], lines);
    }

    [Fact]
    public void Wrap_empty_text_returns_no_lines()
    {
        Assert.Empty(StyledText.Wrap("", 10));
    }

    [Fact]
    public void Wrap_handles_newlines_as_paragraphs()
    {
        var lines = StyledText.Wrap("ab\ncd", 10);
        Assert.Equal(["ab", "cd"], lines);
    }

    [Fact]
    public void Wrap_hard_breaks_word_longer_than_width()
    {
        var lines = StyledText.Wrap("abcdefghijklm", 5);
        Assert.All(lines, l => Assert.InRange(DisplayWidth(l), 1, 5));
        Assert.Equal("abcdefghijklm", string.Concat(lines.Select(l => l)));
    }

    [Fact]
    public void Wrap_cjk_counts_two_columns_per_character()
    {
        // 10 CJK chars = 20 columns; width 9 forces 4+4+2 split.
        var lines = StyledText.Wrap("日本語のテキストです", 9);
        Assert.Equal(3, lines.Count);
        Assert.All(lines, l => Assert.InRange(DisplayWidth(l), 1, 9));
    }

    [Fact]
    public void Wrap_never_splits_grapheme_clusters()
    {
        // e + combining acute accent = one glyph, width 1.
        var lines = StyledText.Wrap("e\u0301e\u0301e\u0301", 2);
        foreach (var line in lines)
        {
            // Every non-combining rune must be a complete 'e'+accent pair.
            foreach (var rune in line.EnumerateRunes())
            {
                if (rune.Value == 0x301) continue; // combining acute
                Assert.Equal((Rune)'e', rune);
            }
        }

        // 3 clusters x 1 column = 3 columns; at width 2 that is a 2+1 split.
        Assert.Equal(2, lines.Count);
    }

    [Fact]
    public void Wrap_very_long_text_at_widths_40_80_120()
    {
        string text = string.Join(' ', Enumerable.Repeat("word", 500));
        foreach (int width in new[] { 40, 80, 120 })
        {
            var lines = StyledText.Wrap(text, width);
            Assert.NotEmpty(lines);
            foreach (var line in lines)
            {
                Assert.InRange(DisplayWidth(line), 0, width);
            }

            // Nothing is lost: all words appear, in order.
            string joined = string.Join(' ', lines);
            Assert.Equal(500, joined.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
        }
    }

    [Fact]
    public void Wrap_expands_tabs_to_four_column_stops()
    {
        var lines = StyledText.Wrap("a\tb", 20);
        Assert.Single(lines);
        Assert.Equal("a   b", lines[0]); // tab at col 1 -> 3 spaces to col 4
    }

    [Fact]
    public void Wrap_throws_on_invalid_width()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StyledText.Wrap("x", 0));
    }

    // ---------- Write (alignment) ----------

    [Theory]
    [InlineData(TextAlignment.Left, 0)]
    [InlineData(TextAlignment.Center, 8)]
    [InlineData(TextAlignment.Right, 16)]
    public void Write_aligns_within_width(TextAlignment alignment, int expectedColumn)
    {
        // "abcd" is 4 columns; centered in 20 -> (20-4)/2 = 8; right -> 20-4 = 16.
        var buffer = ScreenBuffer.Create(40, 5);
        int rows = StyledText.Write(buffer, 0, 0, [new TextRun("abcd", UiStyle.Plain)], 20, alignment);
        Assert.Equal(1, rows);
        Assert.Equal(expectedColumn, FirstNonSpaceColumn(buffer, 0));
    }

    [Fact]
    public void Write_wraps_and_returns_rows_used()
    {
        var buffer = ScreenBuffer.Create(20, 10);
        // At width 10: "one two" (7) fits, then "three four" (10) fits exactly.
        int rows = StyledText.Write(buffer, 0, 0, [new TextRun("one two three four", UiStyle.Plain)], 10);
        Assert.Equal(2, rows);
        Assert.Equal("one two", Row(buffer, 0));
        Assert.Equal("three four", Row(buffer, 1));
    }

    [Fact]
    public void Write_does_not_overflow_buffer_width()
    {
        var buffer = ScreenBuffer.Create(10, 5);
        StyledText.Write(buffer, 0, 0, [new TextRun("aaaaaaaaaaaaaaaaaaaa", UiStyle.Plain)], 10);
        // Row 0 must be exactly 10 wide, nothing beyond.
        Assert.Equal(10, Row(buffer, 0).Length);
    }

    [Fact]
    public void Write_stops_at_buffer_height()
    {
        var buffer = ScreenBuffer.Create(10, 2);
        int rows = StyledText.Write(buffer, 0, 0, [new TextRun("a b c d e", UiStyle.Plain)], 3);
        Assert.True(rows <= 2);
        Assert.Equal(2, buffer.Height);
    }

    [Fact]
    public void Write_empty_runs_writes_nothing()
    {
        var buffer = ScreenBuffer.Create(10, 5);
        int rows = StyledText.Write(buffer, 0, 0, [], 10);
        Assert.Equal(0, rows);
        Assert.Equal("", Row(buffer, 0));
    }

    [Fact]
    public void Write_preserves_styles_per_run()
    {
        var buffer = ScreenBuffer.Create(30, 3);
        StyledText.Write(buffer, 0, 0, [new TextRun("red", Red), new TextRun("blue", Blue)], 30);
        Assert.Equal(Red, buffer.ReadCell(0, 0).Style);
        Assert.Equal(Red, buffer.ReadCell(2, 0).Style);
        Assert.Equal(Blue, buffer.ReadCell(4, 0).Style);
    }

    [Fact]
    public void Write_handles_wide_characters_without_overlap()
    {
        var buffer = ScreenBuffer.Create(20, 3);
        StyledText.Write(buffer, 0, 0, [new TextRun("日本", UiStyle.Plain)], 20);
        // 日 at col 0-1, 本 at col 2-3; col 4 must be blank.
        Assert.Equal(new Rune('日'), buffer.ReadCell(0, 0).Rune);
        Assert.Equal(new Rune('本'), buffer.ReadCell(2, 0).Rune);
        Assert.Equal(default(Rune), buffer.ReadCell(4, 0).Rune);
    }

    // ---------- WritePadded ----------

    [Theory]
    [InlineData(TextAlignment.Left, 0)]
    [InlineData(TextAlignment.Center, 3)]
    [InlineData(TextAlignment.Right, 6)]
    public void WritePadded_pads_to_width(TextAlignment alignment, int expectedColumn)
    {
        var buffer = ScreenBuffer.Create(20, 3);
        StyledText.WritePadded(buffer, 0, 0, "ab", UiStyle.Plain, 8, alignment);
        Assert.Equal(expectedColumn, FirstNonSpaceColumn(buffer, 0));
    }

    [Fact]
    public void WritePadded_truncates_by_display_width_not_char_count()
    {
        var buffer = ScreenBuffer.Create(20, 3);
        // "日本語" is 6 columns; width 5 keeps 日 (2) + 本 (2) = 4, drops 本.
        StyledText.WritePadded(buffer, 0, 0, "日本語", UiStyle.Plain, 5);
        Assert.Equal(new Rune('日'), buffer.ReadCell(0, 0).Rune);
        Assert.Equal(new Rune('本'), buffer.ReadCell(2, 0).Rune);
        Assert.Equal(default(Rune), buffer.ReadCell(4, 0).Rune);
    }

    // ---------- WriteWrapped ----------

    [Fact]
    public void WriteWrapped_keeps_styles_per_paragraph()
    {
        var buffer = ScreenBuffer.Create(40, 10);
        int rows = StyledText.WriteWrapped(
            buffer, 0, 0,
            [new TextRun("first paragraph", Red), new TextRun("second paragraph", Blue)],
            20);
        Assert.Equal(2, rows);
        Assert.Equal("first paragraph", Row(buffer, 0));
        Assert.Equal("second paragraph", Row(buffer, 1));
        Assert.Equal(Red, buffer.ReadCell(0, 0).Style);
        Assert.Equal(Blue, buffer.ReadCell(0, 1).Style);
    }

    [Fact]
    public void WriteWrapped_hard_breaks_long_words()
    {
        var buffer = ScreenBuffer.Create(20, 10);
        int rows = StyledText.WriteWrapped(buffer, 0, 0, [new TextRun("abcdefghijklm", Red)], 5);
        Assert.Equal(3, rows);
        Assert.Equal("abcde", Row(buffer, 0));
        Assert.Equal("fghij", Row(buffer, 1));
        Assert.Equal("klm", Row(buffer, 2));
    }

    // ---------- TextRun ----------

    [Fact]
    public void TextRun_width_counts_display_columns()
    {
        // 日 and 本 are each 2 columns (CJK), so 2 runes = 4 columns total.
        Assert.Equal(4, new TextRun("日本", UiStyle.Plain).Width);
        Assert.True(new TextRun("e\u0301", UiStyle.Plain).Width == 1, $"e-acute width was {new TextRun("e\u0301", UiStyle.Plain).Width}");
        Assert.True(new TextRun("\U0001F469\u200D\U0001F4BB", UiStyle.Plain).Width == 2, $"zwj width was {new TextRun("\U0001F469\u200D\U0001F4BB", UiStyle.Plain).Width}");
    }

    [Fact]
    public void TextRun_concat_merges_equal_styles()
    {
        var merged = TextRun.Concat([new TextRun("ab", Red), new TextRun("cd", Red), new TextRun("ef", Blue)]);
        Assert.Equal(2, merged.Count);
        Assert.Equal("abcd", merged[0].Text);
        Assert.Equal("ef", merged[1].Text);
    }

    [Fact]
    public void TextRun_concat_skips_empty_runs()
    {
        var merged = TextRun.Concat([new TextRun("", Red), new TextRun("x", Red)]);
        Assert.Single(merged);
    }

    private static int DisplayWidth(string s)
    {
        int w = 0;
        foreach (var rune in s.EnumerateRunes()) w += CharacterWidth.Width(rune);
        return w;
    }

    private static int FirstNonSpaceColumn(ScreenBuffer b, int row)
    {
        for (int i = 0; i < b.Width; i++)
        {
            var rune = b.ReadCell(i, row).Rune;
            if (rune != default && rune != (Rune)' ') return i;
        }

        return -1;
    }
}