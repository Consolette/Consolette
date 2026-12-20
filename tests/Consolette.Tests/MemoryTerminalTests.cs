using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Both terminals in memory, the one of <see cref="UI.Record"/> and <see cref="TestTerminal"/>, show what a real one shows.</summary>
public sealed class MemoryTerminalTests
{
    [Theory]
    [InlineData("10%\r20%\r30%", "30%")]
    [InlineData("abc\rx", "xbc")]
    [InlineData("a\r\nb\nc", "a|b|c")]
    [InlineData("\e[31m1234567890\e[0mabc", "1234567890|abc")] // a color never moves the cursor
    [InlineData("1234567890\e[1Gx", "x234567890")]
    [InlineData("1234567890\b\bx", "1234567x90")]
    [InlineData("working..\e[2K\rdone", "done")]
    [InlineData("abcdef\e[1K", "")]
    [InlineData("abcdef\e[3D\e[1Kx", "   xef")]
    [InlineData("abcdef\e[3D\e[Kx", "abcx")]
    [InlineData("abcdef\e[3D\e[0Kx", "abcx")]
    [InlineData("abcdef\e[3Gx", "abxdef")]
    [InlineData("one\r\ntwo\r\nthree\e[2;2H\e[1J", "|  o|three")]
    [InlineData("one\r\ntwo\r\nthree\e[2;2H\e[J", "one|t")]
    [InlineData("one\r\ntwo\r\nthree\e[2J\e[Hx", "x")]
    [InlineData("one\r\ntwo\e[1dx", "onex|two")]
    [InlineData("a\tb", "a       b")]
    [InlineData("a\e\r\nb\ec\e", "a|b")] // ESC alone, and ESC c
    [InlineData("a\e[>4;1mb\e[?25lc\e]0;title\ad\ePq#0;~\e\\e", "abcde")]
    [InlineData("\e[1mBuild\e(B\e[m ok", "Build ok")]
    [InlineData("a\e#8b\e%Gc\e=d\e7e", "abcde")]
    [InlineData("語x\e[1Ga", "a x")]
    [InlineData("語x\e[2Ga", " ax")]
    [InlineData("語x\e[2G\e[K", "")]
    [InlineData("a語x\e[3G\e[1K", "   x")]
    [InlineData("a語\e[3G\e[J", "a")]
    public void The_screen_shows_what_a_terminal_shows(string codes, string expected)
    {
        var terminal = new TestTerminal(10, 4);
        terminal.Write(codes.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        Assert.Equal(expected, string.Join("|", terminal.GetRows().Select(row => row.TrimEnd())).TrimEnd('|'));
        Assert.Equal(expected, Rows(UI.Record(() => Console.Write(codes), width: 10).Text));
        Assert.Equal(expected, Rows(UI.Test(() => Console.Write(codes), width: 10, height: 4).Text));
    }

    private static string Rows(string text) => string.Join("|", text.Split('\n').Select(row => row.TrimEnd())).TrimEnd('|');

    [Theory]
    [InlineData("\e[1m", "\e[m")]
    [InlineData("\e[4:3m", "\e[4:0m")]
    [InlineData("\e[5m", "\e[25m")]
    [InlineData("\e[9m", "\e[29m")]
    [InlineData("\e[53m", "\e[55m")]
    [InlineData("\e[38:2::255:100:0m", "\e[39m")]
    [InlineData("\e[48;5;208m", "\e[49m")]
    public void Every_look_ends_with_its_code(string begin, string end)
    {
        var terminal = new TestTerminal(10, 4);
        terminal.Write($"{begin}x{end}y");
        Assert.NotEqual(UiStyle.Plain, terminal.GetStyle(0, 0));
        Assert.Equal(UiStyle.Plain, terminal.GetStyle(1, 0));
    }

    [Fact]
    public void The_normal_screen_comes_back_as_it_was()
    {
        var terminal = new TestTerminal(12, 3);
        terminal.Write("語 🚀 \e[1mx\e[0m\r\ny\e[?1049hfull screen\e[?1049lz");
        Assert.Equal(["語 🚀 x", "yz", ""], terminal.GetRows());
        Assert.Equal(UiStyle.Plain.Bold(), terminal.GetStyle(6, 0));
    }

    [Fact]
    public void A_row_that_wraps_never_cuts_a_character_in_two()
    {
        var terminal = new TestTerminal(10, 4);
        terminal.Write("abc語def");
        terminal.Resize(4, 4);
        Assert.Equal(["abc", "語de", "f"], terminal.GetRows().Take(3));
        terminal.Write("g");
        Assert.Equal("fg", terminal.GetRowText(2));
    }
}
