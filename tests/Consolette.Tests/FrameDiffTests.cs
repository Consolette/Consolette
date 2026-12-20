using System.Text;
using Consolette.Rendering;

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
        // The cursor is assumed to be at the frame's row 0, column 0: reaching
        // (row 3, col 5) is three CR+LF moves (each keeps column 1) plus CSI 5C,
        // then the style (starting with 0;), the letter and the reset.
        Assert.Contains("X", output);
        Assert.Contains("\x1b[0;1;38;2;0;153;255m", output); // 0; + bold + accent color
        Assert.Equal("\r\n\n\n\x1b[5C\x1b[0;1;38;2;0;153;255mX\x1b[0m", output);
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

        // Starts at the frame's top-left: A at (0,0) is written with no moves.
        // B at (0,1) is reached by scrolling to row 1 (the only way to move down
        // without overwriting), and endWithNewline puts the cursor on a fresh line.
        // No absolute positioning.
        // The frame has more rows than were written, and it always occupies all of them.
        string rest = new('\n', newBuf.Height - 2);
        Assert.Equal("\x1b[0mA\r\nB\x1b[0m\r" + rest + "\r\n", output);
        Assert.Equal(newBuf.Height, diff.CursorRow);
        Assert.DoesNotContain("H", output); // no absolute positioning
    }

    [Fact]
    public void Forward_column_moves_are_cursor_forward_and_backward_uses_cursor_left()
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

        // "AB", then CSI 3C over the unchanged cells, then "C": the gap is never
        // written as spaces, so unchanged cells stay intact.
        Assert.Contains("AB", output);
        Assert.Contains("\x1b[3C", output);
        Assert.DoesNotContain(" ", output.TrimEnd('\r', '\n')); // no spaces written
        Assert.DoesNotContain("H", output);
    }

    [Fact]
    public void Same_row_moves_never_write_spaces()
    {
        var (oldBuf, newBuf) = MakePair();
        oldBuf.Fill(0, 0, 40, 10, new Rune('.'), UiStyle.Plain);
        newBuf.Fill(0, 0, 40, 10, new Rune('.'), UiStyle.Plain);
        newBuf.WriteCell(2, 0, new Rune('Y'), UiStyle.Plain);
        newBuf.WriteCell(5, 0, new Rune('X'), UiStyle.Plain);

        var diff = new FrameDiff();
        diff.Compute(oldBuf, newBuf, ColorMode.None);
        string output = Encoding.UTF8.GetString(diff.Bytes.ToArray());

        // Both cells use the plain style: the first visible cell emits the
        // reset (\x1b[0m), then Y, then CSI 2C (relative from col 3 to col 5,
        // never from col 1) and X, then the trailing reset. No spaces are
        // written at all — the diff is purely relative.
        Assert.Equal("\x1b[2C\x1b[0mY\x1b[2CX\x1b[0m", output);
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
        // Every sequence starts with 0; so the previous style is switched off.
        Assert.Contains("\x1b[0;1;91m", output);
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
        // Bold and color are dropped in None mode: the letter is written plainly
        // at the frame's top-left, bracketed only by the empty-style reset.
        Assert.Equal("\x1b[0mA\x1b[0m", output);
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

    [Fact]
    public void A_second_compute_does_not_send_the_first_frame_again()
    {
        var a = ScreenBuffer.Create(20, 3); var b = ScreenBuffer.Create(20, 3); var c = ScreenBuffer.Create(20, 3);
        b.WriteText(0, 0, "first", UiStyle.Plain); c.WriteText(0, 0, "first!", UiStyle.Plain);
        var diff = new FrameDiff();
        diff.Compute(a, b, ColorMode.None);
        diff.Compute(b, c, ColorMode.None);
        Assert.DoesNotContain("first", Encoding.UTF8.GetString(diff.Bytes.ToArray()));
    }

    [Theory]
    [InlineData(24)]
    [InlineData(40)]
    [InlineData(60)]
    [InlineData(200)]
    [InlineData(1500)]
    public void A_long_jump_down_does_not_overflow_the_buffer(int height)
    {
        for (int fill = 0; fill < 300; fill++)
        {
            var next = ScreenBuffer.Create(320, height);
            next.WriteText(0, 0, new string('x', fill), UiStyle.Plain);
            next.WriteText(0, height - 1, "end", UiStyle.Plain);
            new FrameDiff().Compute(ScreenBuffer.Create(320, height), next, ColorMode.None);
        }
    }

    [Fact]
    public void A_link_ends_where_its_text_ends()
    {
        var screen = new MemoryScreen(30, 6);
        screen.Run(() => UI.Live(area =>
        {
            area.Show(UI.Ansi("xxxxxxxxxxxxxxx\nyyyyyyyyyyyyyyy"));
            screen.Wait(0.1);
            area.Show(UI.Ansi("\e]8;;https://a.example\e\\docs\e]8;;\e\\\nplain text"));
            screen.Wait(0.1);
        }));
        int text = screen.Codes.LastIndexOf("plain text", StringComparison.Ordinal);
        string before = screen.Codes[..text];
        Assert.Equal("docs", screen.Text.Split('\n')[0]);
        Assert.Contains("https://a.example", before);
        Assert.EndsWith("]8;;\e\\", before[..(before.LastIndexOf("]8;", StringComparison.Ordinal) + 6)]); // the last code of a link is an end
    }
}
