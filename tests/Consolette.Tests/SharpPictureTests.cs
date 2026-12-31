using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>Pictures with real pixels: kitty graphics and sixels.</summary>
public sealed class SharpPictureTests : IDisposable
{
    public void Dispose()
    {
        TerminalQuestion.Test = null;
        PictureSheet.TestTmux = null;
        PictureSheet.Forget();
        UI.Pictures = PictureMode.Auto;
    }

    /// <summary>Draws like UI.Print in a terminal whose characters are 10 × 20 pixels.</summary>
    private static (string Text, string Pixels) Print(UiComponent component, PictureMode mode = PictureMode.Kitty, int width = 40, int window = 24)
    {
        ScreenBuffer frame = new PictureSheet(mode, (10, 20)).Draw(() => component.Draw(width), window, ColorMode.TrueColor, out byte[]? pixels);
        return (string.Join("\n", Enumerable.Range(0, frame.Height).Select(y => Shown.Row(frame, y))), Encoding.Latin1.GetString(pixels ?? []));
    }

    private static Canvas Drawing() => new Canvas(8, 8).Rect(0, 0, 8, 8).Disc(4, 4, 2, Tone.Error);

    /// <summary>The pixels of a kitty picture, as the terminal unpacks them.</summary>
    private static (int Width, int Height, byte[] Pixels) Kitty(string codes)
    {
        MatchCollection parts = Regex.Matches(codes, @"\x1b_G([^;]*);([^\x1b]*)\x1b\\");
        Assert.NotEmpty(parts);
        for (int i = 0; i < parts.Count; i++)
        {
            Assert.EndsWith(i < parts.Count - 1 ? "m=1" : "m=0", parts[i].Groups[1].Value);
            Assert.True(parts[i].Groups[2].Length <= 4096);
        }

        Dictionary<string, string> keys = parts[0].Groups[1].Value.Split(',').Select(k => k.Split('=')).ToDictionary(k => k[0], k => k[1]);
        Assert.Equal(("T", "32", "z", "1", "2"), (keys["a"], keys["f"], keys["o"], keys["C"], keys["q"]));
        using var unpack = new ZLibStream(new MemoryStream(Convert.FromBase64String(string.Concat(parts.Select(p => p.Groups[2].Value)))), CompressionMode.Decompress);
        using var all = new MemoryStream();
        unpack.CopyTo(all);
        (int width, int height) = (int.Parse(keys["s"]), int.Parse(keys["v"]));
        Assert.Equal(width * height * 4, all.Length);
        return (width, height, all.ToArray());
    }

    /// <summary>Reads sixels like a terminal: four bytes for each pixel.</summary>
    private static (int Width, int Height, byte[] Pixels) Sixel(string codes)
    {
        Match found = Regex.Match(codes, "\x1bP0;1q\"1;1;(\\d+);(\\d+)([^\x1b]*)\x1b\\\\");
        Assert.True(found.Success);
        (int width, int height) = (int.Parse(found.Groups[1].Value), int.Parse(found.Groups[2].Value));
        var pixels = new byte[width * height * 4];
        var colors = new Dictionary<int, (byte, byte, byte)>();
        (int x, int top, int color) = (0, 0, 0);
        foreach (Match m in Regex.Matches(found.Groups[3].Value, @"#(\d+);2;(\d+);(\d+);(\d+)|#(\d+)|!(\d+)([?-~])|([?-~])|(\$)|(-)"))
        {
            static byte Of(Group percent) => (byte)Math.Round(int.Parse(percent.Value) * 2.55);
            if (m.Groups[1].Success) colors[int.Parse(m.Groups[1].Value)] = (Of(m.Groups[2]), Of(m.Groups[3]), Of(m.Groups[4]));
            else if (m.Groups[5].Success) color = int.Parse(m.Groups[5].Value);
            else if (m.Groups[9].Success) x = 0;
            else if (m.Groups[10].Success) (x, top) = (0, top + 6);
            else
            {
                (int count, char bits) = m.Groups[6].Success ? (int.Parse(m.Groups[6].Value), m.Groups[7].Value[0]) : (1, m.Groups[8].Value[0]);
                for (int i = 0; i < count; i++, x++)
                {
                    for (int bit = 0; bit < 6; bit++)
                    {
                        if (((bits - 63) >> bit & 1) == 0) continue;
                        int at = ((top + bit) * width + x) * 4;
                        (pixels[at], pixels[at + 1], pixels[at + 2]) = colors[color];
                        pixels[at + 3] = 255;
                    }
                }
            }
        }

        return (width, height, pixels);
    }

    [Fact]
    public void Kitty_gets_the_pixels_and_the_text_stays_empty_below()
    {
        (string text, string codes) = Print(Drawing());
        Assert.Equal("\n\n\n", text);
        (int width, int height, byte[] pixels) = Kitty(codes);
        Assert.Equal((80, 80), (width, height)); // 8 × 4 characters
        Assert.Contains("c=8,r=4", codes);
        Assert.StartsWith("\e7\e8\e[4A\r\e_G", codes);
        Assert.EndsWith("\e8", codes);
        UiColor line = UI.Theme.Accent, dot = UI.Theme.Error;
        int left = (40 * 80 + 4) * 4;
        Assert.Equal(line.ToRgb(), (pixels[left], pixels[left + 1], pixels[left + 2]));
        int middle = (45 * 80 + 45) * 4;
        Assert.Equal(dot.ToRgb(), (pixels[middle], pixels[middle + 1], pixels[middle + 2]));
        Assert.Equal(0, pixels[(15 * 80 + 15) * 4 + 3]); // nothing between them
    }

    [Fact]
    public void A_box_is_full_and_a_color_is_behind_every_pixel()
    {
        Picture logo = Picture.From(30, 10, (x, _) => x is > 10 and < 20 ? UiColor.Rgb(0, 0, 0) : UiColor.None);
        (int width, int height, byte[] pixels) = Kitty(Print(logo.Cover(12, 5).On(UiColor.Rgb(255, 255, 255))).Pixels);
        Assert.Equal((120, 100), (width, height));
        Assert.All(Enumerable.Range(0, width * height), i => Assert.Equal(255, pixels[i * 4 + 3]));
        Assert.Equal((255, 255, 255), (pixels[0], pixels[1], pixels[2]));
        int middle = (50 * width + 60) * 4;
        Assert.Equal((0, 0, 0), (pixels[middle], pixels[middle + 1], pixels[middle + 2]));

        // Without a box the last row of characters is filled as well.
        (width, height, pixels) = Kitty(Print(Picture.From(7, 5, (_, _) => UiColor.Rgb(0, 0, 0)).On(UiColor.Rgb(255, 0, 0))).Pixels);
        Assert.All(Enumerable.Range(0, width * height), i => Assert.Equal(255, pixels[i * 4 + 3]));
    }

    [Fact]
    public void Sixels_show_the_same_picture()
    {
        (_, _, byte[] real) = Kitty(Print(Drawing()).Pixels);
        (string text, string codes) = Print(Drawing(), PictureMode.Sixel);
        Assert.Equal("\n\n\n", text);
        (int width, int height, byte[] shown) = Sixel(codes);
        Assert.Equal((80, 78), (width, height)); // only full stripes of six rows
        for (int i = 0; i < shown.Length; i += 4)
        {
            if (real[i + 3] is > 0 and < 255) continue; // a smooth edge
            Assert.Equal(real[i + 3], shown[i + 3]);
            for (int c = 0; c < 3 && real[i + 3] > 0; c++) Assert.InRange(shown[i + c], real[i + c] - 3, real[i + c] + 3);
        }
    }

    /// <summary>A sky has many colors that differ only a little. When some of them are counted together, it has stripes.</summary>
    [Fact]
    public void A_soft_sky_has_no_stripes()
    {
        var pixels = new byte[10 * 198 * 4];
        for (int i = 0; i < 10 * 198; i++) (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = ((byte)(90 + i / 30), (byte)(130 + i / 40), 230, 255);
        using var to = new MemoryStream();
        SixelPicture.Write(to, pixels, 10, 198);
        (_, _, byte[] shown) = Sixel(Encoding.Latin1.GetString(to.ToArray()));
        for (int i = 0; i < shown.Length; i++) Assert.InRange(shown[i], pixels[i] - 2, pixels[i] + 2); // a color is said in percent
    }

    /// <summary>The light around the sun has thousands of colors, and there is room for 255. From some distance they still flow: a few pixels together have the right color.</summary>
    [Fact]
    public void The_light_around_the_sun_has_no_rings()
    {
        const int width = 300, height = 198;
        (int, int, int)[] sky = [(28, 28, 80), (90, 48, 130), (228, 88, 90), (255, 176, 92)];
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < width * height; i++)
        {
            (double x, double y) = (i % width - 190, i / width - 150);
            double light = Math.Pow(Math.Max(0, 1 - Math.Sqrt(x * x + y * y) / 160), 2), down = i / width * 3.0 / height;
            ((int R, int G, int B) one, (int R, int G, int B) two) = (sky[(int)down], sky[(int)down + 1]);
            (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = (Lit(one.R, two.R, 255), Lit(one.G, two.G, 244), Lit(one.B, two.B, 214), 255);

            byte Lit(int from, int to, int sun) => (byte)Math.Round((from + (to - from) * (down % 1)) * (1 - light) + sun * light);
        }

        using var to = new MemoryStream();
        SixelPicture.Write(to, pixels, width, height);
        (_, _, byte[] shown) = Sixel(Encoding.Latin1.GetString(to.ToArray()));
        var wrong = new double[width / 6 * (height / 6) * 4]; // 6 times 6 pixels together
        for (int i = 0; i < pixels.Length; i++) wrong[(i / 4 / width / 6 * (width / 6) + i / 4 % width / 6) * 4 + i % 4] += (shown[i] - pixels[i]) / 36.0;
        Assert.InRange(Math.Sqrt(wrong.Average(one => one * one)), 0, 0.9);
        Assert.InRange(to.Length, 0, 50_000);
    }

    /// <summary>More colors than anybody can count: some are left out, but every pixel has one that is near.</summary>
    [Fact]
    public void Any_number_of_colors_becomes_a_few()
    {
        var random = new Random(1);
        var pixels = new byte[400 * 400 * 4];
        random.NextBytes(pixels);
        for (int i = 3; i < pixels.Length; i += 4) pixels[i] = (byte)(i % 28 == 3 ? 0 : 255);
        byte[] numbers = FewColors.Of(pixels, 400, out List<(byte R, byte G, byte B)> colors);
        Assert.Equal(255, colors.Count);
        for (int i = 0; i < numbers.Length; i++)
        {
            Assert.Equal(pixels[i * 4 + 3] == 0, numbers[i] == FewColors.None);
            if (numbers[i] == FewColors.None) continue;
            (byte r, byte g, byte b) = colors[numbers[i]];
            Assert.InRange(Math.Abs(r - pixels[i * 4]) + Math.Abs(g - pixels[i * 4 + 1]) + Math.Abs(b - pixels[i * 4 + 2]), 0, 110);
        }

        Assert.Equal([FewColors.None, FewColors.None], FewColors.Of(new byte[8], 2, out colors));
        Assert.Empty(colors);
    }

    [Fact]
    public void A_photo_with_many_colors_keeps_its_look()
    {
        var pixels = new byte[60 * 60 * 4];
        for (int i = 0; i < 60 * 60; i++) (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]) = ((byte)(i % 60 * 4), (byte)(i / 60 * 4), (byte)(i % 7 * 30), 255);
        using var to = new MemoryStream();
        SixelPicture.Write(to, pixels, 60, 60);
        (_, _, byte[] shown) = Sixel(Encoding.Latin1.GetString(to.ToArray()));
        double wrong = 0;
        for (int i = 0; i < shown.Length; i++) wrong += Math.Abs(shown[i] - pixels[i]);
        Assert.InRange(wrong / (60 * 60 * 3), 0, 14);
    }

    [Theory]
    [InlineData(PictureMode.Kitty)]
    [InlineData(PictureMode.Sixel)]
    public void It_can_stand_in_everything(PictureMode mode)
    {
        (string text, string codes) = Print(new Columns(Drawing().InPane("One"), Drawing().InPane("Two")), mode);
        Assert.Equal("""
            ╭─ One ────╮  ╭─ Two ────╮
            │          │  │          │
            │          │  │          │
            │          │  │          │
            │          │  │          │
            ╰──────────╯  ╰──────────╯
            """.Replace("\r\n", "\n"), text);
        Assert.Contains("\e8\e[5A\r\e[2C\e", codes);
        Assert.Contains("\e8\e[5A\r\e[16C\e", codes);
        Assert.Equal(2, Film.Count(codes, mode == PictureMode.Kitty ? "a=T" : "\eP0;1q"));
    }

    [Fact]
    public void Text_on_a_drawing_stays_on_top_of_it()
    {
        (string text, string codes) = Print(new Canvas(16, 8).Fill(Tone.Accent).Text(2, 2, "Hi"), PictureMode.Sixel);
        Assert.DoesNotContain("Hi", text);
        Assert.True(codes.IndexOf("Hi", StringComparison.Ordinal) > codes.IndexOf("\eP0;1q", StringComparison.Ordinal));
        Assert.Contains("z=-1", Print(new Canvas(16, 8).Fill(Tone.Accent).Text(2, 2, "Hi")).Pixels);
        Assert.DoesNotContain("z=-1", Print(Drawing()).Pixels);
    }

    [Fact]
    public void What_does_not_fit_or_is_cut_becomes_blocks()
    {
        string blocks = Shown.Text(Drawing(), 40);
        Assert.Equal((blocks, ""), Print(Drawing(), window: 4)); // it would scroll away before it is drawn
        (string cut, string none) = Print(Drawing().InPane().Height(4));
        Assert.Contains("█", cut);
        Assert.Empty(none);
        Assert.Equal((blocks, ""), Print(Drawing(), PictureMode.Blocks));
        Assert.Empty(Print(Drawing().Style(PixelStyles.Braille)).Pixels); // a look was chosen
        Assert.Empty(Print(new Pane("x")).Pixels);
    }

    private static Picture Photo(int width, int height) => Picture.From(width, height, (x, y) => UiColor.Rgb((byte)(x * 255 / width), (byte)(y * 255 / height), 90));

    /// <summary>The columns and rows of every kitty picture.</summary>
    private static (int, int)[] Places(string codes) => [.. Regex.Matches(codes, @"c=(\d+),r=(\d+)").Select(m => (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value)))];

    [Theory]
    [InlineData(400, 300, 80, 24, 62, 23)] // 30 rows as blocks
    [InlineData(400, 300, 80, 10, 24, 9)]
    [InlineData(400, 400, 80, 40, 78, 39)]
    [InlineData(300, 900, 80, 24, 16, 23)]
    [InlineData(1200, 300, 80, 24, 80, 10)] // it fits, so nothing changes
    [InlineData(20, 10, 80, 24, 20, 5)]
    public void A_photo_that_is_higher_than_the_window_becomes_smaller_and_keeps_its_pixels(int width, int height, int columns, int window, int wide, int high)
    {
        (string text, string codes) = Print(Photo(width, height), width: columns, window: window);
        Assert.Equal([(wide, high)], Places(codes));
        Assert.Equal(high, text.Split('\n').Length);
        Assert.StartsWith($"\e7\e8\e[{high}A\r", codes);

        // The pixels have the form of the photo. The last column and the last row of characters can stay empty at their end.
        (int across, int down, byte[] pixels) = Kitty(codes);
        int right = Enumerable.Range(0, across).Last(x => pixels[x * 4 + 3] > 0) + 1, bottom = Enumerable.Range(0, down).Last(y => pixels[y * across * 4 + 3] > 0) + 1;
        Assert.InRange((double)right / bottom / ((double)width / height), 0.98, 1.02);

        (_, string sixels) = Print(Photo(width, height), PictureMode.Sixel, columns, window);
        Assert.InRange(Sixel(sixels).Height, (high * 20) - 5, high * 20);
        // What stays, a file for example, still shows all of it.
        int full = Math.Max(1, (int)Math.Ceiling(Math.Min(1, (double)columns / width) * height / 2));
        Assert.Equal(full, Photo(width, height).Measure(columns).Height);
        Assert.Equal(full, Photo(width, height).ToAnsi(columns).Split('\n').Length);
    }

    [Fact]
    public void Rows_below_a_photo_make_it_a_bit_smaller()
    {
        (string text, string codes) = Print(new Pane(Photo(400, 300), "Leeds in the evening").Title("Photo"), width: 80);
        Assert.Equal([(56, 21)], Places(codes)); // 23 rows without the frame and the text
        Assert.EndsWith("│ Leeds in the evening" + new string(' ', 37) + "│\n╰" + new string('─', 58) + "╯", text);
        Assert.StartsWith("\e7\e8\e[23A\r\e[2C", codes);
        Assert.Equal([(56, 21)], Places(Print(new Stack("Before", Photo(400, 300), "One", "Two"), width: 80).Pixels));
        Assert.Equal([(62, 23), (62, 23)], Places(Print(new Columns(Photo(400, 300), Photo(400, 300)), width: 130).Pixels));
        Assert.Equal([(62, 23)], Places(Print(Photo(400, 300).MaxHeight(30), width: 80).Pixels));
        Assert.Equal([(16, 6)], Places(Print(Photo(400, 300).MaxHeight(6), width: 80).Pixels));
        Assert.Equal([(62, 23)], Places(Print(Photo(40, 30).Expand(), width: 80).Pixels));
    }

    [Fact]
    public void A_photo_that_would_lose_too_much_has_blocks_in_its_full_size()
    {
        var page = new Stack(Photo(400, 300), new Stack([.. Enumerable.Range(1, 13).Select(i => (UiComponent)$"Line {i}")]));
        (string text, string codes) = Print(page, width: 80);
        Assert.Empty(codes);
        Assert.Equal(Shown.Text(page, 80), text);
        Assert.Empty(Print(new Stack(Photo(400, 300), Photo(400, 300)), width: 80).Pixels);
        Assert.Empty(Print(Photo(400, 300), width: 80, window: 1).Pixels);
        // A drawing has lines and texts of a fixed size, so it does not get smaller.
        Assert.Empty(Print(new Canvas(40, 60).Rect(0, 0, 40, 60), width: 80).Pixels);
    }

    [Fact]
    public void A_very_large_window_gets_fewer_pixels_and_not_blocks()
    {
        ScreenBuffer Draw(PictureMode mode, out byte[]? pixels) => new PictureSheet(mode, (20, 40)).Draw(() => Photo(800, 400).Draw(400), 120, ColorMode.TrueColor, out pixels);
        Draw(PictureMode.Kitty, out byte[]? all);
        string codes = Encoding.Latin1.GetString(all!);
        Assert.Equal([(400, 100)], Places(codes)); // 8000 × 4000 real pixels
        (int width, int height, byte[] pixels) = Kitty(codes);
        Assert.InRange(width * height, 3_900_000, 4_000_000);
        Assert.InRange((double)width / height, 1.99, 2.01);
        Assert.Equal(255, pixels[^1]); // to the last corner
        Draw(PictureMode.Sixel, out all); // there every pixel must be sent
        Assert.Null(all);
    }

    [Fact]
    public void Exports_and_recordings_have_blocks()
    {
        Assert.DoesNotContain("\e_G", Drawing().ToAnsi(40));
        (string text, string codes) = Print(UI.Record(() => Drawing().Print(), 20));
        Assert.Contains("█", text);
        Assert.Empty(codes);
        var screen = new MemoryScreen(40, 10);
        UI.Pictures = PictureMode.Kitty;
        screen.Run(() => Drawing().Print());
        Assert.Contains("█", screen.Text);
        Assert.DoesNotContain("\e_G", screen.Codes);
    }

    private static PictureMode Found(string? answer, params (string, string?)[] variables)
    {
        using var _ = new Variables(variables);
        TerminalQuestion.Test = _ => answer is null ? null : Encoding.ASCII.GetBytes(answer);
        PictureSheet.Forget();
        return PictureSheet.Found.Mode;
    }

    [Fact]
    public void The_terminal_says_what_it_can()
    {
        Assert.Equal(PictureMode.Kitty, Found("\e_Gi=31;OK\e\\\e[6;20;10t\e[?62;4c"));
        Assert.Equal(PictureMode.Sixel, Found("\e[6;20;10t\e[?62;4c"));
        Assert.Equal(PictureMode.Blocks, Found("\e[?62;22c"));
        Assert.Equal(PictureMode.Blocks, Found(null));
        Assert.Equal(PictureMode.Blocks, Found("\e_Gi=31;OK\e\\\e[?62;4c", ("TERM_PROGRAM", "Apple_Terminal")));
        Assert.Equal(PictureMode.Sixel, Found("\e[?1c", ("CONSOLETTE_PICTURES", "sixel")));
        Assert.Equal(PictureMode.Blocks, Found("\e_Gi=31;OK\e\\\e[?62c", ("CONSOLETTE_PICTURES", "blocks")));
    }

    [Theory]
    [InlineData("bpaste,clipboard,sixel,title", PictureMode.Sixel)]
    [InlineData("sixel\n", PictureMode.Sixel)]
    [InlineData("bpaste,clipboard,title\n", PictureMode.Blocks)]
    [InlineData("nosixels,title", PictureMode.Blocks)]
    [InlineData("", PictureMode.Blocks)]
    [InlineData(null, PictureMode.Blocks)]
    public void Inside_of_tmux_the_terminal_around_it_decides(string? features, PictureMode expected)
    {
        int asked = 0;
        PictureSheet.TestTmux = () =>
        {
            asked++;
            return features;
        };
        // tmux says 4 for itself, whatever the terminal can do.
        Assert.Equal(expected, Found("\e[6;20;10t\e[?1;2;4c", ("TMUX", "/tmp/tmux-501/default,1,0"), ("TERM", "tmux-256color")));
        Assert.Equal(1, asked);
        Assert.Equal(PictureMode.Sixel, Found("\e[6;20;10t\e[?1;2;4c"));
        Assert.Equal(PictureMode.Sixel, Found("\e[?1c", ("TMUX", "x"), ("CONSOLETTE_PICTURES", "sixel")));
        Assert.Equal(PictureMode.Blocks, Found("\e[?1c", ("TMUX", "x")));
        Assert.Equal(1, asked); // only when tmux says that it can
    }
}
