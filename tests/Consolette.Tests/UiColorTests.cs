
namespace Consolette.Tests;

public class UiColorTests
{
    [Fact]
    public void None_is_default()
    {
        Assert.Equal(UiColor.None.Kind, default(UiColor).Kind);
    }

    [Fact]
    public void Rgb_converts_to_256_cube()
    {
        UiColor red = UiColor.Rgb(255, 0, 0);
        UiColor adapted = red.Adapt(ColorMode.Ansi256);
        Assert.Equal(UiColor.Ansi256(196), adapted); // 6x6x6 cube entry for pure red
    }

    [Fact]
    public void Rgb_converts_to_ansi16()
    {
        UiColor blue = UiColor.Rgb(0, 0, 255);
        UiColor adapted = blue.Adapt(ColorMode.Ansi16);
        Assert.Equal(UiColor.Ansi16(12), adapted); // bright blue... actually base blue=12? no: 12 is bright blue in our palette mapping
    }

    [Fact]
    public void Ansi256_converts_to_ansi16()
    {
        UiColor c = UiColor.Ansi256(196).Adapt(ColorMode.Ansi16);
        Assert.Equal(UiColor.Ansi16(9), c); // pure red -> red
    }

    [Fact]
    public void All_modes_adapt_to_none()
    {
        Assert.Equal(UiColor.None, UiColor.Rgb(1, 2, 3).Adapt(ColorMode.None));
        Assert.Equal(UiColor.None, UiColor.Ansi256(100).Adapt(ColorMode.None));
    }

    [Fact]
    public void Hex_parsing_works()
    {
        Assert.Equal(UiColor.Rgb(0xFF, 0x80, 0x40), UiColor.FromHex("#FF8040"));
        Assert.Equal(UiColor.Rgb(0xFF, 0x80, 0x40), UiColor.FromHex("FF8040"));
        Assert.Throws<FormatException>(() => UiColor.FromHex("nope"));
        Assert.Throws<FormatException>(() => UiColor.FromHex("#12345"));
    }

    [Fact]
    public void Ansi16_index_out_of_range_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => UiColor.Ansi16(16));
    }

    [Theory]
    [InlineData("#303030", 236)]
    [InlineData("#1a1f33", 235)] // was a strong navy
    [InlineData("#2b3252", 237)]
    [InlineData("#32302f", 236)]
    [InlineData("#5f5f5f", 59)] // the same gray is in both parts of the palette
    [InlineData("#000000", 16)]
    [InlineData("#ffffff", 231)]
    [InlineData("#ff8700", 208)]
    public void Rgb_becomes_the_closest_of_256_colors(string color, int index) =>
        Assert.Equal(UiColor.Ansi256((byte)index), UiColor.FromHex(color).Adapt(ColorMode.Ansi256));

    [Fact]
    public void No_color_of_the_palette_is_closer()
    {
        static int Distance(UiColor one, UiColor other)
        {
            var ((r, g, b), (r2, g2, b2)) = (one.ToRgb(), other.ToRgb());
            return (r - r2) * (r - r2) + (g - g2) * (g - g2) + (b - b2) * (b - b2);
        }

        UiColor[] palette = [.. Enumerable.Range(16, 240).Select(i => UiColor.Ansi256((byte)i))];
        for (int i = 0; i < 4096; i++)
        {
            UiColor color = UiColor.Rgb((byte)((i >> 8) * 17), (byte)((i >> 4 & 15) * 17), (byte)((i & 15) * 17));
            Assert.Equal(palette.Min(p => Distance(p, color)), Distance(color.Adapt(ColorMode.Ansi256), color));
        }
    }
}
