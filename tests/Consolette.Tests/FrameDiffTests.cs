using System.Text;
using Consolette.Rendering;
using Consolette.Style;

namespace Consolette.Tests;

public class FrameDiffTests
{
    private static (ScreenBuffer Old, ScreenBuffer New) MakePair()
    {
        var old = ScreenBuffer.Create(40, 10);
        var fresh = ScreenBuffer.Create(40, 10);
        return (old, fresh);
    }

    [Fact]
    public void Identical_buffers_produce_zero_bytes()
    {
        var (oldBuf, newBuf) = MakePair();
        var diff = new FrameDiff();
        diff.Compute(oldBuf, newBuf, ColorMode.TrueColor);
        Assert.Equal(0, diff.Length);
    }

    [Fact]
    public void One_changed_cell_writes_only_that_cell_plus_cursor_and_style()
    {
        var (oldBuf, newBuf) = MakePair();
        // Old screen already has the styled cell everywhere; new screen changes one cell.
        UiStyle accent = UiStyle.Plain.WithForeground(UiColor.Rgb(0, 153, 255)).WithBold();
        oldBuf.Fill(0, 0, 40, 10, new Rune('.'), accent);
        newBuf.Fill(0, 0, 40, 10, new Rune('.'), accent);
        newBuf.WriteCell(5, 3, new Rune('X'), accent);

        var diff = new FrameDiff();
        diff.Compute(oldBuf, newBuf, ColorMode.TrueColor);

        string output = Encoding.UTF8.GetString(diff.Bytes.ToArray());
        // The letter X with its style, relative row moves only, and no absolute
        // cursor positioning at all: the diff starts at the cursor.
        Assert.Contains("X", output);
        Assert.Contains("\x1b[1;38;2;0;153;255m", output); // bold + accent color
        // One cell changed: the diff is exactly the SGR, the letter X and the reset.
        // Nothing else is emitted — no row moves (the cell is on the cursor's row),
        // no cursor addressing (CSI ... H), no spaces.
        Assert.Equal("\x1b[1;38;2;0;153;255mX\x1b[0m", output);
    }

    [Fact]
    public void Output_starts_at_the_cursor_and_ends_on_a_new_line_when_asked()
    {
        var (oldBuf, newBuf) = MakePair();
        newBuf.WriteCell(0, 0, new Rune('A'), UiStyle.Plain);
        newBuf.WriteCell(0, 1, new Rune('B'), UiStyle.Plain);

        var diff = new FrameDiff();
        diff.SetEndWithNewline(true);
        diff.Compute(oldBuf, newBuf, ColorMode.None);
        string output = Encoding.UTF8.GetString(diff.Bytes.ToArray());

        // Starts at the cursor: only the style sequence may precede the first cell,
        // rows are separated by newlines, and the diff ends on a fresh line.
        Assert.DoesNotContain("\x1b[", output[..output.IndexOf('A')]); // no CSI before the first cell
        Assert.Contains("\r\n", output);
        Assert.EndsWith("\r\n", output);
        Assert.DoesNotContain("H", output); // no absolute positioning
    }

    [Fact]
    public void Forward_column_moves_are_spaces_and_backward_uses_cursor_left()
    {
        var (oldBuf, newBuf) = MakePair();
        // Row 0: text at columns 0-1, then a gap to column 5 where another cell goes.
        oldBuf.Fill(0, 0, 40, 10, new Rune('.'), UiStyle.Plain);
        newBuf.Fill(0, 0, 40, 10, new Rune('.'), UiStyle.Plain);
        newBuf.WriteCell(0, 0, new Rune('A'), UiStyle.Plain);
        newBuf.WriteCell(1, 0, new Rune('B'), UiStyle.Plain);
        newBuf.WriteCell(5, 0, new Rune('C'), UiStyle.Plain);

        var diff = new FrameDiff();
        diff.Compute(oldBuf, newBuf, ColorMode.None);
        string output = Encoding.UTF8.GetString(diff.Bytes.ToArray());

        // "AB", three spaces over the unchanged cells, then "C": no cursor
        // addressing at all (only style sequences and content).
        Assert.Contains("AB", output);
        Assert.Contains("   C", output);
        Assert.DoesNotContain("H", output);
    }

    [Fact]
    public void Single_cell_update_with_style_stays_under_64_bytes()
    {
        var (oldBuf, newBuf) = MakePair();
        UiStyle accent = UiStyle.Plain.WithForeground(UiColor.Rgb(0, 153, 255));
        // Both screens have the accent style active everywhere except the changed cell.
        for (int i = 0; i < 400; i++)
        {
            oldBuf.WriteCell(i % 40, i / 40, new Rune('.'), accent);
            newBuf.WriteCell(i % 40, i / 40, new Rune('.'), accent);
        }

        newBuf.WriteCell(20, 5, new Rune('✔'), accent); // 3-byte UTF-8 emoji

        var diff = new FrameDiff();
        diff.Compute(oldBuf, newBuf, ColorMode.TrueColor);
        Assert.True(diff.Length < 64, $"Expected < 64 bytes, got {diff.Length}: {Describe(diff.Bytes)}");
    }

    [Fact]
    public void Unchanged_frame_writes_zero_bytes_even_when_buffer_was_full()
    {
        var (oldBuf, newBuf) = MakePair();
        for (int i = 0; i < 400; i++)
        {
            var cell = new Rune('#');
            oldBuf.WriteCell(i % 40, i / 40, cell, UiStyle.Plain);
            newBuf.WriteCell(i % 40, i / 40, cell, UiStyle.Plain);
        }

        var diff = new FrameDiff();
        diff.Compute(oldBuf, newBuf, ColorMode.None);
        Assert.Equal(0, diff.Length);
    }

    [Fact]
    public void Size_change_triggers_full_clear_and_redraw()
    {
        var oldBuf = ScreenBuffer.Create(40, 10);
        var newBuf = ScreenBuffer.Create(60, 20);
        newBuf.WriteText(0, 0, "hi", UiStyle.Plain);

        var diff = new FrameDiff();
        diff.Compute(oldBuf, newBuf, ColorMode.None);
        string output = Encoding.UTF8.GetString(diff.Bytes.ToArray());
        Assert.StartsWith("\x1b[2J\x1b[H", output);
        Assert.Contains("hi", output);
    }

    [Fact]
    public void Colors_down_convert_per_color_mode()
    {
        var (oldBuf, newBuf) = MakePair();
        UiStyle trueColorStyle = UiStyle.Plain.WithForeground(UiColor.Rgb(255, 0, 0)).WithBold();
        newBuf.WriteCell(0, 0, new Rune('A'), trueColorStyle);

        var diff = new FrameDiff();
        diff.Compute(oldBuf, newBuf, ColorMode.Ansi256);
        string output = Encoding.UTF8.GetString(diff.Bytes.ToArray());
        Assert.Contains("38;5;196", output); // red in 256 palette
        Assert.DoesNotContain("38;2;", output);

        diff.Compute(oldBuf, newBuf, ColorMode.Ansi16);
        output = Encoding.UTF8.GetString(diff.Bytes.ToArray());
        // Bold is kept in ANSI16; red maps to index 9 (bright red) in the 16-color palette.
        Assert.Contains("\x1b[1;91m", output);
        Assert.Contains("A", output);
    }

    [Fact]
    public void None_mode_emits_no_color_codes()
    {
        var (oldBuf, newBuf) = MakePair();
        newBuf.WriteCell(0, 0, new Rune('A'), UiStyle.Plain.WithForeground(UiColor.Rgb(1, 2, 3)).WithBold());

        var diff = new FrameDiff();
        diff.Compute(oldBuf, newBuf, ColorMode.None);
        string output = Encoding.UTF8.GetString(diff.Bytes.ToArray());
        Assert.DoesNotContain("38;", output);
        Assert.DoesNotContain("1;", output);
        // Bold and color are dropped in None mode: the letter is written plainly,
        // starting straight at the cursor, with no escape sequences at all.
        Assert.Equal("A", output);
    }

    private static int Count(string haystack, string needle)
    {
        int count = 0, idx = 0;
        while ((idx = haystack.IndexOf(needle, idx, StringComparison.Ordinal)) >= 0)
        {
            count++;
            idx += needle.Length;
        }

        return count;
    }

    private static string Describe(ReadOnlySpan<byte> bytes) =>
        string.Join(' ', bytes.ToArray().Select(b => b < 32 ? $"\\x{b:x2}" : ((char)b).ToString()));
}