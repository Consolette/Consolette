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
        // Must contain the cursor move to row 4, col 6, the letter X, and one SGR sequence.
        Assert.Contains("\x1b[4;6H", output);
        Assert.Contains("X", output);
        Assert.Contains("\x1b[1;38;2;0;153;255m", output); // bold + accent color
        // The diff is minimal: cursor move + SGR + 'X' + reset and nothing else.
        Assert.Equal(3, Count(output, "\x1b[")); // cursor move, style, reset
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
        Assert.Contains("A", output);
        // Bold is dropped in None mode: the only sequences are cursor-move and reset.
        Assert.Equal("\x1b[1;1H\x1b[0mA\x1b[0m", output);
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