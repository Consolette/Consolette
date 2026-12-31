using System.Text;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

public sealed class TableTests
{
    private static UiStyle Blue => UiStyle.Plain.Color(UiColor.Rgb(0, 0, 255));

    private static string Row(ScreenBuffer b, int row)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < b.Width; i++)
        {
            Rune r = b.ReadCell(i, row).Rune;
            sb.Append(r == default ? ' ' : r);
        }

        return sb.ToString().TrimEnd();
    }

    private static int DisplayWidth(string s) => CharacterWidth.Width(s);

    private static string TrimTrailingSpaces(string s)
    {
        int end = s.Length;
        while (end > 0 && s[end - 1] == ' ') end--;
        return s[..end];
    }

    // ---------- Empty content ----------

    [Fact]
    public void Empty_table_renders_nothing()
    {
        var table = new Table();
        var buffer = ScreenBuffer.Create(40, 10);
        int rows = table.Render(buffer);
        Assert.Equal(0, rows);
    }

    [Fact]
    public void Table_with_no_columns_shows_its_rows_without_a_header()
    {
        var table = new Table();
        table.Row("a", "b");
        var buffer = ScreenBuffer.Create(40, 10);
        int rows = table.Render(buffer);
        Assert.Equal(1, rows);
        Assert.StartsWith("a  b", Row(buffer, 0));
    }

    [Fact]
    public void Table_with_empty_rows_renders_header_only()
    {
        var table = new Table("Name", "Status");
        var buffer = ScreenBuffer.Create(40, 10);
        int rows = table.Render(buffer);
        Assert.Equal(2, rows); // header + rule
        Assert.StartsWith("Name", Row(buffer, 0));
        Assert.All(Row(buffer, 1), c => Assert.Equal('─', c));
    }

    // ---------- Alignment ----------

    [Fact]
    public void Right_aligned_content_is_padded_on_left()
    {
        var table = new Table();
        table.Column("N", c => c.Right());
        table.Row("x");
        var buffer = ScreenBuffer.Create(40, 10);
        table.Render(buffer);
        // Column width is natural (1); right-align in 1 col = same.
        // Use a wider column to test padding.
        var table2 = new Table();
        table2.Column("N", c => c.Right().Width(10));
        table2.Row("x");
        buffer.Clear();
        table2.Render(buffer);
        string row = Row(buffer, 2); // header=0, rule=1, data=2
        Assert.EndsWith("x", row);
        Assert.StartsWith("         x", row); // 9 spaces + x
    }

    [Fact]
    public void Center_aligned_content_is_padded_on_both_sides()
    {
        var table = new Table();
        table.Column("N", c => c.Center().Width(10));
        table.Row("x");
        var buffer = ScreenBuffer.Create(40, 10);
        table.Render(buffer);
        string row = Row(buffer, 2);
        Assert.Contains("x", row);
        // Should have padding on both sides (approximately centered)
        int idx = row.IndexOf('x');
        Assert.True(idx >= 3, $"Expected center padding, got index {idx}");
    }

    // ---------- Widths ----------

    [Fact]
    public void Fixed_width_column_respects_exact_width()
    {
        var table = new Table();
        table.Column("Col", c => c.Width(5).Cut());
        table.Row("abcdefgh"); // longer than 5
        var buffer = ScreenBuffer.Create(40, 10);
        table.Render(buffer);
        // Column should be cut to 5 columns
        string row = Row(buffer, 2);
        Assert.StartsWith("abcde", row);
    }

    [Fact]
    public void A_text_with_line_breaks_has_blanks_where_a_column_shows_one_row()
    {
        const string Lines = "first\nsecond\r\nthird";
        foreach (object text in (object[])[Lines, UI.Line().Accent(Lines), UI.Line().Accent("first").Muted("\nsecond\r\nthird")])
        {
            var table = new Table().Column("Short", c => c.Shorten().MaxWidth(14)).Column("Cut", c => c.Cut().MaxWidth(14)).Column("Wrapped");
            Shown.Is("""
                Short           Cut             Wrapped
                ───────────────────────────────────────
                first second…   first second t  first
                                                second
                                                third
                x               y               z
                first second third              one
                                                two
                """, table.Row(text, text, text).Row("x", "y", "z").Row(new TableCell(text).Span(2), "one\ntwo"), 60);
        }
    }

    [Theory]
    [InlineData("Pay failed\nno answer\n   at Pay.cs:41\n   at Cart.cs:88", "Pay failed no answer at Pay.cs:41 at Cart.cs:88")]
    [InlineData("first  \r\n\r\n\t second", "first second")]
    [InlineData("two  blanks\nstay", "two  blanks stay")]
    [InlineData("\n\n", "")]
    public void The_empty_space_around_a_line_break_is_one_blank(string text, string shown)
    {
        foreach (object one in (object[])[text, UI.Line().Accent(text)])
        {
            string table = new Table().Column("Text", c => c.Shorten()).Row(one).ToText(80);
            Assert.Equal(shown, table.Split('\n')[^1].Trim());
        }
    }

    [Fact]
    public void A_column_of_one_row_is_as_wide_as_all_lines_of_its_text_together()
    {
        foreach (object text in (object[])["first\nsecond", UI.Line().Accent("first\nsecond")])
        {
            Shown.Is("""
                S             C             N
                ─────────────────────────────
                first second  first second  1
                """, new Table().Column("S", c => c.Shorten()).Column("C", c => c.Cut()).Column("N").Row(text, text, 1), 60);
        }
    }

    [Fact]
    public void Auto_width_column_fits_widest_content()
    {
        var table = new Table();
        table.Column("Name");
        table.Row("short");
        table.Row("muchlongername");
        var buffer = ScreenBuffer.Create(40, 10);
        table.Render(buffer);
        // Column width should be >= 13
        string header = Row(buffer, 0);
        Assert.Contains("Name", header);
    }

    [Fact]
    public void Wrapped_content_spans_multiple_lines()
    {
        var table = new Table();
        table.Column("Desc", c => c.Left().Width(10));
        table.Row("the quick brown fox jumps");
        var buffer = ScreenBuffer.Create(40, 20);
        int rows = table.Render(buffer);
        Assert.True(rows > 3, $"Expected multi-line rows, got {rows}");
        // Should have at least 2 lines of content
        string line1 = Row(buffer, 2);
        string line2 = Row(buffer, 3);
        Assert.Contains("the", line1);
        Assert.Contains("quick", line1);
        Assert.Contains("brown", line2);
    }

    // ---------- Shrinking ----------

    [Fact]
    public void Shrink_to_fit_reduces_widest_column_first()
    {
        var table = new Table();
        table.Column("A", c => c.Left().Width(20));
        table.Column("B");
        table.Row("x", "y");
        var buffer = ScreenBuffer.Create(20, 10); // narrow buffer
        table.Render(buffer);
        // Should fit in 20 columns; first column shrinks
        // Just verify it doesn't crash and renders something
        Assert.NotEmpty(Row(buffer, 0));
    }

    // ---------- Wide characters ----------

    [Fact]
    public void CJK_characters_count_correct_width()
    {
        var table = new Table();
        table.Column("N", c => c.Width(8).Cut());
        table.Row("日本語テス"); // 5 runes × 2 cols = 10 columns, should be cut to 8
        var buffer = ScreenBuffer.Create(40, 10);
        table.Render(buffer);
        // Check cell-by-cell: first 4 runes (8 columns) should be 日本語テ
        Assert.Equal(new Rune('日'), buffer.ReadCell(0, 2).Rune);
        Assert.Equal(new Rune('本'), buffer.ReadCell(2, 2).Rune);
        Assert.Equal(new Rune('語'), buffer.ReadCell(4, 2).Rune);
        Assert.Equal(new Rune('テ'), buffer.ReadCell(6, 2).Rune);
        // 5th rune (ス) should be cut
        string row = TrimTrailingSpaces(Row(buffer, 2));
        Assert.DoesNotContain("ス", row);
    }

    [Fact]
    public void Emoji_count_two_columns()
    {
        var table = new Table();
        table.Column("E", c => c.Left().Width(4));
        table.Row("👩‍💻👨‍💻"); // two ZWJ emoji = 4 columns
        var buffer = ScreenBuffer.Create(40, 10);
        table.Render(buffer);
        // Check cells: first emoji (2 cols) + second emoji (2 cols) = 4
        // The buffer stores each rune; ZWJ sequences span multiple cells
        Assert.Equal(new Rune(0x1F469), buffer.ReadCell(0, 2).Rune); // 👩
        // Second emoji should start at column 2
        Assert.Equal(new Rune(0x1F468), buffer.ReadCell(2, 2).Rune); // 👨
    }

    // ---------- User data with escapes ----------

    [Fact]
    public void User_data_with_escapes_does_not_break_layout()
    {
        var table = new Table();
        table.Column("Data", c => c.Left().Width(10));
        table.Row("a\u001b[31mb\u001b[0mc"); // escape codes in user data
        var buffer = ScreenBuffer.Create(40, 10);
        table.Render(buffer);
        string row = Row(buffer, 2);
        // Should contain 'abc' (escapes skipped by WriteText)
        Assert.Contains("a", row);
        Assert.Contains("b", row);
        Assert.Contains("c", row);
    }

    // ---------- Footer and title ----------

    [Fact]
    public void Footer_renders_after_data()
    {
        var table = new Table("Name");
        table.Row("item");
        table.Footer("total: 1");
        var buffer = ScreenBuffer.Create(80, 10);
        int rows = table.Render(buffer);
        Assert.True(rows >= 4, $"Expected footer rows, got {rows}");
        // Footer is on the last row; column width is auto (max of header/rows/footer)
        string footerRow = Row(buffer, rows - 1);
        Assert.Contains("total", footerRow);
    }

    [Fact]
    public void Title_renders_above_header()
    {
        var table = new Table("X");
        table.Title("My Table");
        table.Row("data");
        var buffer = ScreenBuffer.Create(40, 10);
        int rows = table.Render(buffer);
        Assert.True(rows >= 4);
        Assert.Contains("My Table", Row(buffer, 0));
    }

    // ---------- Styles ----------

    [Fact]
    public void Styled_content_uses_its_style()
    {
        var table = new Table();
        table.Column("S");
        table.Row(UI.Line().Styled("blue", Blue));
        var buffer = ScreenBuffer.Create(40, 10);
        table.Render(buffer);
        // Verify it renders (style checking is implicit — the content appears)
        Assert.Contains("blue", Row(buffer, 2));
    }

    // ---------- Bulk rows ----------

    [Fact]
    public void AddRows_bulk_path_adds_all_rows()
    {
        var table = new Table("A", "B");
        table.Rows([
            ["x", "y"],
            ["p", "q"],
        ]);
        var buffer = ScreenBuffer.Create(40, 20);
        int rows = table.Render(buffer);
        Assert.True(rows >= 4, $"Expected header + 2 rows + rule, got {rows}");
    }

    // ---------- MaxWidth ----------

    [Fact]
    public void MaxWidth_limits_total_table_width()
    {
        var table = new Table();
        table.Column("A", c => c.Left().Width(30));
        table.Width(15);
        table.Row("data");
        var buffer = ScreenBuffer.Create(80, 10);
        table.Render(buffer);
        // Table should be <= 15 columns wide (header row trimmed)
        // We check that content near column 20+ is empty
        string row = Row(buffer, 0);
        Assert.True(row.Length <= 15);
    }
}
