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
}
