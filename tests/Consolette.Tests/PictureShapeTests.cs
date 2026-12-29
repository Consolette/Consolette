using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>A part of a picture, turned, in a box that is always full, and on a color.</summary>
public sealed class PictureShapeTests
{
    private static UiColor Soft(int x, int y) => UiColor.Rgb((byte)(20 + x * 5), (byte)(240 - y * 6), (byte)(60 + (x * 7 + y * 11) % 90));

    /// <summary>A black disc, and nothing around it.</summary>
    private static Picture Logo() => Picture.From(24, 24, (x, y) => (x - 11.5) * (x - 11.5) + (y - 11.5) * (y - 11.5) < 80 ? UiColor.Rgb(0, 0, 0) : UiColor.None);

    private static List<Cell> Cells(UiComponent component, int width)
    {
        ScreenBuffer frame = component.Draw(width);
        return [.. Enumerable.Range(0, frame.Width * frame.Height).Select(i => frame.ReadCell(i % frame.Width, i / frame.Width))];
    }

    [Fact]
    public void Cut_shows_only_this_part()
    {
        foreach (PixelStyle style in PixelStyles.All)
        {
            Assert.Equal(Picture.From(20, 10, (x, y) => Soft(x + 10, y + 5)).Style(style).ToAnsi(),
                Picture.From(40, 30, Soft).Cut(10, 5, 20, 10).Style(style).ToAnsi());
        }

        // A part of a part, all of it, and one pixel.
        Picture part = Picture.From(40, 30, Soft).Cut(10, 5, 20, 10).Cut(3, 2, 6, 4);
        Assert.Equal((6, 4), part.Pixels);
        Assert.Equal(Picture.From(6, 4, (x, y) => Soft(x + 13, y + 7)).ToAnsi(), part.ToAnsi());
        Assert.Equal(Picture.From(40, 30, Soft).ToAnsi(), Picture.From(40, 30, Soft).Cut(0, 0, 40, 30).ToAnsi());
        Assert.Equal((1, 1), Picture.From(40, 30, Soft).Cut(39, 29, 1, 1).Measure(80));
    }

    [Fact]
    public void Cut_outside_of_the_picture_is_an_error()
    {
        Picture picture = Picture.From(40, 30, Soft);
        foreach (var (x, y, width, height) in new[] { (-1, 0, 5, 5), (0, -1, 5, 5), (0, 0, 0, 5), (0, 0, 5, 0), (0, 0, 41, 5), (0, 0, 5, 31), (40, 0, 1, 1), (0, 30, 1, 1), (30, 0, 11, 1), (1, 1, int.MaxValue, 1), (int.MaxValue, 0, 1, 1) })
            Assert.Throws<ArgumentOutOfRangeException>(() => picture.Cut(x, y, width, height));
        Assert.Equal((40, 30), picture.Pixels); // nothing happened to it
    }

    [Fact]
    public void Turn_goes_to_the_right()
    {
        const int wide = 20, high = 12;
        Assert.Equal(Picture.From(high, wide, (x, y) => Soft(y, high - 1 - x)).ToAnsi(), Picture.From(wide, high, Soft).Turn(90).ToAnsi());
        Assert.Equal(Picture.From(wide, high, (x, y) => Soft(wide - 1 - x, high - 1 - y)).ToAnsi(), Picture.From(wide, high, Soft).Turn(180).ToAnsi());
        Assert.Equal(Picture.From(high, wide, (x, y) => Soft(wide - 1 - y, x)).ToAnsi(), Picture.From(wide, high, Soft).Turn(270).ToAnsi());
        Assert.Equal(Picture.From(wide, high, Soft).ToAnsi(), Picture.From(wide, high, Soft).Turn(90).Turn(90).Turn(90).Turn(90).ToAnsi());
        Assert.Equal(Picture.From(wide, high, Soft).ToAnsi(), Picture.From(wide, high, Soft).Turn(0).ToAnsi());
        // A part of a turned picture is counted in the picture that is seen.
        Assert.Equal(Picture.From(5, 6, (x, y) => Soft(y + 3, high - 1 - (x + 2))).ToAnsi(), Picture.From(wide, high, Soft).Turn(90).Cut(2, 3, 5, 6).ToAnsi());
        foreach (int degrees in new[] { 45, -90, 360, 1 }) Assert.Throws<ArgumentOutOfRangeException>(() => Picture.From(wide, high, Soft).Turn(degrees));
    }

    [Fact]
    public void Cover_fills_exactly_the_box()
    {
        foreach (var (width, height) in new[] { (300, 20), (20, 300), (1, 1), (40, 24), (3, 200), (200, 3) })
        {
            foreach (PixelStyle style in PixelStyles.All)
            {
                Picture picture = Picture.From(width, height, Soft).Cover(20, 6).Style(style);
                Assert.Equal((20, 6), picture.Measure(80));
                if (style.Shape is PixelShape.Half or PixelShape.Fine or PixelShape.Quarter)
                    Assert.All(Cells(picture, 20), c => Assert.True(c.Text is "█" || c.Style.Background.Kind != ColorKind.None, $"{width} x {height}: a hole in \"{c.Text}\""));
            }
        }
    }

    [Theory]
    [InlineData(80, 12)] // too wide: both sides are cut off
    [InlineData(20, 60)] // too high: the top and the bottom
    public void Cover_keeps_the_middle(int width, int height)
    {
        // One bright pixel block in the middle of the picture is in the middle of the box, and what is cut off on both sides is the same.
        Picture picture = Picture.From(width, height, (x, y) => Math.Abs(x - (width - 1) / 2.0) < 2 && Math.Abs(y - (height - 1) / 2.0) < 2 ? UiColor.Rgb(255, 255, 255) : UiColor.Rgb(10, 20, 90));
        ScreenBuffer frame = picture.Cover(20, 6).Style(PixelStyles.HalfBlocks).Draw(20);
        for (int y = 0; y < 6; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                Assert.Equal(frame.ReadCell(x, y).Style.Foreground, frame.ReadCell(19 - x, y).Style.Foreground);
                if (frame.ReadCell(x, y).Text is "▀") Assert.Equal(frame.ReadCell(x, y).Style.Foreground, frame.ReadCell(x, 5 - y).Style.Background);
            }
        }

        Assert.NotEqual(frame.ReadCell(10, 2), frame.ReadCell(0, 0));
    }

    [Fact]
    public void Cover_becomes_smaller_as_a_whole_in_a_narrow_window()
    {
        for (int width = 1; width <= 200; width++)
        {
            (int columns, int rows) = Picture.From(64, 48, Soft).Cover(40, 10).Measure(width);
            Assert.Equal(Math.Min(40, width), columns);
            Assert.Equal(Math.Max(1, (int)Math.Round(10.0 * columns / 40)), rows);
        }

        Assert.Equal((40, 4), Picture.From(64, 48, Soft).Cover(40, 10).MaxHeight(4).Measure(80));
        Assert.Equal((1, 1), Picture.From(64, 48, Soft).Cover(0, -3).Measure(80));
    }

    [Fact]
    public void Tiles_beside_each_other_have_the_same_height()
    {
        var tiles = new Columns(Picture.From(90, 20, Soft).Cover(12, 4), Picture.From(20, 90, Soft).Cover(12, 4));
        Assert.Equal(4, tiles.Measure(40).Height);
        Assert.All(Enumerable.Range(0, 4), y => Assert.NotEqual(" ", tiles.Draw(40).ReadCell(11, y).Text));
    }

    [Fact]
    public void On_puts_a_color_behind_a_logo()
    {
        UiColor white = UiColor.Rgb(255, 255, 255);
        foreach (PixelStyle style in new[] { PixelStyles.Fine, PixelStyles.HalfBlocks, PixelStyles.Quarter })
        {
            List<Cell> cells = Cells(Logo().On(white).Style(style), 24);
            Assert.All(cells, c => Assert.True(c.Text is "█" ? c.Style.Foreground.Kind != ColorKind.None : c.Style.Background.Kind != ColorKind.None, $"no color behind \"{c.Text}\""));
            Assert.Equal(white, cells[0].Text is "█" ? cells[0].Style.Foreground : cells[0].Style.Background);
            Assert.Equal(" ", Cells(Logo().Style(style), 24)[0].Text); // without On its corner is empty as always
        }

        // The last row of a picture with an odd height is full too.
        List<Cell> odd = Cells(Picture.From(4, 3, (_, _) => UiColor.Rgb(0, 0, 0)).On(white).Style(PixelStyles.HalfBlocks), 4);
        Assert.Equal(8, odd.Count);
        Assert.All(odd.Skip(4), c => Assert.Equal((UiColor.Rgb(0, 0, 0), white), (c.Style.Foreground, c.Style.Background)));

        Assert.Equal(Logo().ToAnsi(), Logo().On(white).On(UiColor.None).ToAnsi());
        Assert.Equal(Logo().On(UiColor.Rgb(77, 77, 77)).Gray().ToAnsi(), Logo().Gray().On(UiColor.Rgb(77, 77, 77)).ToAnsi());
        Assert.All(Cells(Logo().On(UiColor.Rgb(200, 40, 40)).Gray(), 24), c => Assert.True(c.Style.Foreground.Kind == ColorKind.None || c.Style.Foreground.ToRgb() is var (r, g, b) && r == g && g == b));
    }

    [Fact]
    public void Everything_together_and_drawn_again()
    {
        Picture picture = Picture.From(40, 30, Soft);
        string first = picture.ToAnsi();
        Assert.NotEqual(first, picture.Cover(20, 6).ToAnsi());
        string cover = picture.ToAnsi();
        Assert.NotEqual(cover, picture.Turn(180).ToAnsi()); // what was drawn before is not shown again
        string turned = picture.ToAnsi();
        Assert.NotEqual(turned, picture.Cut(0, 0, 20, 15).ToAnsi());
        Picture logo = Logo().Cover(10, 5);
        string empty = logo.ToAnsi();
        Assert.NotEqual(empty, logo.On(UiColor.Rgb(255, 255, 255)).ToAnsi());
        for (int width = 1; width <= 200; width += width < 20 ? 1 : 13)
        {
            foreach (PixelStyle style in PixelStyles.All)
                Assert.InRange(Picture.From(40, 30, Soft).Cut(2, 2, 30, 20).Turn(90).On(UiColor.Rgb(9, 9, 9)).Style(style).Expand().Measure(width).Width, 1, width);
        }
    }

    [Fact]
    public void A_moving_picture_is_cut_and_turned_too()
    {
        // The left half is color 1 in the first picture and color 2 in the second one.
        byte[] gif = new GifWriter(8, 4, (0, 0, 0), (255, 0, 0), (0, 0, 255), (0, 255, 0)).Loop()
            .Add((x, _) => x < 4 ? 1 : 3).Add((x, _) => x < 4 ? 2 : 3).Write();
        var data = PixelData.Read(gif).Cut(0, 0, 4, 4).Turn(1);
        Assert.Equal((4, 4), (data.Width, data.Height));
        data.Movie!.Show(1);
        Assert.Equal((0, 255), (data.Rgba[data.At(0, 0)], data.Rgba[data.At(0, 0) + 2]));
        data.Movie.Show(0);
        Assert.Equal((255, 0), (data.Rgba[data.At(3, 3)], data.Rgba[data.At(3, 3) + 2]));
        Assert.True(Picture.From(gif).Cut(0, 0, 4, 4).Turn(90).Moves);
    }
}
