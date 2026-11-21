using Consolette.Rendering;
using Consolette.Style;

namespace Consolette.Tests;

public class TestTerminalTests
{
    [Fact]
    public void Parses_cursor_moves_and_text()
    {
        var term = new TestTerminal(20, 5);
        term.Write("\x1b[2;3Hhi");
        Assert.Equal("  hi", term.GetRowText(1));
        Assert.Equal(4, term.CursorColumn); // 2 (0-based) + 2 chars
        Assert.Equal(1, term.CursorRow);
    }

    [Fact]
    public void Erase_line_clears_from_cursor()
    {
        var term = new TestTerminal(20, 3);
        term.Write("abcdef");
        term.Write("\x1b[1;3H\x1b[K");
        Assert.Equal("ab", term.GetRowText(0));
    }

    [Fact]
    public void Full_clear_resets_screen()
    {
        var term = new TestTerminal(20, 3);
        term.Write("text");
        term.Write("\x1b[2J");
        Assert.Equal("", term.GetRowText(0));
    }

    [Fact]
    public void Tracks_sgr_state()
    {
        var term = new TestTerminal(20, 3);
        term.Write("\x1b[1;31mX");
        Assert.Equal('X', term.GetScreenText()[0]);
        Assert.True(term.ActiveStyle.IsBold);
        Assert.Equal(UiColor.Ansi16(1), term.ActiveStyle.Foreground);
        // After a reset, the active style is plain again.
        term.Write("\x1b[0m");
        Assert.True(term.ActiveStyle.IsEmpty);
    }

    [Fact]
    public void Works_as_library_output()
    {
        var term = new TestTerminal(40, 8); // one line more than the frame: it ends on a fresh line
        var buffer = ScreenBuffer.Create(40, 5);
        // Relative diffs anchor the first cell at the cursor, so content written
        // after a blank frame starts at the top-left of the screen.
        buffer.WriteText(0, 0, "rendered", UiStyle.Plain.WithForeground(UiColor.Ansi256(208)));

        var output = term.CreateOutput();
        var diff = new FrameDiff();
        var blank = ScreenBuffer.Create(40, 5);
        // endWithNewline keeps the terminal cursor on a fresh line below the
        // content, exactly like UI.PrintBuffer does for printed frames.
        diff.SetEndWithNewline(true);
        diff.Compute(blank, buffer, ColorMode.Ansi256);
        output.Write(diff.Bytes);
        output.Flush();

        // Relative diff: the leading blank cell is skipped, text starts at the cursor.
        // The text lands at the top-left; the endWithNewline CR+LF simply leaves
        // the model's cursor on the line below the 5-row frame.
        Assert.Equal("rendered", term.GetRowText(0));
        Assert.Equal(UiColor.Ansi256(208), term.GetStyle(0, 0).Foreground);
        Assert.Equal(5, term.CursorRow);
        Assert.Equal(0, term.CursorColumn);
    }

    [Fact]
    public void FindRow_locates_text()
    {
        var term = new TestTerminal(40, 5);
        term.Write("\x1b[3;1Hneedle here");
        Assert.Equal(2, term.FindRow("needle"));
        Assert.Equal(-1, term.FindRow("missing"));
    }

    [Fact]
    public void Invalid_size_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TestTerminal(0, 10));
    }
}