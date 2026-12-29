using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>How much pictures look like the original, as a number: see <see cref="PictureLook"/>.</summary>
public sealed class PictureLookTests
{
    private static PictureLook.Sample Find(string name) => new[] { PictureLook.Sky, PictureLook.Rings, PictureLook.Photo, PictureLook.Edges, PictureLook.Words }.Single(s => s.Name == name);

    // ------------------------------------------------------------------ few colors

    /// <summary>The error of the shown picture, and the one with the nearest color for every pixel.</summary>
    private static (double Mixed, double Nearest) FewColors(PictureLook.Sample sample, ColorMode colors, int blur)
    {
        const int Columns = 60; // the pictures have whole rows here
        ScreenBuffer shown = PictureLook.Draw(sample.Picture(), Columns, colors), exact = PictureLook.Draw(sample.Picture().Style(PixelStyles.HalfBlocks), Columns);
        double[] original = PictureLook.Blur(PictureLook.Original(sample, Columns, shown.Height), Columns * PictureLook.Wide, blur);
        double Error(ScreenBuffer buffer) => PictureLook.Error(PictureLook.Blur(PictureLook.Seen(buffer, colors), Columns * PictureLook.Wide, blur), original);
        return (Error(shown), Error(exact));
    }

    /// <summary>From a usual distance the dots become the color. Also from very close they are not worse than stripes.</summary>
    [Theory]
    [InlineData("sky", ColorMode.Ansi256, 0.25)]
    [InlineData("rings", ColorMode.Ansi256, 0.5)]
    [InlineData("photo", ColorMode.Ansi256, 0.5)]
    [InlineData("sky", ColorMode.Ansi16, 0.6)]
    [InlineData("rings", ColorMode.Ansi16, 0.3)]
    [InlineData("photo", ColorMode.Ansi16, 0.92)] // most of its colors are far away from all of the 16
    public void With_few_colors_a_photo_has_no_stripes(string name, ColorMode colors, double most)
    {
        (double mixed, double nearest) = FewColors(Find(name), colors, 12);
        Assert.True(mixed <= nearest * most, $"{name}: {mixed:0.0} instead of {nearest:0.0}");
        (mixed, nearest) = FewColors(Find(name), colors, 5);
        Assert.True(mixed <= nearest, $"{name} from close: {mixed:0.0} instead of {nearest:0.0}");
    }

    private static UiColor[] ColorsOf(ScreenBuffer buffer) => [.. Enumerable.Range(0, buffer.Width * buffer.Height)
        .SelectMany(i => new[] { buffer.ReadCell(i % buffer.Width, i / buffer.Width).Style.Foreground, buffer.ReadCell(i % buffer.Width, i / buffer.Width).Style.Background })
        .Where(color => color.Kind != ColorKind.None).Distinct()];

    [Fact]
    public void Only_photos_are_mixed_from_dots()
    {
        // A color that the terminal has stays as it is, and so do a logo in one brightness and one in two colors with soft edges.
        static UiColor Ring(double far) => far is > 60 and < 80 ? UiColor.Rgb(228, 87, 46) : far < 40 ? UiColor.Rgb(255, 200, 87) : far is >= 80 and < 81 ? UiColor.Rgb((byte)(far * 2), 60, 30) : UiColor.None;
        foreach (Picture calm in new[] { Picture.From(200, 200, (x, y) => Ring(Math.Sqrt((x - 100) * (x - 100) + (y - 100) * (y - 100)))).Expand(), Picture.From(40, 20, (x, _) => x < 20 ? UiColor.Ansi256(208) : UiColor.Ansi256(25)), Picture.From(40, 20, (x, y) => (x + y) % 9 < 4 ? UiColor.None : UiColor.Rgb(228, 87, 46)) })
        {
            // Dots would be other colors in most of the characters. Only the edges have some.
            ScreenBuffer buffer = PictureLook.Draw(calm, 40, ColorMode.Ansi256), exact = PictureLook.Draw(calm, 40);
            Assert.Equal(PictureLook.Seen(exact), PictureLook.Seen(buffer));
        }

        // What the user has chosen stays, and drawings have clear lines.
        UiColor red = UiColor.Rgb(255, 0, 0), white = UiColor.Rgb(255, 255, 255);
        Assert.All(ColorsOf(PictureLook.Draw(PictureLook.Photo.Picture().Dither(red, white), 40, ColorMode.Ansi256)), color => Assert.True(color == red || color == white));
        Assert.Contains(ColorsOf(PictureLook.Draw(PictureLook.Photo.Picture().Dither(ColorMode.TrueColor), 40, ColorMode.Ansi256)), color => color.Kind == ColorKind.Rgb);
        var drawing = new Canvas(20, 10).Fill(UiColor.Rgb(90, 120, 77)).Line(0, 0, 19, 9, UiColor.Rgb(200, 30, 99));
        Assert.Equal(Shown.Cells(drawing), PlainText.Draw(ColorMode.Ansi256, () => Shown.Cells(drawing)));
    }

    [Fact]
    public void Every_output_with_few_colors_gets_the_dots()
    {
        Picture picture = PictureLook.Sky.Picture();
        string all = picture.ToAnsi(30), few = picture.ToAnsi(30, ColorMode.Ansi256);
        Assert.Contains("8;2;", all);
        Assert.DoesNotContain("8;2;", few);
        Assert.Contains("8;5;", few);
        Assert.Equal(all, picture.ToAnsi(30)); // the one before is not kept for other colors
        // The nearest colors are another text than the mixed ones.
        Assert.NotEqual(PictureLook.Sky.Picture().Dither(ColorMode.TrueColor).ToAnsi(30, ColorMode.Ansi256), few);
        // Printed, in a pipe with colors, and in something that moves.
        var printed = UiOutput.Record(30, ColorMode.Ansi256);
        UI.WriteTo(printed, () => picture.Print());
        Assert.Equal(few, printed.Text.TrimEnd('\n', '\r').ReplaceLineEndings("\n"));
        var moved = UiOutput.Record(30, ColorMode.Ansi256);
        UI.WriteTo(moved, () => UI.Live(picture, () => { }));
        Assert.Equal(few, moved.Text.TrimEnd('\n', '\r').ReplaceLineEndings("\n"));
    }

    // ------------------------------------------------------------------ the finest blocks

    private static double Error(PictureLook.Sample sample, PixelStyle style, int columns, int blur = 0)
    {
        ScreenBuffer shown = PictureLook.Draw(sample.Picture().Style(style), columns);
        double[] original = PictureLook.Original(sample, columns, shown.Height), seen = PictureLook.Seen(shown);
        if (blur > 0) (original, seen) = (PictureLook.Blur(original, columns * PictureLook.Wide, blur), PictureLook.Blur(seen, columns * PictureLook.Wide, blur));
        return PictureLook.Error(seen, original);
    }

    /// <summary>Edges get much clearer, and nothing gets worse than with half blocks: not from close and not from far away.</summary>
    [Theory]
    [InlineData("edges", 0.82)]
    [InlineData("words", 0.8)]
    [InlineData("rings", 0.9)]
    [InlineData("photo", 0.95)]
    [InlineData("sky", 1)]
    public void The_finest_blocks_show_more_than_half_blocks(string name, double most)
    {
        PictureLook.Sample sample = Find(name);
        double fine = Error(sample, PixelStyles.Fine, 60), half = Error(sample, PixelStyles.HalfBlocks, 60);
        Assert.True(fine <= half * most + 0.1, $"{name}: {fine:0.00} instead of {half:0.00}");
        foreach (int blur in new[] { 5, 12 })
        {
            (fine, half) = (Error(sample, PixelStyles.Fine, 60, blur), Error(sample, PixelStyles.HalfBlocks, 60, blur));
            Assert.True(fine <= half + 0.1, $"{name} with a blur of {blur}: {fine:0.00} instead of {half:0.00}");
        }
    }

    /// <summary>Thin lines on black. The average of numbers instead of light would show a third of their light.</summary>
    [Fact]
    public void Thin_lines_keep_their_light()
    {
        var lines = new PictureLook.Sample("lines", 480, 320, (x, y) => (x * 3 + y * 2) % 97 < 6 ? (255, 255, 255) : (0, 0, 0));
        double original = PictureLook.Original(lines, 60, 20).Average(PictureLook.Light);
        foreach (PixelStyle style in new[] { PixelStyles.Fine, PixelStyles.HalfBlocks })
            Assert.InRange(PictureLook.Seen(PictureLook.Draw(lines.Picture().Style(style), 60)).Average(PictureLook.Light) / original, 0.97, 1.03);
    }

    [Fact]
    public void Quarters_take_the_best_two_groups_of_colors()
    {
        // The groups were made from the two colors that differ most. Every other choice is tried here.
        static double Far(UiColor a, UiColor b) => 0.3 * Math.Pow(a.R - b.R, 2) + 0.59 * Math.Pow(a.G - b.G, 2) + 0.11 * Math.Pow(a.B - b.B, 2);
        var random = new Random(3);
        for (int round = 0; round < 500; round++)
        {
            UiColor[] four = [.. Enumerable.Range(0, 4).Select(_ => UiColor.Rgb((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)))];
            Cell cell = PictureLook.Draw(Picture.From(2, 4, (x, y) => four[y / 2 * 2 + x]).Style(PixelStyles.Quarter).MaxHeight(1), 1).ReadCell(0, 0);
            double Wrong(Func<int, UiColor> shown) => Enumerable.Range(0, 4).Sum(i => Far(four[i], shown(i)));
            double best = Enumerable.Range(1, 14).Min(which =>
            {
                UiColor Group(int side)
                {
                    UiColor[] all = [.. four.Where((_, i) => (which >> i & 1) == side)];
                    return UiColor.Rgb((byte)all.Average(c => c.R), (byte)all.Average(c => c.G), (byte)all.Average(c => c.B));
                }

                return Wrong(i => Group(which >> i & 1));
            });
            Assert.Equal(best, Wrong(i => PictureLook.IsInk(cell.Rune.Value, i % 2 * 4, i / 2 * 8) ? cell.Style.Foreground : cell.Style.Background), 6);
        }
    }

    [Fact]
    public void Every_block_is_found_again()
    {
        UiColor red = UiColor.Rgb(210, 50, 40), blue = UiColor.Rgb(30, 60, 190);
        foreach (char sign in "█▀▄▌▐▁▂▃▅▆▇▉▊▋▍▎▏▖▗▘▙▚▛▜▝▞▟▔▕")
        {
            Picture Of(UiColor back) => Picture.From(8, 16, (x, y) => PictureLook.IsInk(sign, x, y) ? red : back).MaxHeight(1);
            // On nothing it is the sign itself in its color, and what is empty stays empty.
            Cell cell = PictureLook.Draw(Of(UiColor.None), 1).ReadCell(0, 0);
            Assert.Equal((sign, red, UiColor.None), ((char)cell.Rune.Value, cell.Style.Foreground, cell.Style.Background));
            // On another color it can also be the opposite sign with both colors changed: the same look.
            ScreenBuffer shown = PictureLook.Draw(Of(blue), 1);
            Assert.Equal(PictureLook.Seen(shown), Enumerable.Range(0, 128).SelectMany(i => PictureLook.IsInk(sign, i % 8, i / 8) ? new double[] { 210, 50, 40 } : [30, 60, 190]));
        }
    }

    [Fact]
    public void One_pixel_for_every_half_block_is_exact()
    {
        var random = new Random(4);
        UiColor[] colors = [.. Enumerable.Range(0, 30 * 20).Select(_ => random.Next(6) == 0 ? UiColor.None : UiColor.Rgb((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)))];
        Picture Of() => Picture.From(30, 20, (x, y) => colors[y * 30 + x]);
        Assert.Equal(PictureLook.Seen(PictureLook.Draw(Of().Style(PixelStyles.HalfBlocks), 30)), PictureLook.Seen(PictureLook.Draw(Of(), 30)));
        // A drawing in the colors of the terminal keeps them.
        var canvas = new Canvas(4, 4).Style(PixelStyles.Fine);
        for (int x = 0; x < 4; x++) canvas.Fill(x, 0, 1, 4, UiColor.Ansi256((byte)(20 + x)));
        ScreenBuffer own = PictureLook.Draw(canvas, 4);
        Assert.All(Enumerable.Range(0, 4), x => Assert.Equal(('█', UiColor.Ansi256((byte)(20 + x))), ((char)own.ReadCell(x, 1).Rune.Value, own.ReadCell(x, 1).Style.Foreground)));
    }

    [Fact]
    public void What_is_empty_has_no_color_behind_it()
    {
        // Three quarters in three colors, the last one is empty. And a round logo: only its own color, in every width.
        ScreenBuffer three = PictureLook.Draw(Picture.From(2, 4, (x, y) => (x, y / 2) switch { (0, 0) => UiColor.Rgb(200, 0, 0), (1, 0) => UiColor.Rgb(0, 200, 0), (0, 1) => UiColor.Rgb(0, 0, 200), _ => UiColor.None }).MaxHeight(1), 1);
        Assert.Equal(UiColor.None, three.ReadCell(0, 0).Style.Background);
        for (int width = 1; width <= 200; width++)
        {
            Picture logo = Picture.From(200, 200, (x, y) => (x - 100) * (x - 100) + (y - 100) * (y - 100) < 90 * 90 ? UiColor.Rgb(228, 87, 46) : UiColor.None).Expand();
            ScreenBuffer buffer = PictureLook.Draw(logo, width);
            Assert.Equal((width, Math.Max(1, (width + 1) / 2)), (buffer.Width, buffer.Height));
            if (width <= 3) continue; // a character is wider than the whole edge
            // Where an edge only touches the corner of a character, it is mixed with the page a bit, as everything that is half transparent.
            Assert.All(Enumerable.Range(0, buffer.Width * buffer.Height), i => Assert.True(buffer.ReadCell(i % width, i / width).Style.Background is { Kind: ColorKind.None } or { R: > 85 }, $"{width} columns: {buffer.ReadCell(i % width, i / width).Style.Background}"));
            Assert.Contains(Enumerable.Range(0, buffer.Width * buffer.Height), i => buffer.ReadCell(i % width, i / width).Rune.Value == '█');
        }
    }

    [Fact]
    public void Without_colors_a_logo_keeps_its_shape()
    {
        Picture ring = Picture.From(48, 48, (x, y) => ((x - 24) * (x - 24) + (y - 24) * (y - 24)) is < 500 and > 160 ? UiColor.Rgb(228, 87, 46) : UiColor.None);
        Shown.Is("""
                ▂▃▄▆▆▄▄▂
              ▃▇█████████▄▂
             ▟███▀▔  ▝▀███▙▂
            ▗███▘       ███▊
            ▐███▂       ███▊
             ▜██▇▃    ▃▟███▘
              ▀████▇▇▇███▛▘
               ▝▀▀████▛▀▔
            """, ring.Width(16));
    }
}
