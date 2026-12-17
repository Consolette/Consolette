using System.Globalization;
using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>The short ways through the hottest code give the same result as the long ones.</summary>
public class FastPathTests
{
    private static IEnumerable<char> Simple => Enumerable.Range(0, 0x10000).Select(c => (char)c).Where(c => CharacterWidth.IsSimple([c]));

    [Fact]
    public void Simple_characters_take_one_column_and_never_join()
    {
        char[] neighbors = ['a', 'č', 'Ж', 'Ω', '─', '█', '⠿', '→', '€', ' '];
        Assert.All(Simple, c =>
        {
            Assert.Equal(1, CharacterWidth.Width(new Rune(c)));
            Assert.All(neighbors, next =>
            {
                Assert.Equal(1, StringInfo.GetNextTextElementLength([c, next]));
                Assert.Equal(1, StringInfo.GetNextTextElementLength([next, c]));
            });
        });
        Assert.True(Simple.Count() > 2500);
    }

    [Theory]
    [InlineData("e\u0301", 1)]       // a letter with a mark
    [InlineData("☀\uFE0F", 2)]       // a sign that becomes a picture
    [InlineData("1\uFE0F\u20E3", 2)] // a key
    [InlineData("日本", 4)]
    [InlineData("✅ ok", 5)]
    [InlineData("a\u00ADb", 2)]
    public void Texts_that_are_not_simple_are_measured_by_their_characters(string text, int width)
    {
        Assert.False(CharacterWidth.IsSimple(text));
        Assert.Equal(width, CharacterWidth.Width(text));
    }

    [Theory]
    [InlineData("─────")]
    [InlineData("čćžšđ ČĆŽŠĐ")]
    [InlineData("▁▂▃▄▅▆▇█ 41.5 €")]
    public void A_simple_text_is_cut_at_both_edges(string text)
    {
        var buffer = ScreenBuffer.Create(4, 1);
        buffer.WriteText(-1, 0, text, default);
        Assert.Equal(text[1..5], string.Concat(Enumerable.Range(0, 4).Select(x => buffer.ReadCell(x, 0).Text)));
        buffer.WriteText(9, 0, text, default);
        buffer.WriteText(-99, 0, text, default);
        buffer.WriteText(0, 1, text, default);
        Assert.Equal(text[1..5], string.Concat(Enumerable.Range(0, 4).Select(x => buffer.ReadCell(x, 0).Text)));
    }

    [Fact]
    public void A_color_keeps_its_parts()
    {
        UiColor rgb = UiColor.Rgb(1, 2, 3), palette = UiColor.Ansi256(200), ansi = UiColor.Ansi16(9);
        Assert.Equal((ColorKind.Rgb, 1, 2, 3, 0), (rgb.Kind, rgb.R, rgb.G, rgb.B, rgb.Index));
        Assert.Equal((ColorKind.Ansi256, 0, 0, 0, 200), (palette.Kind, palette.R, palette.G, palette.B, palette.Index));
        Assert.Equal((ColorKind.Ansi16, 0, 0, 0, 9), (ansi.Kind, ansi.R, ansi.G, ansi.B, ansi.Index));
        Assert.NotEqual(UiColor.Rgb(0, 0, 0), UiColor.None);
        Assert.NotEqual(UiColor.Ansi16(9), UiColor.Ansi256(9));
        Assert.NotEqual(UiColor.Ansi256(9), UiColor.Rgb(0, 0, 9));
        Assert.False(UiStyle.Plain.Color(UiColor.Rgb(0, 0, 0)).IsEmpty);
        Assert.False(UiStyle.Plain.Bold().IsEmpty);
        Assert.True(UiStyle.Plain.Bold().WithBold(false).IsEmpty);
    }

    [Fact]
    public void Colored_text_changes_the_color_only_where_it_changes()
    {
        var buffer = ScreenBuffer.Create(9, 2);
        buffer.WriteText(0, 0, "ab", UiColor.Rgb(1, 2, 3));
        buffer.WriteText(2, 0, "日", UiColor.Rgb(1, 2, 3));
        buffer.WriteText(4, 0, "cd", default);
        buffer.WriteText(0, 1, "👩‍🚀", UiStyle.Plain.Bold());
        Assert.Equal("\e[0;38;2;1;2;3mab日\e[0mcd\n\e[0;1m👩‍🚀\e[0m", ScreenText.Ansi(buffer, ColorMode.TrueColor));
    }

    [Fact]
    public void A_type_that_is_described_later_is_found()
    {
        Assert.Contains("Lamp { Watts = 5 }", new Table("Lamp").Row(new Lamp(5)).ToText());
        try
        {
            UI.Values.For<Lamp>().Show(l => $"{l.Watts} W");
            Assert.Contains("5 W", new Table("Lamp").Row(new Lamp(5)).ToText());
        }
        finally
        {
            UI.Values.Forget<Lamp>();
        }
    }

    private sealed record Lamp(int Watts);
}
