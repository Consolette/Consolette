using Xunit;

namespace Consolette.Tests;

/// <summary>Reading the output of other programs with <see cref="UI.Ansi"/>.</summary>
public sealed class AnsiCodesTests
{
    private static UiStyle StyleOf(string code) => new AnsiText($"\e[{code}mx").Runs[0].Style;

    [Theory]
    [InlineData("\e[1mBuild\e(B\e[m done", "Build done")] // tput sgr0
    [InlineData("a\e)0b\e*Bc\e+Bd\e#8e\e%Gf\e Fg", "abcdefg")]
    [InlineData("a\e=b\e>c\e7d\e8e\eMf\ecg", "abcdefg")]
    [InlineData("a\e(", "a")]
    [InlineData("a\e", "a")]
    [InlineData("a\e]0;title\ab\e]8;;https://a.example\e\\c\e]8;;\e\\d\ePq#1\e\\e", "abcde")]
    public void Codes_leave_no_letters_behind(string text, string expected)
    {
        Assert.Equal(expected, UI.Ansi(text).ToText(40));
        Assert.Equal(expected, UI.Line(text).ToText(40));
    }

    [Theory]
    [InlineData("10%\r20%\r30%\n", "30%")]
    [InlineData("\e[32m10%\e[0m\r\e[32m20%\e[0m\r\e[32m30%\e[0m\n", "30%")]
    [InlineData("first\n\e[32m10%\e[0m\r\e[32m20%\e[0m\nlast", "first\n20%\nlast")]
    [InlineData("first\n10\e[32m%\e[0m\r20%", "first\n20%")]
    [InlineData("100%\e[0m\r\e[0m\nnext", "100%\nnext")] // nothing was written over it
    [InlineData("a\e[0m\r\r\nb\r", "a\nb")]
    [InlineData("a\n\e[32mb\n\e[0m", "a\nb")] // the end of the text is behind a code
    [InlineData("a\ab\bc", "abc")]
    public void Only_the_last_text_of_a_row_counts(string text, string expected) => Assert.Equal(expected, UI.Ansi(text).ToText(40));

    [Theory]
    [InlineData("\e[1mNAME\e[0m   SIZE\n\e[31mapi\e[0m\t  12  \n", "NAME   SIZE\napi\t  12  ")]
    [InlineData("see \e]8;;https://example.com\e\\the docs\e]8;;\e\\", "see the docs")]
    [InlineData("10%\r\e[32m20%\e[0m", "20%")]
    [InlineData("\e[31m\e[0m", "")]
    public void The_text_without_colors_keeps_its_blanks_and_tabs(string text, string expected) => Assert.Equal(expected, UI.Ansi(text).PlainText);

    [Fact]
    public void The_text_without_colors_is_not_broken_into_rows()
    {
        string line = new('x', 100_000);
        Assert.Equal(line, UI.Ansi($"\e[31m{line}\e[0m").PlainText);
    }

    [Fact]
    public void Numbers_with_colons_belong_together()
    {
        UiStyle warm = UiStyle.Plain.Color(UiColor.Rgb(255, 100, 0));
        Assert.Equal(UiStyle.Plain.Underline(), StyleOf("4:3"));
        Assert.Equal(UiStyle.Plain, StyleOf("4;4:0"));
        Assert.Equal(warm, StyleOf("38:2::255:100:0"));
        Assert.Equal(warm, StyleOf("38:2:255:100:0"));
        Assert.Equal(warm, StyleOf("38;2;255;100;0"));
        Assert.Equal(warm.Bold(), StyleOf("38:2::255:100:0;1"));
        Assert.Equal(UiStyle.Plain.On(UiColor.Ansi256(208)).Bold(), StyleOf("48:5:208;1"));
    }

    [Fact]
    public void The_color_of_an_underline_is_not_read_as_something_else()
    {
        Assert.Equal(UiStyle.Plain, StyleOf("58;5;1"));
        Assert.Equal(UiStyle.Plain, StyleOf("58:5:1"));
        Assert.Equal(UiStyle.Plain, StyleOf("58:2::1:4:7"));
        Assert.Equal(UiStyle.Plain.Underline(), StyleOf("58;2;1;4;7;4"));
        Assert.Equal(UiStyle.Plain.Underline(), StyleOf("4;59"));
    }

    [Fact]
    public void A_link_keeps_its_whole_address()
    {
        foreach (string end in new[] { "\a", "\e\\" })
            Assert.Equal(@"note:a\b\", new AnsiText($"\e]8;id=1;note:a\\b\\{end}x").Runs[0].Style.LinkAddress);
        foreach (string broken in new[] { "\e]8;", "\e]8;;", "\e]8;;note:a", "\e]8;;note:a\e", "\e[", "\e[1" })
            Assert.Equal("x", UI.Ansi("x" + broken).ToText(40));
    }

    [Fact]
    public void Long_and_broken_codes_do_no_harm()
    {
        Assert.Equal(UiStyle.Plain.Bold(), StyleOf(string.Join(';', Enumerable.Repeat("0", 60)) + ";1"));
        Assert.Equal(UiStyle.Plain, StyleOf("1;"));
        Assert.Equal(UiStyle.Plain, StyleOf(""));
        Assert.Equal(UiStyle.Plain, StyleOf("38;2;1"));
        Assert.Equal(UiStyle.Plain, StyleOf("38;5"));
        Assert.Equal(UiStyle.Plain, StyleOf("38"));
        Assert.Equal(UiStyle.Plain, StyleOf("99999999999"));
        Assert.Equal(UiStyle.Plain, StyleOf(">4;1")); // about keys, not about colors
    }

    [Fact]
    public void A_code_with_very_many_colors_is_read_quickly()
    {
        string code = $"\e[{string.Join(';', Enumerable.Repeat("38;5;1", 100_000))};38;2;1;2;3mx";
        Speed.AssertFast(400, () => Assert.Equal(UiColor.Rgb(1, 2, 3), new AnsiText(code).Runs[0].Style.Foreground));
    }

    [Fact]
    public void A_long_progress_line_is_read_quickly()
    {
        string log = string.Concat(Enumerable.Repeat("a line of the log\n", 20_000)) + string.Concat(Enumerable.Range(0, 20_000).Select(i => $"\r\e[32m{i}\e[0m"));
        Speed.AssertFast(400, () => Assert.Equal("19999", new AnsiText(log).Runs[^1].Text));
    }

    [Fact]
    public void A_value_behind_a_backslash_is_no_escape()
    {
        (string name, string share, string rocket) = ("<none>", "\\server", "rocket");
        Assert.Equal("DOMAIN\\<none>", UI.Markup($"DOMAIN\\{name}").ToText());
        Assert.Equal("C:\\\\server", UI.Markup($"C:\\{share}").ToText());
        Assert.Equal("\\:rocket:", UI.Markup($"\\:{rocket}:").ToText());
        Assert.Equal("<b> \\ :rocket:", UI.Markup($"\\<b> \\\\ \\:rocket:").ToText());
        Assert.Equal("<b>", UI.Markup("\\<b>").ToText());
    }

    [Fact]
    public void Many_signs_in_a_text_with_tags_are_read_quickly()
    {
        string code = string.Concat(Enumerable.Repeat("if a < b then c\nif a <b then c\n", 20_000)) + "x > y";
        Speed.AssertFast(300, () => Assert.Equal(code, UI.Markup(code).PlainText));
    }
}
