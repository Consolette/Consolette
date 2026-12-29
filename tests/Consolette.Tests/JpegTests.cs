using System.Buffers.Binary;

namespace Consolette.Tests;

/// <summary>JPEG files of every kind. They are written here, see <see cref="JpegWriter"/>.</summary>
public sealed class JpegTests
{
    // Soft colors, as in a photo: what a JPEG file keeps well.
    private static (int R, int G, int B) Soft(int x, int y) => ((int)(128 + 90 * Math.Sin(x / 19.0)), (int)(120 + 80 * Math.Cos((x + y) / 23.0)), (int)(130 + 70 * Math.Sin(y / 17.0)));

    private static JpegWriter Writer(int width, int height, string kind, bool progressive = false)
    {
        int[] Hues(int x, int y) => JpegWriter.Hues(Soft(x, y).R, Soft(x, y).G, Soft(x, y).B);
        int[] Colors(int x, int y) => [Soft(x, y).R, Soft(x, y).G, Soft(x, y).B];
        const int Black = 200;
        return kind switch
        {
            "gray" => new(width, height, (x, y) => [Soft(x, y).G]) { Parts = [(1, 1)], Progressive = progressive },
            "gray with large blocks" => new(width, height, (x, y) => [Soft(x, y).G]) { Parts = [(2, 2)], Progressive = progressive },
            "4:4:4" => new(width, height, Hues) { Progressive = progressive },
            "4:2:2" => new(width, height, Hues) { Parts = [(2, 1), (1, 1), (1, 1)], Progressive = progressive },
            "4:4:0" => new(width, height, Hues) { Parts = [(1, 2), (1, 1), (1, 1)], Progressive = progressive },
            "4:2:0" => new(width, height, Hues) { Parts = [(2, 2), (1, 1), (1, 1)], Progressive = progressive },
            "4:1:1" => new(width, height, Hues) { Parts = [(4, 1), (1, 1), (1, 1)], Progressive = progressive },
            "3 to 2" => new(width, height, Hues) { Parts = [(3, 2), (2, 1), (1, 2)], Progressive = progressive },
            "restarts" => new(width, height, Hues) { Parts = [(2, 2), (1, 1), (1, 1)], Restart = 2, Progressive = progressive },
            "apart" => new(width, height, Hues) { Parts = [(2, 2), (1, 1), (1, 1)], Apart = true, Restart = 5, Progressive = progressive },
            "long steps" => new(width, height, Hues) { LongSteps = true, Kind = 0xC1, Progressive = progressive },
            "RGB by Adobe" => new(width, height, Colors) { Adobe = 0, Progressive = progressive },
            "RGB by name" => new(width, height, Colors) { Names = "RGB", Progressive = progressive },
            "hues by Adobe" => new(width, height, Hues) { Names = "RGB", Adobe = 1, Progressive = progressive },
            "CMYK" => new(width, height, (x, y) => [.. Colors(x, y).Select(v => 255 - v), 255 - Black]) { Parts = [(1, 1), (1, 1), (1, 1), (1, 1)], Progressive = progressive },
            "CMYK by Adobe" => new(width, height, (x, y) => [.. Colors(x, y), Black]) { Parts = [(1, 1), (1, 1), (1, 1), (1, 1)], Adobe = 0, Progressive = progressive },
            "YCCK" => new(width, height, (x, y) => [.. JpegWriter.Hues(255 - Soft(x, y).R, 255 - Soft(x, y).G, 255 - Soft(x, y).B), Black]) { Parts = [(2, 2), (1, 1), (1, 1), (2, 2)], Adobe = 2, Progressive = progressive },
            _ => throw new ArgumentException(kind),
        };
    }

    private static readonly string[] Kinds =
        ["gray", "gray with large blocks", "4:4:4", "4:2:2", "4:4:0", "4:2:0", "4:1:1", "3 to 2", "restarts", "apart", "long steps", "RGB by Adobe", "RGB by name", "hues by Adobe", "CMYK", "CMYK by Adobe", "YCCK"];

    public static TheoryData<string, int, int> Files
    {
        get
        {
            var files = new TheoryData<string, int, int>();
            foreach (string kind in Kinds)
            {
                foreach ((int width, int height) in new[] { (1, 1), (8, 8), (17, 9), (70, 41) }) files.Add(kind, width, height);
            }

            return files;
        }
    }

    [Theory]
    [MemberData(nameof(Files))]
    public void Every_kind_of_jpeg_looks_like_the_original(string kind, int width, int height)
    {
        PixelData shown = PixelData.Read(Writer(width, height, kind).Write());
        Assert.Equal((width, height), (shown.Width, shown.Height));
        double wrong = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                (int r, int g, int b) = Soft(x, y);
                if (kind.StartsWith("gray", StringComparison.Ordinal)) (r, b) = (g, g);
                if (kind.Contains("CMYK") || kind == "YCCK") (r, g, b) = (r * 200 / 255, g * 200 / 255, b * 200 / 255);
                ReadOnlySpan<byte> pixel = shown.Rgba.AsSpan(shown.At(x, y), 4);
                wrong += Math.Abs(pixel[0] - r) + Math.Abs(pixel[1] - g) + Math.Abs(pixel[2] - b);
                Assert.Equal(255, pixel[3]);
            }
        }

        Assert.InRange(wrong / (3 * width * height), 0, 2.5);
    }

    /// <summary>The same values, first the rough ones and then bit by bit the rest: there is no reason for any difference.</summary>
    [Theory]
    [MemberData(nameof(Files))]
    public void A_progressive_file_gives_the_same_pixels(string kind, int width, int height)
    {
        byte[] normal = Writer(width, height, kind).Write(), progressive = Writer(width, height, kind, progressive: true).Write();
        Assert.Contains("\xFF\xC2", System.Text.Encoding.Latin1.GetString(progressive));
        Assert.Equal(PixelData.Read(normal).Rgba, PixelData.Read(progressive).Rgba);
    }

    [Fact]
    public void Hard_edges_and_noise_need_every_code()
    {
        // Far values, long runs of zeros and codes of 16 bits.
        var random = new Random(5);
        int[] noise = [.. Enumerable.Range(0, 48 * 48).Select(i => i / 48 < 16 ? random.Next(256) : i % 7 == 0 ? 255 : 0)];
        int[] Pixel(int x, int y) => [noise[y * 48 + x]];
        PixelData normal = PixelData.Read(new JpegWriter(48, 48, Pixel) { Parts = [(1, 1)] }.Write());
        Assert.Equal(normal.Rgba, PixelData.Read(new JpegWriter(48, 48, Pixel) { Parts = [(1, 1)], Progressive = true, Restart = 7 }.Write()).Rgba);
        Assert.InRange(Enumerable.Range(0, 48 * 48).Average(i => Math.Abs(normal.Rgba[i * 4] - noise[i])), 0, 2.5);
    }

    /// <summary>A picture with four corners: red, green, blue and white, from the upper left one in reading order.</summary>
    private static string Corners(PixelData data)
    {
        char Color(int x, int y)
        {
            ReadOnlySpan<byte> pixel = data.Rgba.AsSpan(data.At(x, y), 4);
            return (pixel[0] > 128, pixel[1] > 128, pixel[2] > 128) switch { (true, false, false) => 'R', (false, true, false) => 'G', (false, false, true) => 'B', (true, true, true) => 'W', _ => '?' };
        }

        return $"{data.Width}x{data.Height} {Color(0, 0)}{Color(data.Width - 1, 0)}{Color(0, data.Height - 1)}{Color(data.Width - 1, data.Height - 1)}";
    }

    [Theory]
    [InlineData(1, "32x16 RGBW")]
    [InlineData(2, "32x16 GRWB")]
    [InlineData(3, "32x16 WBGR")]
    [InlineData(4, "32x16 BWRG")]
    [InlineData(5, "16x32 RBGW")]
    [InlineData(6, "16x32 BRWG")]
    [InlineData(7, "16x32 WGBR")]
    [InlineData(8, "16x32 GWRB")]
    [InlineData(0, "32x16 RGBW")]
    [InlineData(9, "32x16 RGBW")]
    public void A_photo_stands_upright(int turn, string expected)
    {
        static int[] Pixel(int x, int y) => (x < 16, y < 8) switch { (true, true) => JpegWriter.Hues(255, 0, 0), (false, true) => JpegWriter.Hues(0, 255, 0), (true, false) => JpegWriter.Hues(0, 0, 255), _ => JpegWriter.Hues(255, 255, 255) };
        foreach (bool little in new[] { false, true })
        {
            foreach (bool progressive in new[] { false, true })
            {
                byte[] file = new JpegWriter(32, 16, Pixel) { Exif = (turn, little), Progressive = progressive }.Write();
                Assert.Equal(expected, Corners(PixelData.Read(file)));
                Assert.Equal(expected.StartsWith("16", StringComparison.Ordinal) ? (16, 32) : (32, 16), Picture.From(file).Pixels);
                // A damaged hint is no reason to refuse the photo.
                for (int at = 12; at < 50; at++)
                {
                    byte[] scratched = [.. file];
                    scratched[at] ^= 0xFF;
                    Assert.Contains(Corners(PixelData.Read(scratched)), new[] { "32x16 RGBW", expected });
                }
            }
        }
    }

    [Fact]
    public void A_turned_photo_is_drawn_upright()
    {
        static int[] Pixel(int x, int y) => [x < 16 ? 250 : 20];
        byte[] lying = new JpegWriter(32, 16, Pixel) { Parts = [(1, 1)], Exif = (6, false) }.Write(), standing = new JpegWriter(16, 32, (x, y) => Pixel(y, x)) { Parts = [(1, 1)] }.Write();
        Assert.Equal(Picture.From(standing).ToAnsi(8), Picture.From(lying).ToAnsi(8));
        Assert.Equal(Picture.From(standing).ToAnsi(80), Picture.From(lying).ToAnsi(80));
    }

    // ------------------------------------------------------------------ broken files

    private static void Fails(string message, byte[] file) => Assert.Contains(message, Assert.Throws<InvalidDataException>(() => Picture.From(file)).Message);

    [Fact]
    public void Rare_kinds_say_what_they_are()
    {
        byte[] Of(byte kind, byte bits = 8) => new JpegWriter(16, 16, (x, _) => [x, 128, 128]) { Kind = kind, Bits = bits }.Write();
        Fails("without a loss", Of(0xC3));
        Fails("arithmetic", Of(0xC9));
        Fails("arithmetic", Of(0xCA));
        Fails("12 bits", Of(0xC1, 12));
        Fails("unknown values", Of(0xC0, 9));
        Fails("The JPEG file is broken: some of the pixels are missing.", [0xFF, 0xD8, 0xFF, 0xD9]);
        Assert.Equal((16, 16), Picture.From([.. Of(0xC0), 1, 2, 3, 0xFF, 0xD8]).Pixels); // what comes behind the end does not matter
        Assert.Equal((16, 16), Picture.From(Of(0xC0)[..^2]).Pixels); // some cameras forget the end
    }

    private static byte[][] Samples =>
    [
        Writer(33, 25, "4:2:0").Write(), Writer(33, 25, "restarts").Write(), Writer(20, 20, "apart").Write(), Writer(17, 17, "YCCK").Write(),
        Writer(33, 25, "4:2:0", progressive: true).Write(), Writer(33, 25, "restarts", progressive: true).Write(),
    ];

    [Fact]
    public void A_file_that_was_cut_off_is_broken()
    {
        foreach (byte[] file in Samples)
        {
            for (int length = 3; length < file.Length; length++)
            {
                try
                {
                    Picture.From(file[..length]);
                    // Only the last scan of a file or its end is missing: what is there is a whole picture.
                    Assert.True(length > file.Length / 3, $"{length} of {file.Length} bytes");
                }
                catch (InvalidDataException e)
                {
                    Assert.StartsWith("The JPEG file is broken", e.Message);
                }
            }
        }

        byte[] normal = Samples[0];
        for (int length = 3; length < normal.Length - 3; length++) Assert.Throws<InvalidDataException>(() => Picture.From(normal[..length]));
    }

    [Fact]
    public void A_damaged_file_never_hangs_and_never_takes_a_lot_of_memory()
    {
        var random = new Random(7);
        byte[][] samples = Samples;
        int broken = 0;
        long most = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 3000; i++)
        {
            byte[] file = [.. samples[i % samples.Length]];
            for (int k = 0; k < 1 + i % 3; k++) file[random.Next(2, file.Length)] = (byte)random.Next(256);
            long before = GC.GetAllocatedBytesForCurrentThread();
            try
            {
                PixelData.Read(file);
            }
            catch (InvalidDataException)
            {
                broken++;
            }

            most = Math.Max(most, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.InRange(broken, 300, 2999);
        Assert.InRange(most, 0, 40_000_000); // a height that became larger, with enough bits for it
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 30);
    }

    [Theory]
    [InlineData("4:4:4", false)]
    [InlineData("4:4:4", true)]
    [InlineData("gray", false)]
    [InlineData("apart", false)]
    [InlineData("YCCK", true)]
    public void A_small_file_does_not_get_a_lot_of_memory(string kind, bool progressive)
    {
        byte[] file = Writer(8, 8, kind, progressive).Write();
        int head = Enumerable.Range(0, file.Length).First(i => file[i] == 0xFF && file[i + 1] is 0xC0 or 0xC2 && file[i + 4] == 8);
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(head + 5), 10_000);
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(head + 7), 10_000);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Fails("some of the pixels are missing", file);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_000_000);
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(head + 5), 60_000);
        BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(head + 7), 60_000);
        Fails("too large", file);
    }

    [Fact]
    public void Many_scans_without_a_content_do_not_take_minutes()
    {
        byte[] file = Writer(16, 16, "gray", progressive: true).Write();
        int first = Enumerable.Range(0, file.Length).Where(i => file[i] == 0xFF && file[i + 1] == 0xDA).ElementAt(1); // a scan of a few bytes
        int next = Enumerable.Range(first + 2, file.Length).First(i => file[i] == 0xFF && file[i + 1] == 0xDA);
        Fails("too many parts", [.. file[..next], .. Enumerable.Repeat(file[first..next], 5000).SelectMany(scan => scan), 0xFF, 0xD9]);
    }
}
