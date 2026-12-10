namespace Consolette.Tests;

public class MarkdownTests
{
    private static string Text(string markdown, int width = 60) => Shown.Text(new Markdown(markdown), width);

    [Fact]
    public void Shows_the_usual_parts() => Shown.Is("""
        Title
        ━━━━━

        A bold word, code and a link.

        1. one
        2. two
           ◦ inner

        ✓ done
        ○ open

        │ quote

        ─────────────────────────────
        """, new Markdown("""
        # Title

        A **bold** word, `code` and a [link](https://a.b).

        1. one
        2. two
           - inner

        - [x] done
        - [ ] open

        > quote

        ---
        """));

    [Fact]
    public void A_table_keeps_its_sides() => Shown.Is("""
        ╭──────┬───────╮
        │ Name │ Count │
        ├──────┼───────┤
        │ a|b  │     1 │
        │ long │   200 │
        ╰──────┴───────╯
        """, new Markdown("Name | Count\n---|--:\na\\|b | 1\nlong | 200"));

    [Fact]
    public void A_note_is_a_message() => Shown.Is("""
        ┃ ! Warning
        ┃ The disk is full.
        """, new Markdown("> [!WARNING]\n> The disk is **full**."));

    [Theory]
    [InlineData("snake_case_name", "snake_case_name")]
    [InlineData("2*3*4 and 2 * 3", "2*3*4 and 2 * 3")]
    [InlineData("***both*** _i_ __b__", "both i b")]
    [InlineData("**open _never", "**open _never")]
    [InlineData("\\*no\\*", "*no*")]
    [InlineData("List<string> a<b", "List<string> a<b")]
    [InlineData("<b>x</b> y<sup>2</sup>", "x y2")]
    [InlineData("&lt;a&gt; &amp; &copy; &nope;", "<a> & © &nope;")]
    [InlineData("``a ` b``", "a ` b")]
    [InlineData("![a *cat*](c.png)", "[image: a cat]")]
    [InlineData("![](c.png)", "[image]")]
    [InlineData("[no link] [x]", "[no link] [x]")]
    [InlineData("[a][r]\n\n[r]: http://x.y", "a")]
    [InlineData("one\ntwo", "one two")]
    [InlineData("one  \ntwo", "one\ntwo")]
    [InlineData("one\\\ntwo", "one\ntwo")]
    [InlineData("<https://a.b> me@x.y", "https://a.b me@x.y")]
    [InlineData("a <!-- hidden --> b", "a  b")]
    [InlineData("語 **語** 語", "語 語 語")]
    public void Reads_a_sentence(string markdown, string expected) => Assert.Equal(expected, Text(markdown));

    [Fact]
    public void Addresses_stand_behind_their_links() => Shown.Is("the guide (https://a.b/c) https://a.b", new Markdown("[the guide](https://a.b/c) https://a.b").Addresses());

    [Fact]
    public void Links_can_be_clicked_and_control_characters_cannot_get_out()
    {
        Assert.Contains("https://a.b/c", new Markdown("[x](https://a.b/c)").ToAnsi(40));
        string shown = new Markdown("a &#27;[31m b \u001b[31m c [x](http://a&#27;]b)").ToText(80);
        Assert.DoesNotContain('\u001b', shown);
    }

    [Fact]
    public void Two_spaces_are_enough_for_an_inner_list() => Assert.Equal("1. a\n   ◦ b\n2. c", Text("1. a\n  - b\n2. c"));

    [Fact]
    public void A_code_block_that_never_ends_is_code() => Assert.Equal("▌ a\n▌\n▌ b", Text("```\na\n\nb"));

    [Fact]
    public void Numbers_of_headings_skip_the_title() => Shown.Is("""
        Book
        text

        1  One

        1.1  Inner

        2  Two
        """, new Markdown("# Book\ntext\n## One\n### Inner\n## Two").Style(MarkdownStyles.Numbered));

    [Fact]
    public void The_first_heading_is_the_title_of_a_pane() => Shown.Is("""
        ╭─ Hello ─╮
        │ world   │
        ╰─────────╯
        """, new Markdown("# Hello\nworld").Style(MarkdownStyles.Pane));

    [Fact]
    public void Text_can_grow()
    {
        var answer = new Markdown("It is **bo");
        Assert.Equal("It is **bo", Shown.Text(answer));
        Assert.Equal("It is bold", Shown.Text(answer.Append("ld**")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData("[r]: http://x.y")]
    [InlineData("<div>\n</div>")]
    public void Nothing_to_show_says_so(string markdown) => Shown.Is("(no data)", new Markdown(markdown));

    [Fact]
    public void Very_deep_quotes_and_lists_end()
    {
        Assert.NotEmpty(Text(new string('>', 5000) + " x"));
        Assert.NotEmpty(Text(string.Concat(Enumerable.Repeat("- ", 5000)) + "x"));
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<MarkdownStyle>(typeof(MarkdownStyles),
        style => new Markdown("# Title\n\ntext\n\n## Part\n\n- a\n  - b\n\n```cs\nvar x = 1;\n```\n\n|a|b|\n|-|-|\n|1|2|\n\n> quote").Style(style));
}
