using Consolette.Style;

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
}