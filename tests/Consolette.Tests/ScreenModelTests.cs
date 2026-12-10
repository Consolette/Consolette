using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>The terminal in memory has to behave like a real one, else the tests of everything that moves prove nothing.</summary>
public sealed class ScreenModelTests
{
    private static TestTerminal After(string codes, int width = 10, int height = 4)
    {
        var terminal = new TestTerminal(width, height);
        terminal.Write(codes);
        return terminal;
    }

    private static string Text(TestTerminal terminal) =>
        string.Join("|", terminal.GetScreenText().Split('\n').Select(r => r.TrimEnd())).TrimEnd('|');

    [Fact]
    public void It_scrolls_when_the_last_row_is_full() =>
        Assert.Equal("2|3|4|5", Text(After("1\r\n2\r\n3\r\n4\r\n5")));

    [Fact]
    public void A_full_row_does_not_begin_a_new_one_before_the_next_character()
    {
        Assert.Equal("0123456789|x", Text(After("0123456789\r\nx")));
        Assert.Equal("0123456789|x", Text(After("0123456789x")));
        Assert.Equal("x123456789", Text(After("0123456789\rx")));
    }

    [Fact]
    public void It_erases_from_the_cursor()
    {
        Assert.Equal("one|t", Text(After("one\r\ntwo\r\nthree\x1b[1A\r\x1b[1C\x1b[J")));
        Assert.Equal("on|two", Text(After("one\r\ntwo\x1b[1A\r\x1b[2C\x1b[K")));
    }

    [Fact]
    public void It_knows_the_cursor_and_the_tab()
    {
        TestTerminal terminal = After("\x1b[?25l\x1b]9;4;1;40\x1b\\");
        Assert.False(terminal.CursorVisible);
        Assert.Equal("1;40", terminal.TabProgress);
        terminal.Write("\x1b[?25h\x1b]9;4;0;0\x07");
        Assert.True(terminal.CursorVisible);
        Assert.Null(terminal.TabProgress);
    }

    [Fact]
    public void Long_rows_wrap_when_the_window_gets_narrower()
    {
        TestTerminal terminal = After("0123456789\r\nab");
        terminal.Resize(6, 4);
        Assert.Equal("012345|6789|ab", Text(terminal));
        terminal.Write("c");
        Assert.Equal("012345|6789|abc", Text(terminal));
    }
}
