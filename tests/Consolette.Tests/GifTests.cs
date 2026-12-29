using System.Buffers.Binary;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>GIF files, still and moving. They are written here, see <see cref="GifWriter"/>.</summary>
public sealed class GifTests
{
    private static readonly (byte, byte, byte) Red = (200, 0, 0), Green = (0, 160, 0), Blue = (0, 0, 220), White = (255, 255, 255);

    private static (int R, int G, int B, int Solid) At(PixelData data, int x, int y) => (data.Rgba[data.At(x, y)], data.Rgba[data.At(x, y) + 1], data.Rgba[data.At(x, y) + 2], data.Rgba[data.At(x, y) + 3]);

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(16)]
    [InlineData(17)]
    [InlineData(128)]
    [InlineData(256)]
    public void Every_number_of_colors_gives_the_exact_pixels(int count)
    {
        // Random pixels need many codes: they grow to 12 bits and start again. A calm picture has very long ones.
        var random = new Random(count);
        (byte R, byte G, byte B)[] colors = [.. Enumerable.Range(0, count).Select(i => ((byte)(i * 7), (byte)(255 - i), (byte)(i * 31)))];
        foreach ((int width, int height) in new[] { (1, 1), (100, 100), (3, 40), (257, 5) })
        {
            foreach (bool calm in new[] { false, true })
            {
                int[] pixels = [.. Enumerable.Range(0, width * height).Select(i => calm ? i / 999 % count : random.Next(count))];
                foreach (bool interlaced in new[] { false, true })
                {
                    foreach (bool own in new[] { false, true })
                    {
                        var writer = own ? new GifWriter(width, height) : new GifWriter(width, height, colors);
                        PixelData data = PixelData.Read(writer.Note("a note").Add((x, y) => pixels[y * width + x], interlaced: interlaced, own: own ? colors : null).Write());
                        Assert.Null(data.Movie);
                        Assert.Equal((width, height), (data.Width, data.Height));
                        Assert.Equal(pixels.SelectMany(i => new[] { colors[i].R, colors[i].G, colors[i].B, (byte)255 }), data.Rgba);
                    }
                }
            }
        }
    }

    [Fact]
    public void One_color_and_a_smaller_picture_can_be_empty()
    {
        PixelData data = PixelData.Read(new GifWriter(4, 3, Red, Green, Blue).Add((x, _) => x, x: 1, y: 1, wide: 3, high: 1, empty: 1).Write());
        Assert.Equal((0, 0, 0, 0), At(data, 0, 0));
        Assert.Equal((200, 0, 0, 255), At(data, 1, 1));
        Assert.Equal((0, 0, 0, 0), At(data, 2, 1));
        Assert.Equal((0, 0, 220, 255), At(data, 3, 1));
        // A picture that is partly outside, and a file without a size of its own.
        data = PixelData.Read(new GifWriter(2, 2, Red, Green).Add((x, y) => (x + y) % 2, x: 1, y: 1, wide: 5, high: 5).Write());
        Assert.Equal([(0, 0, 0, 0), (200, 0, 0, 255)], [At(data, 1, 0), At(data, 1, 1)]);
        Assert.Equal((5, 4), Picture.From(new GifWriter(0, 0, Red, Green).Add((_, _) => 1, wide: 5, high: 4).Write()).Pixels);
    }

    // ------------------------------------------------------------------ pictures that move

    /// <summary>Red, green and blue for 100, 200 and 300 ms.</summary>
    private static GifWriter Lamps() => new GifWriter(4, 4, Red, Green, Blue).Loop().Add((_, _) => 0, pause: 10).Add((_, _) => 1, pause: 20).Add((_, _) => 2, pause: 30);

    [Fact]
    public void Every_picture_has_its_time()
    {
        GifFile movie = PixelData.Read(Lamps().Write()).Movie!;
        int Now(double ms) => movie.At(TimeSpan.FromMilliseconds(ms));
        Assert.Equal([0, 0, 1, 1, 2, 2, 0, 1], [Now(0), Now(99), Now(100), Now(150), Now(300), Now(599), Now(650), Now(6100)]);
        // Without a word about it the film runs once. A pause of 0 or 1 is 100 ms, as everywhere.
        movie = PixelData.Read(new GifWriter(2, 2, Red, Green).Add((_, _) => 0, pause: 0).Add((_, _) => 1, pause: 1).Write()).Movie!;
        Assert.Equal([0, 1, 1, 1], [Now(99), Now(100), Now(250), Now(100_000)]);
        movie = PixelData.Read(new GifWriter(2, 2, Red, Green).Loop(1).Add((_, _) => 0).Add((_, _) => 1).Write()).Movie!;
        Assert.Equal([0, 1, 0, 1, 1], [Now(0), Now(100), Now(200), Now(300), Now(400)]);
    }

    private static string Name(Cell cell) => cell.Style.Foreground is { Kind: ColorKind.Rgb } color ? color.R > 100 ? "red" : color.G > 100 ? "green" : "blue" : "nothing";

    [Fact]
    public void It_moves_in_a_live_picture_and_nowhere_else()
    {
        Picture lamps = Picture.From(Lamps().Write());
        Assert.True(lamps.Moves);
        Assert.False(Picture.From(new GifWriter(2, 2, Red).Add((_, _) => 0).Write()).Moves);
        string first = lamps.ToAnsi(4);
        Assert.Equal(first, UI.Capture(() => lamps.Print(), 4, ColorMode.TrueColor).TrimEnd('\n'));
        foreach (bool late in new[] { true, false }) // the second time it begins with its first picture again
        {
            var screen = new MemoryScreen(20, 6);
            string Now(double wait)
            {
                screen.Wait(wait);
                string code = screen.Picture().ToAnsi(4);
                return code.Contains("2;200;0;0") ? "red" : code.Contains("2;0;160;0") ? "green" : code.Contains("2;0;0;220") ? "blue" : code;
            }

            screen.Run(() => UI.Live(live =>
            {
                live.Show("Loading");
                if (late) screen.Wait(5);
                live.Show(lamps);
                Assert.Equal(["red", "green", "blue", "blue", "red"], [Now(0.05), Now(0.15), Now(0.2), Now(0.2), Now(0.1)]);
                screen.Wait(0.15);
            }));
            Assert.Equal("red", Now(0)); // what stays on the screen is the first one
        }

        Assert.Equal(first, lamps.ToAnsi(4)); // and again the first one
    }

    [Theory]
    [InlineData(0, "gggg")] // stays
    [InlineData(1, "gggg")] // stays too
    [InlineData(2, "rr  ")] // becomes empty
    [InlineData(3, "rrrr")] // what was there before comes back
    public void A_picture_is_taken_away_in_its_own_way(int remove, string row)
    {
        // Red everywhere, then green in a part, then a picture that changes only the last row.
        PixelData data = PixelData.Read(new GifWriter(4, 3, Red, Green, Blue)
            .Add((_, _) => 0)
            .Add((_, _) => 1, x: remove < 2 ? 0 : 2, y: 0, wide: remove < 2 ? 4 : 2, high: 2, remove: remove)
            .Add((_, _) => 2, y: 2, high: 1).Write());
        string Row(int y) => string.Concat(Enumerable.Range(0, 4).Select(x => At(data, x, y) switch { (200, _, _, 255) => 'r', (_, 160, _, 255) => 'g', (_, _, 220, 255) => 'b', _ => ' ' }));
        GifFile movie = data.Movie!;
        foreach (int again in new[] { 1, 2 }) // back to the start and once more
        {
            movie.Show(0);
            Assert.Equal(["rrrr", "rrrr", "rrrr"], [Row(0), Row(1), Row(2)]);
            movie.Show(2);
            Assert.Equal([row, row, "bbbb"], [Row(0), Row(1), Row(2)]);
            movie.Show(1);
            Assert.Equal(remove < 2 ? "gggg" : "rrgg", Row(1));
        }
    }

    [Fact]
    public void A_very_long_film_does_not_keep_all_its_pictures()
    {
        var writer = new GifWriter(40, 40, Red, Green, Blue).Loop();
        for (int i = 0; i < 3000; i++)
        {
            int color = i % 3;
            writer.Add((_, _) => color, wide: 40, high: 40);
        }

        Picture film = Picture.From(writer.Write());
        // All of them in 100 × 50 characters would be 300 MB. In a small place there is room for them, so they are unpacked only once.
        foreach ((int width, int kept) in new[] { (100, 1), (20, 3000) })
        {
            var screen = new MemoryScreen(width, 60);
            screen.Run(() => UI.Live(film.Expand(), () =>
            {
                for (int i = 0; i < 50; i++) screen.Wait(0.1);
                Assert.Equal(kept, film.Kept);
            }));
        }
    }

    /// <summary>The rows of a screen that have a part of a film in them.</summary>
    private static int RowsOfFilm(MemoryScreen screen) => screen.Text.Split('\n').Count(line => line.Contains('█'));

    [Fact]
    public void All_of_a_film_is_in_the_window_while_it_moves()
    {
        // 30 rows, but nobody can go up to the first ones while it moves.
        Picture Lamp() => Picture.From(new GifWriter(60, 60, Red, Green).Loop().Add((_, _) => 0).Add((_, _) => 1).Write());
        foreach ((UiComponent shown, int film, int all) in new (UiComponent, int, int)[]
        {
            (Lamp(), 11, 11),
            (Lamp().MaxHeight(5), 5, 5),
            (Lamp().Width(10), 5, 5),
            (Lamp().Cover(50, 25), 11, 11),
            (new Stack("Leeds", Lamp(), "by night"), 9, 11),
            (new Stack(Lamp().Width(20), "One", "Two", "Three"), 8, 11), // alone it would have 10 rows, and that is not too high
            (Lamp().InPane("Leeds"), 9, 11),
            (new Stack(Lamp(), Lamp()), 10, 10), // five rows for each
            (new Columns(new Stack(Lamp(), "One", "Two", "Three", "Four"), new Stack(Lamp(), "One", "Two", "Three", "Four")), 7, 11),
        })
        {
            var screen = new MemoryScreen(80, 12);
            screen.Run(() => UI.Live(shown, () =>
            {
                for (int i = 0; i < 5; i++)
                {
                    screen.Wait(0.1);
                    Assert.DoesNotContain("more row", screen.Text);
                    Assert.Equal((film, all), (RowsOfFilm(screen), screen.Text.Split('\n').Length));
                }
            }));
            Assert.Equal((film, all), (RowsOfFilm(screen), screen.Text.Split('\n').Length)); // what stays has the same size
        }

        // Printed it has its full size. When the others alone are too high, it does not help to make it smaller.
        Assert.Equal((60, 30), Lamp().Measure(80));
        var low = new MemoryScreen(80, 12);
        low.Run(() => UI.Live(new Stack([Lamp(), .. Enumerable.Range(1, 20).Select(i => (UiComponent)$"Line {i}")]), () =>
        {
            for (int i = 0; i < 3; i++)
            {
                low.Wait(0.1);
                Assert.EndsWith("█\n… 21 more rows", low.Text);
            }
        }));
    }

    [Fact]
    public void A_film_follows_the_window_and_the_rows_below_it()
    {
        Picture lamp = Picture.From(new GifWriter(60, 60, Red, Green).Loop().Add((_, _) => 0).Add((_, _) => 1).Write());
        var screen = new MemoryScreen(80, 24);
        screen.Run(() => UI.Live(live =>
        {
            int Rows(UiComponent shown)
            {
                live.Show(shown);
                screen.Wait(0.3);
                return RowsOfFilm(screen);
            }

            Assert.Equal(22, Rows(new Stack(lamp, "Leeds")));
            Assert.Equal(20, Rows(new Stack(lamp, "Leeds", "by", "night")));
            Assert.Equal(23, Rows(lamp));
            Assert.Equal(20, Rows(new Stack(lamp, "Leeds").InPane("Film")));
            Assert.Equal(21, Rows(lamp.InPane("Film")));
            screen.Resize(80, 10);
            Assert.Equal(8, Rows(new Stack(lamp, "Leeds")));
            screen.Resize(6, 10);
            Assert.Equal(3, Rows(new Stack(lamp, "Leeds")));
            screen.Resize(80, 40);
            Assert.Equal(30, Rows(new Stack(lamp, "Leeds")));
        }));
    }

    [Fact]
    public void A_large_film_goes_on_when_the_computer_is_too_slow_for_it()
    {
        // 40 pictures of a million pixels, one in 50 ms. For 1.5 seconds nobody draws them, as on a busy computer.
        byte[] two = new GifWriter(1000, 1000, Red, Green).Loop().Add((_, _) => 0, pause: 5).Add((_, _) => 1, pause: 5).Write();
        int start = two.AsSpan().IndexOf((ReadOnlySpan<byte>)[0x21, 0xF9]);
        Picture film = Picture.From([.. two[..start], .. Enumerable.Repeat(two[start..^1], 20).SelectMany(part => part), 0x3B]);
        var screen = new MemoryScreen(30, 20);
        screen.Run(() => UI.Live(live =>
        {
            live.Show(film);
            screen.Wait(0.1);
            Assert.InRange(film.Unpacked, 1, 3);
            live.Show("Busy");
            screen.Wait(1.5);
            live.Show(film);
            screen.Wait(0.05);
            Assert.InRange(film.Unpacked, 4, 9); // all of the 30 that it has missed would take too long, and then there are even more
            int before = film.Unpacked;
            screen.Wait(0.1);
            Assert.InRange(film.Unpacked, before + 1, before + 3);

            // One round is enough, then all of them are kept.
            screen.Wait(2);
            Assert.Equal(39, film.Unpacked);
            for (int i = 0; i < 45; i++)
            {
                screen.Wait(0.05);
                Assert.Equal(39, film.Unpacked);
            }
        }));
    }

    // ------------------------------------------------------------------ broken files

    private static void Fails(string message, byte[] file) => Assert.Contains(message, Assert.Throws<InvalidDataException>(() => Picture.From(file)).Message);

    [Fact]
    public void Broken_files_say_what_is_wrong()
    {
        byte[] good = new GifWriter(8, 8, Red, Green, Blue, White).Add((x, y) => (x + y) % 4).Write();
        Fails("The GIF file is broken: it ends too early.", good[..10]);
        Fails("there is no picture in it", [.. good[..25], 0x3B]);
        Fails("it has an unknown part", [.. good[..25], 0x55]);
        Fails("the colors are missing", new GifWriter(2, 2).Add((_, _) => 0).Write());
        byte[] flat = new GifWriter(2, 2, Red).Add((_, _) => 0).Write();
        flat[Array.LastIndexOf(flat, (byte)0x2C) + 5] = 0;
        Fails("its size is 0 × 2", flat);
    }

    private static byte[][] Samples()
    {
        var random = new Random(9);
        return
        [
            new GifWriter(30, 20, Red, Green, Blue, White).Add((x, y) => random.Next(4)).Write(),
            new GifWriter(30, 20, Red, Green, Blue, White).Add((x, y) => (x * y) % 4, interlaced: true, empty: 2).Write(),
            Lamps().Write(),
            new GifWriter(30, 20, Red, Green, Blue, White).Loop().Add((x, y) => (x + y) / 5 % 4).Add((x, y) => x % 4, x: 3, y: 4, wide: 20, high: 9, remove: 3).Add((x, y) => y % 4, x: 9, wide: 5, remove: 2).Add((_, _) => 1, wide: 3, high: 3).Write(),
        ];
    }

    [Fact]
    public void A_file_that_was_cut_off_is_broken()
    {
        foreach (byte[] file in Samples())
        {
            int whole = 0;
            for (int length = 4; length < file.Length - 1; length++)
            {
                try
                {
                    Picture.From(file[..length]);
                    whole++; // behind one of its pictures, or behind the pause of the next one
                }
                catch (InvalidDataException e)
                {
                    Assert.Contains("broken", e.Message);
                }
            }

            Assert.InRange(whole, 0, 2 * (PixelData.Read(file).Movie?.Count ?? 1));
        }
    }

    [Fact]
    public void A_damaged_file_never_hangs_and_never_takes_a_lot_of_memory()
    {
        var random = new Random(11);
        byte[][] samples = Samples();
        (int broken, long most) = (0, 0);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 3000; i++)
        {
            byte[] file = [.. samples[i % samples.Length]];
            for (int k = 0; k < 1 + i % 3; k++) file[random.Next(4, file.Length)] = (byte)random.Next(256);
            long before = GC.GetAllocatedBytesForCurrentThread();
            try
            {
                PixelData data = PixelData.Read(file);
                // All pictures can be shown, a damaged one as far as it goes.
                for (int k = 0; k < (data.Movie?.Count ?? 0) * 2; k++) data.Movie!.Show(k % data.Movie.Count);
            }
            catch (InvalidDataException)
            {
                broken++;
            }

            most = Math.Max(most, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.InRange(broken, 300, 2900);
        Assert.InRange(most, 0, 30_000_000);
        Assert.InRange(clock.Elapsed.TotalSeconds, 0, 30);
    }

    [Fact]
    public void A_small_file_does_not_get_a_lot_of_memory()
    {
        // The whole, one picture, and 10,000 pictures that all say they are 10,000 × 10,000.
        byte[] one = new GifWriter(4, 4, Red, Green).Add((_, _) => 1).Write();
        int size = Array.LastIndexOf(one, (byte)0x2C) + 5;
        static byte[] Large(byte[] file, int at)
        {
            byte[] large = [.. file];
            BinaryPrimitives.WriteUInt16LittleEndian(large.AsSpan(at), 10_000);
            BinaryPrimitives.WriteUInt16LittleEndian(large.AsSpan(at + 2), 10_000);
            return large;
        }

        byte[] picture = Large(one, size)[(size - 13)..^1]; // with its pause
        byte[][] files = [Large(one, 6), Large(one, size), [.. Large(one, 6)[..(size - 13)], .. Enumerable.Repeat(picture, 10_000).SelectMany(part => part), 0x3B]];
        foreach (byte[] file in files)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            Fails("some of the pixels are missing", file);
            Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1_000_000);
        }

        Fails("too large", [.. "GIF89a"u8, 0xFF, 0xFF, 0xFF, 0xFF, 0x80, 0, 0, .. one[13..]]);
    }
}
