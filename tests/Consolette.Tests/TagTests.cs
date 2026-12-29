using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Tags with values in them, own tags, and signs that are no tags.</summary>
public class TagTests
{
    private const string Constant = "<b>x</b>";

    [Fact]
    public void A_value_can_be_the_address_or_the_color_of_a_tag()
    {
        string address = "https://example.com/a?b=c", name = "<report>.pdf";
        StyledLine line = UI.Markup($"Open <link={address}>{name}</> now");
        Assert.Equal("Open <report>.pdf now", line.PlainText);
        Assert.Contains(address, line.ToAnsi(), StringComparison.Ordinal);

        Assert.Equal("hot", UI.Markup($"<{UiColor.Rgb(255, 0, 0)}>hot</>").PlainText);
        Assert.Contains("38;2;255;0;0", UI.Markup($"<{UiColor.Rgb(255, 0, 0)}>hot</>").ToAnsi(), StringComparison.Ordinal);
        Assert.Equal(UI.Markup("<success>ok</>").ToAnsi(), UI.Markup($"<{Tone.Success}>ok</>").ToAnsi());
    }

    [Fact]
    public void A_text_from_outside_is_never_a_tag()
    {
        string evil = "error";
        Assert.Equal("<error>x</>", UI.Markup($"<{evil}>x").PlainText + "</>");
        Assert.Equal(Constant, UI.Markup($"{Constant}").PlainText); // also when the compiler knows the value
    }

    [Theory]
    [InlineData("a < b > c")]
    [InlineData("< red > alert")]
    [InlineData("List<string>")]
    [InlineData("fe80::100:1")]
    [InlineData("[::100:2]")]
    public void Signs_that_are_no_tag_stay(string text) => Assert.Equal(text, UI.Markup(text).PlainText);

    [Theory]
    [InlineData(@"C:\Foo Bar\Baz.mp4", "file:///C:/Foo%20Bar/Baz.mp4")]
    [InlineData("/home/u/my file.txt", "file:///home/u/my%20file.txt")]
    [InlineData("/home/u/100% #1.txt", "file:///home/u/100%25%20%231.txt")]
    [InlineData("/home/u/café (1).txt", "file:///home/u/caf%C3%A9%20(1).txt")]
    [InlineData("c:/Films/x.mp4", "file:///c:/Films/x.mp4")]
    [InlineData(@"C:\Program Files (x86)\a#1?.txt", "file:///C:/Program%20Files%20(x86)/a%231%3F.txt")]
    [InlineData(@"C:\é\café 100%.txt", "file:///C:/%C3%A9/caf%C3%A9%20100%25.txt")]
    [InlineData(@"C:\a\..\b\.\c", "file:///C:/b/c")]
    [InlineData(@"C:\a\b\..\..\..\c", "file:///C:/c")]
    [InlineData(@"C:\a\..", "file:///C:/")]
    [InlineData(@"C:\", "file:///C:/")]
    [InlineData(@"C:\a//b", "file:///C:/a//b")]
    [InlineData(@"C:\a;b,c=d&e+f@g!h'i~j[k]{l}^m`n$o*p", "file:///C:/a;b,c=d&e+f@g!h'i~j[k]%7Bl%7D%5Em%60n$o*p")]
    [InlineData(@"C:\emoji 🚀", "file:///C:/emoji%20%F0%9F%9A%80")]
    [InlineData(@"\\Server\Share\a b", "file://server/Share/a%20b")]
    [InlineData("//server", "file://server/")]
    [InlineData("//server//b", "file://server//b")]
    [InlineData(@"\\1.2.3.4\x", "file://1.2.3.4/x")]
    [InlineData(@"\\server\share\..\x", "file://server/x")]
    [InlineData("// a comment", "//%20a%20comment")]
    [InlineData(@"\\wsl$\Ubuntu\home", @"\\wsl$\Ubuntu\home")]
    [InlineData("https://example.com/x", "https://example.com/x")]
    public void A_path_is_a_link_too(string path, string address) =>
        Assert.Contains(";" + address + "\e\\", UI.Line().Link("open", path).ToAnsi(), StringComparison.Ordinal);

    [Fact]
    public void Own_names_for_tags()
    {
        try
        {
            UI.Tags.Add("price", Tone.Success).Add("brand", "b #e879f9");
            Assert.Equal(UI.Markup("<success>9 €</>").ToAnsi(), UI.Markup("<price>9 €</>").ToAnsi());
            Assert.Equal(UI.Markup("<b #e879f9>Harbor</>").ToAnsi(), UI.Markup("<brand>Harbor</>").ToAnsi());
        }
        finally
        {
            UI.Tags.Remove("price").Remove("brand");
        }

        Assert.Equal("<price>9 €", UI.Markup("<price>9 €").PlainText);
        Assert.Throws<ArgumentException>(() => UI.Tags.Add("two words", Tone.Accent));
    }

    [Fact]
    public void Codes_and_tabs_in_a_text_break_nothing()
    {
        StyledLine line = UI.Line("a \e[31mred\e[0m b");
        Assert.Equal((7, 1), line.Measure(80));
        Shown.Is("""
            ╭─ a red b ─╮
            │ a red b   │
            ╰───────────╯
            """, new Pane(line).Title(line));
        Assert.StartsWith("╭─ one two ─", new Pane("x").Title("one\ntwo").ToText(), StringComparison.Ordinal);
        Assert.Equal(" one  two", new Badge("one", "two").ToText());
        Assert.Equal("a   b", new Tree().Leaf("a\tb").ToText());
        Assert.StartsWith("a   b ", new BarChart().Add("a\tb", 2).ToText(30), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_row_of_a_broken_address_opens_the_whole_address()
    {
        string address = "https://example.com/" + new string('a', 50);
        string text = UI.Line($"see {address}, please").ToAnsi(40);
        Assert.Equal(3, text.Split(address + "\e\\").Length); // two rows, the comma is no part of it
    }

    [Fact]
    public void One_line_messages_understand_tags()
    {
        string name = "<x>";
        Assert.Equal("i Read x<y\n", UI.Capture(() => UI.Info("Read x<y")));
        Assert.Equal("✓ Saved <x>\n", UI.Capture(() => UI.Ok($"Saved <accent>{name}</>")));
        Assert.Equal("✓ Saved\n", UI.Capture(() => UI.Ok($"<b>Saved</>")));
        Assert.Equal("! 0.001 left\n✗ <b>\n", UI.Capture(() =>
        {
            UI.Warn($"{0.001} left");
            UI.Error("<b>");
        }));
        Assert.StartsWith("── Build 12 ───", UI.Capture(() => UI.Rule($"Build <success>{12}</>")), StringComparison.Ordinal);
        Assert.StartsWith("━━ Build ━━━", UI.Capture(() => UI.Rule("Build", RuleStyles.Heavy)), StringComparison.Ordinal);
        string heading = UI.Capture(() => UI.Heading($"Part <success>{name}</>"), colors: ColorMode.TrueColor);
        Assert.Contains(UI.Line().Success(name).ToAnsi().Split('m')[1], heading, StringComparison.Ordinal);
        Assert.Contains("use --fast", Callout.Tip($"use <accent>{"--fast"}</>").ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_console_without_the_signs_gets_ascii()
    {
        Assert.Equal("+- Größe", ConsoleCharset.Fit("╭─ Größe", System.Text.Encoding.Latin1));
        Assert.Equal("╭─ Größe", ConsoleCharset.Fit("╭─ Größe", new System.Text.UTF8Encoding(false)));
        Assert.Equal("╭─ Größe", ConsoleCharset.Fit("╭─ Größe", new StringWriter().Encoding));
    }
}
