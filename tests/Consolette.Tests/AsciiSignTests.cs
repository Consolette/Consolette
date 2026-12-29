using System.Text;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Signs in a place that shows only ASCII characters, and the words for them in plain mode.</summary>
public sealed class AsciiSignTests : IDisposable
{
    private readonly bool _plain = UI.Plain;

    public void Dispose() => UI.Plain = _plain;

    private static Table Results() => new Table("Test", "State")
        .Row("Unit", "✅").Row("Web", "❌").Row("Api", "✓ ok").Row("Db", "✗ no").Row("Way", "a → b").Row("Load", "⚡ 12");

    [Fact]
    public void A_good_and_a_bad_result_are_not_the_same_sign()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs());
        Assert.Equal("""
            Test  State
            -----------
            Unit  v
            Web   x
            Api   v ok
            Db    x no
            Way   a > b
            Load  *  12
            """, Results().ToText(40));
    }

    [Theory]
    [InlineData("✅", "v ")]
    [InlineData("✔", "v")]
    [InlineData("✔️", "v ")]
    [InlineData("❌", "x ")]
    [InlineData("❎", "x ")]
    [InlineData("✖", "x")]
    [InlineData("❗", "! ")]
    [InlineData("❓", "? ")]
    [InlineData("⛔", "x ")]
    [InlineData("➕", "+ ")]
    [InlineData("➖", "- ")]
    [InlineData("➡️", "> ")]
    [InlineData("⚠️ hot", "!  hot")]
    [InlineData("⚠ hot", "! hot")]
    [InlineData("⚡", "* ")]
    [InlineData("‖ paused", "= paused")]
    [InlineData("👋🏽 語 é", "👋🏽 語 é")] // letters and pictures of other planes stay
    [InlineData("❤️‍🔥!", "* !")]
    [InlineData("\x1b[1m✅\x1b[0m", "\x1b[1mv \x1b[0m")]
    public void A_sign_keeps_its_width(string text, string expected)
    {
        Assert.Equal(expected, AsciiGlyphs.Map(text));
        Assert.Equal(CharacterWidth.Width(text), CharacterWidth.Width(expected));
    }

    [Fact]
    public void Frames_stay_straight_around_wide_signs()
    {
        Shown.Is("""
            +------------+
            | v  Build   |
            | x  Tests   |
            | plain text |
            +------------+
            """, new Pane("✅ Build", "❌ Tests", "plain text").Style(PaneStyles.Ascii), 40);

        using var scope = ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs());
        string[] signs = ["✅", "❌", "⚡", "⚠️", "⭐", "❤️", "☎️", "⏰", "🚀", "語"];
        foreach (string sign in signs)
        {
            foreach (PaneStyle style in PaneStyles.All) Assert.Equal(Widths("ab", style), Widths(sign, style)); // both have two columns
        }

        static int[] Widths(string sign, PaneStyle style) =>
            [.. new Pane($"{sign} one", "two", $"three {sign} x").Title($"{sign} t").Style(style).Expand().ToText(30).Split('\n').Select(CharacterWidth.Width)];
    }

    [Theory]
    [InlineData("✅ ok", "v  ok")]
    [InlineData("語 wide", "?  wide")]
    [InlineData("🚀 up", "?? up")]
    [InlineData("👨‍👩‍👧 all", "?? all")]
    [InlineData("Süd ─", "Süd -")]
    [InlineData("e\u0301t\u0301", "et")] // an accent alone takes no column
    public void An_old_character_set_keeps_the_widths(string text, string expected) =>
        Assert.Equal(expected, ConsoleCharset.Fit(text, Encoding.Latin1));

    [Fact]
    public void A_cut_number_does_not_look_like_a_whole_one()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs());
        Assert.Equal("""
            +- Balance ----+
            | 12345678901> |
            +--------------+
            """, new StatCard("Balance", "1234567890123456").ToText(16));
        Assert.Equal("Id\n------\n12345>", new Table().Column("Id", c => c.Width(6).Shorten()).Row("1234567890").ToText(34));
        Assert.StartsWith("+- Order 123> -+", new Pane("x").Title("Order 1234567890").ToText(16), StringComparison.Ordinal);
    }

    [Fact]
    public void Plain_mode_says_a_result_in_words_in_a_table_too()
    {
        UI.Plain = true;
        Assert.Equal("""
            Test  State
            Unit  ✅
            Web   ❌
            Api   ok ok
            Db    failed no
            Way   a -> b
            Load  ⚡ 12
            """, Results().ToText(40));
        Assert.Equal("Up      Shop\nfailed  a -> b\nand 1 more row", new Table("Up", "Shop").Row("✗", UI.Line("a → b")).Row(1, 2).MaxRows(1).ToText(40));
        Assert.Equal("A       Total\nfailed      2\n\nSum         2", new Table("A", "Total").Row("✗", 2).Footer("Sum", 2).ToText(40));
    }

    [Fact]
    public void Plain_mode_can_be_switched_while_a_table_exists()
    {
        Table table = new Table("A", "B").Row("✗", "x");
        string before = table.ToText(40);
        UI.Plain = true;
        Assert.Equal("A       B\nfailed  x", table.ToText(40));
        UI.Plain = false;
        Assert.Equal(before, table.ToText(40));
    }

    [Fact]
    public void A_plain_table_is_never_wider_than_its_place()
    {
        UI.Plain = true;
        Table table = new Table("Name", "✓ B").Row("Verylongwordwithoutanyspace", "→ ok ✓ ✓ ✓").Row("x", 5).Row("✗ ✗ ✗", UI.Line("↑ ↓ …")).Footer("⚠", "✗").Title("→ All → of → them");
        for (int width = 1; width < 60; width++)
        {
            foreach (string row in table.ToText(width).Split('\n'))
                Assert.True(CharacterWidth.Width(row) <= width, $"{width}: {row}");
        }
    }
}
