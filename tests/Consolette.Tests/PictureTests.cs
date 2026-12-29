using System.Buffers.Binary;
using System.IO.Compression;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Canvas and Picture. The files are written here, pixel by pixel, so every kind of PNG and BMP is there.</summary>
public sealed class PictureTests
{
    // ------------------------------------------------------------------ Canvas

    [Fact]
    public void Shapes_in_half_blocks()
    {
        Shown.Is("""
            █▀▀▀▀▀▀█
            █ ▄▀▀▄ █
            █ ▀▄▄▀ █
            █▄▄▄▄▄▄█
            """, new Canvas(8, 8).Rect(0, 0, 8, 8).Rect(2, 2, 4, 4).Erase(2, 2).Erase(5, 2).Erase(2, 5).Erase(5, 5));
        Shown.Is("""
               ▄▄▄
             █▀   ▀█
            █       █
            ▀▄     ▄▀
             ▀▀▄▄▄▀▀
            """, new Canvas(9, 10).Circle(4, 5, 4));
        Shown.Is("""
              ▄▄▄
            ▄█████▄
            ███████
             ▀███▀
            """, new Canvas(7, 8).Disc(3, 4, 3));
        Shown.Is("""
            ▀▄
              ▀▄
                ▀▄
            """, new Canvas(6, 6).Line(0, 0, 5, 5));
    }

    [Fact]
    public void Every_look_has_the_same_size()
    {
        foreach (PixelStyle style in PixelStyles.All)
            Assert.Equal((40, 10), new Canvas(40, 20).Fill(Tone.Accent).Style(style).Measure(80));
        Shown.Presets<PixelStyle>(typeof(PixelStyles), style => new Canvas(16, 8).Rect(0, 0, 16, 8).Circle(8, 4, 2, Tone.Error).Style(style));
        Shown.Is("""
            ⡏⠉⠉⢹
            ⣇⣀⣀⣸
            """, new Canvas(4, 4).Rect(0, 0, 4, 4).Style(PixelStyles.Braille));
        Shown.Is("""
            ● ● ● ●
            ● · · ●
            ● ● ● ●
            """, new Canvas(8, 6).Rect(0, 0, 8, 6).Style(PixelStyles.Dots));
    }

    [Fact]
    public void A_narrow_window_makes_the_whole_drawing_smaller()
    {
        Canvas canvas = new Canvas(40, 20).Rect(0, 0, 40, 20).Line(0, 19, 39, 0, Tone.Error);
        Assert.Equal((20, 5), canvas.Measure(20));
        Assert.Equal((1, 1), canvas.Measure(1));
        Assert.Equal((24, 6), canvas.MaxHeight(6).Measure(80));
        Assert.Equal((80, 20), new Canvas(40, 20).Expand().Measure(80));
        // The corners stay corners.
        Shown.Is("""
            █▀▀▀█
            █▄▄▄█
            """, new Canvas(10, 8).Rect(0, 0, 10, 8), 5);
    }

    [Fact]
    public void Text_stands_on_its_pixel_and_keeps_the_color_behind_it()
    {
        var canvas = new Canvas(12, 4).Fill(UiColor.Rgb(10, 20, 30)).Text(3, 2, "語 ok");
        Shown.Is("████████████\n███語 ok████", canvas);
        ScreenBuffer buffer = Draw(canvas, 12);
        Assert.Equal(UiColor.Rgb(10, 20, 30), buffer.ReadCell(3, 1).Style.Background);
        Shown.Is("ab", new Canvas(4, 2).Text(0, 0, "ab").Text(3, 0, "語"));
    }

    [Fact]
    public void Curves_have_no_holes_and_strange_values_draw_nothing()
    {
        Shown.Is("""
            ▀▄
              ▀▄
            """, new Canvas(4, 4).Curve(x => x));
        string steep = Shown.Text(new Canvas(6, 20).Curve(x => x * 5));
        Assert.All(steep.Split('\n'), row => Assert.NotEqual("", row));
        Shown.Is("", new Canvas(4, 2).Curve(_ => double.NaN).Curve(x => 1 / 0.0).Line(-5, -5, -1, -1).Pixel(9, 9).Circle(-50, -50, 3).Rect(0, 0, 0, 5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Canvas(0, 5));
    }

    [Fact]
    public void Inks_are_colors_tones_and_gradients()
    {
        UiTheme theme = ThemeManager.Current;
        Assert.Equal(theme.Accent, Colors(new Canvas(1, 2).Pixel(0, 0), 1, 2)[0, 0]);
        Assert.Equal(UiColor.Parse("orange"), Colors(new Canvas(1, 2).Pixel(0, 0, "orange"), 1, 2)[0, 0]);
        Assert.Equal(theme.SeriesColor(2), Colors(new Canvas(1, 2).Pixel(0, 0, Ink.Series(2)), 1, 2)[0, 0]);
        UiColor?[,] flow = Colors(new Canvas(20, 2).Fill(Gradient.Ocean), 20, 2);
        Assert.Equal(Gradient.Ocean.At(0), flow[0, 0]);
        Assert.Equal(Gradient.Ocean.At(1), flow[19, 1]);
    }

    // ------------------------------------------------------------------ files

    private const int W = 11, H = 9;

    /// <summary>A picture with every kind of pixel: colors that change, black, white, transparent and half transparent.</summary>
    private static (byte R, byte G, byte B, byte A) Pixel(int x, int y) => (x, y) switch
    {
        (0, 0) => (0, 0, 0, 255),
        (1, 0) => (255, 255, 255, 255),
        (2, 0) => (9, 9, 9, 0),
        _ => ((byte)(x * 23), (byte)(y * 28), (byte)((x * y * 7) % 256), 255),
    };

    public static TheoryData<int, int, bool> Kinds
    {
        get
        {
            var kinds = new TheoryData<int, int, bool>();
            foreach (bool interlaced in new[] { false, true })
            {
                foreach (int bits in new[] { 1, 2, 4, 8, 16 }) kinds.Add(0, bits, interlaced);
                foreach (int bits in new[] { 1, 2, 4, 8 }) kinds.Add(3, bits, interlaced);
                foreach (int kind in new[] { 2, 4, 6 })
                {
                    kinds.Add(kind, 8, interlaced);
                    kinds.Add(kind, 16, interlaced);
                }
            }

            return kinds;
        }
    }

    /// <summary>Gray, colors, palette and transparency, 1 to 16 bits, all five filters, in one piece and interlaced.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Every_kind_of_png(int kind, int bits, bool interlaced)
    {
        int most = (1 << bits) - 1;
        var palette = Enumerable.Range(0, Math.Min(256, most + 1)).Select(i => ((byte)(i * 37), (byte)(255 - i * 11), (byte)(i * 5))).ToArray();
        int Gray(int x, int y) => (x * 5 + y * 3) * (bits == 16 ? 257 : 1) % (most + 1);
        byte Full(int value) => (byte)(bits == 16 ? value >> 8 : value * 255 / most);
        int Raw(byte value) => bits == 16 ? value << 8 | 0x37 : value; // the lower byte must not matter

        int[] Samples(int x, int y)
        {
            var p = Pixel(x, y);
            return kind switch
            {
                0 or 3 => [Gray(x, y)],
                2 => [Raw(p.R), Raw(p.G), Raw(p.B)],
                4 => [Raw(p.G), Raw(p.A)],
                _ => [Raw(p.R), Raw(p.G), Raw(p.B), Raw(p.A)],
            };
        }

        // Gray 0 and the second color of the palette are transparent.
        byte[]? clear = kind == 0 ? [0, 0] : kind == 3 ? [255, 0] : null;
        byte[] file = Png(kind, bits, interlaced, Samples, kind == 3 ? [.. palette.SelectMany(p => new[] { p.Item1, p.Item2, p.Item3 })] : null, clear);
        UiColor?[,] shown = Colors(Picture.From(file).Style(PixelStyles.HalfBlocks), W, H);
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                var p = Pixel(x, y);
                int gray = Gray(x, y);
                UiColor? expected = kind switch
                {
                    0 => gray == 0 ? (UiColor?)null : UiColor.Rgb(Full(gray), Full(gray), Full(gray)),
                    3 => gray == 1 ? (UiColor?)null : UiColor.Rgb(palette[gray].Item1, palette[gray].Item2, palette[gray].Item3),
                    2 => UiColor.Rgb(p.R, p.G, p.B),
                    4 => p.A == 0 ? (UiColor?)null : UiColor.Rgb(p.G, p.G, p.G),
                    _ => p.A == 0 ? (UiColor?)null : UiColor.Rgb(p.R, p.G, p.B),
                };
                Assert.True(expected == shown[x, y], $"{x},{y}: {expected} is {shown[x, y]}");
            }
        }
    }

    [Theory]
    [InlineData(24, false, false)]
    [InlineData(24, true, false)]
    [InlineData(32, false, false)]
    [InlineData(32, false, true)]
    [InlineData(8, false, false)]
    [InlineData(4, true, false)]
    [InlineData(1, false, false)]
    public void Every_kind_of_bmp(int bits, bool topDown, bool masks)
    {
        UiColor[] palette = [.. Enumerable.Range(0, 1 << Math.Min(8, bits)).Select(i => UiColor.Rgb((byte)(i * 37), (byte)(200 - i * 3), (byte)(i * 5)))];
        UiColor?[,] shown = Colors(Picture.From(Bmp(bits, topDown, masks, palette)).Style(PixelStyles.HalfBlocks), W, H);
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                var p = Pixel(x, y);
                UiColor? expected = bits <= 8 ? palette[(x + y) % palette.Length] : masks && p.A == 0 ? (UiColor?)null : UiColor.Rgb(p.R, p.G, p.B);
                Assert.True(expected == shown[x, y], $"{x},{y}: {expected} is {shown[x, y]}");
            }
        }
    }

    [Fact]
    public void A_broken_file_says_what_is_wrong()
    {
        byte[] good = Png(2, 8, false, (x, y) => [x, y, 0], null, null);
        void Fails(string message, byte[] file) => Assert.Contains(message, Assert.Throws<InvalidDataException>(() => Picture.From(file)).Message);

        Fails("empty", []);
        Fails("not a picture", "hello world"u8.ToArray());
        Fails("The JPEG file is broken: it ends too early.", [0xFF, 0xD8, 0xFF, 0xE0, 0, 16]);
        Fails("The GIF file is broken: it ends too early.", "GIF89a"u8.ToArray());
        Fails("WebP", "RIFF    WEBP"u8.ToArray());
        for (int length = 8; length < good.Length; length += 3) Assert.Throws<InvalidDataException>(() => Picture.From(good[..length]));
        byte[] scratched = [.. good];
        scratched[^20] ^= 0x40;
        Fails("damaged", scratched);

        byte[] huge = [.. good];
        BinaryPrimitives.WriteUInt32BigEndian(huge.AsSpan(16), 2_000_000_000);
        BinaryPrimitives.WriteUInt32BigEndian(huge.AsSpan(29), Crc(huge.AsSpan(12, 17)));
        Fails("too large", huge);
        Fails("some of the pixels are missing", Png(2, 8, false, (x, y) => [x, y, 0], null, null, rows: 4));
        Fails("BMP file is broken", Bmp(24, false, false, [])[..100]);
        for (int length = 2; length < 60; length++) Assert.Throws<InvalidDataException>(() => Picture.From(Bmp(24, false, false, [])[..length]));

        string path = Path.Combine(Path.GetTempPath(), $"consolette-{Guid.NewGuid():N}.png");
        try
        {
            File.WriteAllBytes(path, scratched);
            Assert.Contains(path, Assert.Throws<InvalidDataException>(() => Picture.Load(path)).Message);
            File.WriteAllBytes(path, good);
            Assert.Equal((W, H), Picture.Load(path).Pixels);
        }
        finally
        {
            File.Delete(path);
        }

        Assert.Throws<FileNotFoundException>(() => Picture.Load("no-such-file.png"));
    }

    // ------------------------------------------------------------------ Picture

    [Fact]
    public void A_smaller_picture_is_the_average_of_the_light()
    {
        // Black and white in turns is light gray (188), not the 128 of the plain numbers.
        Picture stripes = Picture.From(8, 8, (x, _) => x % 2 == 0 ? UiColor.Rgb(0, 0, 0) : UiColor.Rgb(255, 255, 255));
        UiColor?[,] shown = Colors(stripes.Style(PixelStyles.HalfBlocks), 4, 4);
        Assert.All(shown.Cast<UiColor?>(), color => Assert.Equal(UiColor.Rgb(188, 188, 188), color));
        // Transparent pixels do not make the others darker.
        Picture half = Picture.From(2, 4, (x, y) => y > 1 ? UiColor.None : UiColor.Rgb(200, 100, 50));
        Assert.Equal(UiColor.Rgb(200, 100, 50), Colors(half.Style(PixelStyles.HalfBlocks), 1, 2)[0, 0]);
        Assert.Null(Colors(half, 1, 2)[0, 1]);
    }

    [Fact]
    public void Size_of_a_picture()
    {
        Picture picture = Picture.From(100, 60, (x, y) => UiColor.Rgb((byte)x, (byte)y, 0));
        Assert.Equal((80, 24), picture.Measure(80));
        Assert.Equal((100, 30), picture.Measure(200));
        Assert.Equal((200, 60), Picture.From(100, 60, (_, _) => UiColor.White).Expand().Measure(200));
        Assert.Equal((1, 1), picture.Measure(1));
        Assert.Equal(10, picture.MaxHeight(10).Measure(80).Height);
        // In a layout it is as large as its area.
        Assert.Equal(6, new Split("a").Show("a", picture).Height(6).Measure(80).Height);
        Shown.Presets<PixelStyle>(typeof(PixelStyles), style => Picture.From(90, 60, (x, y) => UiColor.Rgb((byte)(x * 2), (byte)(y * 4), (byte)(x / 3 % 2 * 90))).Style(style));
    }

    [Fact]
    public void Gray_and_few_colors()
    {
        Picture Colored() => Picture.From(12, 12, (x, y) => UiColor.Rgb((byte)(x * 20), (byte)(y * 20), 120)).Style(PixelStyles.HalfBlocks);
        foreach (UiColor? color in Colors(Colored().Gray(), 12, 12)) Assert.True(color is { } c && c.R == c.G && c.G == c.B);

        UiColor red = UiColor.Rgb(255, 0, 0), white = UiColor.Rgb(255, 255, 255);
        UiColor?[] dots = [.. Colors(Picture.From(16, 16, (_, _) => UiColor.Rgb(255, 128, 128)).Dither(red, white).Style(PixelStyles.HalfBlocks), 16, 16).Cast<UiColor?>()];
        Assert.All(dots, color => Assert.True(color == red || color == white));
        Assert.InRange(dots.Count(color => color == red), 80, 176); // about half of 256
        Assert.All(Colors(Colored().Dither(ColorMode.Ansi16), 12, 12).Cast<UiColor?>(), color => Assert.Equal(ColorKind.Ansi16, color!.Value.Kind));
    }

    [Fact]
    public void Without_colors_a_picture_is_made_of_letters()
    {
        Picture ramp = Picture.From(8, 2, (x, _) => UiColor.Rgb((byte)(x * 36), (byte)(x * 36), (byte)(x * 36)));
        string text = ramp.ToText();
        Assert.Equal(8, text.Length);
        Assert.Equal('@', text[^1]);
        Assert.True(text.Distinct().Count() > 5, text);
        Assert.Equal(text, ramp.Style(PixelStyles.HalfBlocks).ToText());
        // A shape in one color is a shape without colors too.
        Assert.Equal("▀▄▀▄", Picture.From(4, 2, (x, y) => (x + y) % 2 == 0 ? UiColor.White : UiColor.None).ToText());
        Assert.Contains("▀", Shown.Text(Picture.From(2, 2, (x, y) => UiColor.Rgb((byte)(x * 90), (byte)(y * 90), 0))));
    }

    // ------------------------------------------------------------------ tools

    private static ScreenBuffer Draw(UiComponent component, int width)
    {
        var buffer = ScreenBuffer.Create(width, component.Measure(width).Height);
        component.RenderComponent(buffer, 0, 0, width, buffer.Height);
        return buffer;
    }

    /// <summary>The pixels of half blocks. Null is empty.</summary>
    private static UiColor?[,] Colors(UiComponent component, int width, int height)
    {
        ScreenBuffer buffer = Draw(component, width);
        Assert.Equal((height + 1) / 2, buffer.Height);
        var colors = new UiColor?[width, height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Cell cell = buffer.ReadCell(x, y / 2);
                UiColor front = cell.Style.Foreground, back = cell.Style.Background;
                UiColor color = (char)cell.Rune.Value switch
                {
                    '█' => front,
                    '▀' => y % 2 == 0 ? front : back,
                    '▄' => y % 2 == 0 ? back : front,
                    _ => UiColor.None,
                };
                colors[x, y] = color.Kind == ColorKind.None ? (UiColor?)null : color;
            }
        }

        return colors;
    }

    private static byte[] Png(int kind, int bits, bool interlaced, Func<int, int, int[]> samples, byte[]? palette, byte[]? clear, int rows = H)
    {
        int count = kind switch { 2 => 3, 4 => 2, 6 => 4, _ => 1 }, back = Math.Max(1, count * bits / 8);
        using var raw = new MemoryStream();
        (int, int, int, int)[] passes = interlaced
            ? [(0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2)]
            : [(0, 0, 1, 1)];
        foreach ((int left, int top, int stepX, int stepY) in passes)
        {
            byte[]? above = null;
            int filter = 0;
            for (int y = top; y < rows; y += stepY)
            {
                var line = new List<byte>();
                int used = 0;
                for (int x = left; x < W; x += stepX)
                {
                    foreach (int sample in samples(x, y))
                    {
                        for (int bit = bits - 1; bit >= 0; bit--, used++)
                        {
                            if (used % 8 == 0) line.Add(0);
                            line[^1] |= (byte)((sample >> bit & 1) << (7 - used % 8));
                        }
                    }
                }

                if (line.Count == 0) continue;
                above ??= new byte[line.Count];
                raw.WriteByte((byte)filter);
                for (int i = 0; i < line.Count; i++)
                {
                    int a = i >= back ? line[i - back] : 0, b = above[i], c = i >= back ? above[i - back] : 0, p = a + b - c;
                    int near = Math.Abs(p - a) <= Math.Abs(p - b) && Math.Abs(p - a) <= Math.Abs(p - c) ? a : Math.Abs(p - b) <= Math.Abs(p - c) ? b : c;
                    raw.WriteByte((byte)(line[i] - filter switch { 0 => 0, 1 => a, 2 => b, 3 => (a + b) / 2, _ => near }));
                }

                above = [.. line];
                filter = (filter + 1) % 5;
            }
        }

        using var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true)) zlib.Write(raw.ToArray());
        byte[] data = packed.ToArray(), header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, W);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), H);
        (header[8], header[9], header[12]) = ((byte)bits, (byte)kind, (byte)(interlaced ? 1 : 0));
        var file = new List<byte> { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        void Add(string name, byte[] body)
        {
            byte[] part = [.. System.Text.Encoding.ASCII.GetBytes(name), .. body];
            var number = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(number, body.Length);
            file.AddRange(number);
            file.AddRange(part);
            BinaryPrimitives.WriteUInt32BigEndian(number, Crc(part));
            file.AddRange(number);
        }

        Add("IHDR", header);
        Add("tEXt", "Title\0test"u8.ToArray()); // unknown parts are left out
        if (palette is not null) Add("PLTE", palette);
        if (clear is not null) Add("tRNS", clear);
        Add("IDAT", data[..(data.Length / 2)]);
        Add("IDAT", data[(data.Length / 2)..]);
        Add("IEND", []);
        return [.. file];
    }

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint crc = uint.MaxValue;
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++) crc = (crc & 1) != 0 ? crc >> 1 ^ 0xEDB88320 : crc >> 1;
        }

        return ~crc;
    }

    private static byte[] Bmp(int bits, bool topDown, bool masks, UiColor[] palette)
    {
        int line = (W * bits + 31) / 32 * 4, header = masks ? 56 : 40, colors = bits <= 8 ? palette.Length : 0, start = 14 + header + colors * 4;
        var file = new byte[start + line * H];
        "BM"u8.CopyTo(file);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), start);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(14), header);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(18), W);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(22), topDown ? -H : H);
        file[26] = 1;
        file[28] = (byte)bits;
        if (masks)
        {
            file[30] = 3;
            // Another order than usual: alpha, blue, green, red.
            uint[] parts = [0xFF, 0xFF00, 0xFF0000, 0xFF000000];
            for (int i = 0; i < 4; i++) BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(54 + i * 4), parts[i]);
        }

        for (int i = 0; i < colors; i++) (file[14 + header + i * 4], file[15 + header + i * 4], file[16 + header + i * 4]) = (palette[i].B, palette[i].G, palette[i].R);
        for (int y = 0; y < H; y++)
        {
            Span<byte> row = file.AsSpan(start + line * (topDown ? y : H - 1 - y), line);
            for (int x = 0; x < W; x++)
            {
                var p = Pixel(x, y);
                if (bits <= 8) row[x * bits / 8] |= (byte)((x + y) % palette.Length << (8 - bits - x * bits % 8));
                else if (masks) (row[x * 4], row[x * 4 + 1], row[x * 4 + 2], row[x * 4 + 3]) = (p.R, p.G, p.B, p.A);
                else (row[x * bits / 8], row[x * bits / 8 + 1], row[x * bits / 8 + 2]) = (p.B, p.G, p.R);
            }
        }

        return file;
    }

    /// <summary>A BMP file with 8 bits for a pixel that says this about the size of its header.</summary>
    internal static byte[] BmpWithHeader(int size)
    {
        byte[] file = Bmp(8, false, false, [.. Enumerable.Repeat(UiColor.Rgb(1, 2, 3), 256)]);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(14), size);
        return file;
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(int.MaxValue - 13)]
    [InlineData(5000)]
    [InlineData(39)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void A_wrong_header_size_is_a_broken_file(int size) =>
        Assert.Contains("BMP file is broken", Assert.Throws<InvalidDataException>(() => Picture.From(BmpWithHeader(size))).Message);

    [Theory]
    [InlineData("png", 10_000, 10_000, 8)]
    [InlineData("png", 100_000_000, 1, 16)]
    [InlineData("png interlaced", 10_000, 10_000, 8)]
    [InlineData("bmp", 10_000, 10_000, 24)]
    [InlineData("bmp", int.MaxValue, int.MaxValue, 32)]
    public void A_small_file_does_not_get_a_lot_of_memory(string kind, int width, int height, int bits)
    {
        byte[] file = kind == "bmp" ? Bmp(bits, false, false, []) : Png(2, bits, kind != "png", (_, _) => [1, 2, 3], null, null);
        if (kind == "bmp")
        {
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(18), width);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(22), height);
        }
        else
        {
            BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(16), width);
            BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(20), height);
            BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(29), Crc(file.AsSpan(12, 17)));
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Throws<InvalidDataException>(() => Picture.From(file));
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_000_000);
    }

    [Fact]
    public void A_large_picture_in_one_color_is_a_small_file()
    {
        // Nearly the best that packing can do: it must not be taken for a broken file.
        byte[] file = Png(0, 1, false, (_, _) => [1], null, null, rows: 60_000);
        BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(20), 60_000);
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(29), Crc(file.AsSpan(12, 17)));
        Assert.Equal((W, 60_000), Picture.From(file).Pixels);
    }
}
