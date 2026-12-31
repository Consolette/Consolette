using System.Text;
using System.Text.RegularExpressions;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>Real pixels in a window. Each picture is compared with the same window without them: somebody has to see the same in every cell.</summary>
public sealed class WindowPictureTests : IDisposable
{
    private readonly Variables _variables = new();

    public WindowPictureTests() => Forget();

    public void Dispose()
    {
        Forget();
        _variables.Dispose();
    }

    private static void Forget()
    {
        TerminalQuestion.Test = null;
        PictureSheet.Forget();
        PictureSheet.TestCell = null;
        UI.Pictures = PictureMode.Auto;
    }

    /// <summary>A picture whose cells all have other colors than the ones beside them, so it is easy to see when one of them is in the wrong place.</summary>
    private sealed class Tiles(int columns, int rows, int seed) : UiComponent
    {
        private PictureMark? _mark;

        public string? Text { get; init; }

        /// <summary>The text has a background of its own.</summary>
        public bool IsBadge { get; init; }

        /// <summary>Every so many cells one is transparent. 0: none.</summary>
        public int Holes { get; init; }

        /// <summary>Every so many cells only the pixels can show, as the corner of a cell that a thin line goes through. 0: none.</summary>
        public int Faint { get; init; }

        /// <summary>The program makes the picture anew each time.</summary>
        public bool IsNew { get; init; }

        // Sixels say a color in percent, so these ones are exact in every terminal.
        public UiColor At(int column, int row)
        {
            if (Text is { } text && text[0] > 0x2E80 && row == rows / 2 && column is 2 or 4) column--; // a wide character with blocks has one color behind it
            int number = (seed * 31 + column * 7 + row * 43) % 216;
            return Holes > 0 && (column + row * 3 + seed) % Holes == 0 ? UiColor.None : UiColor.Rgb((byte)(number / 36 * 51), (byte)(number / 6 % 6 * 51), (byte)(number % 6 * 51));
        }

        private ScreenBuffer Drawn()
        {
            var blocks = ScreenBuffer.Create(columns, rows);
            for (int i = 0; i < columns * rows; i++)
            {
                if (Faint > 0 && i % Faint == 0) continue;
                if (At(i % columns, i / columns) is { Kind: not ColorKind.None } color) blocks.WriteCell(i % columns, i / columns, '█', color);
            }

            ScreenBuffer? texts = Text is null ? null : ScreenBuffer.Create(columns, rows);
            int at = 1;
            foreach (Rune sign in (Text ?? string.Empty).EnumerateRunes())
            {
                int wide = sign.Value > 0x2E80 ? 2 : 1;
                if (at + wide > columns) break;
                UiStyle style = UiStyle.Plain.Color(UiColor.Rgb(1, 2, 3));
                if (IsBadge) style = style.On(UiColor.Rgb(4, 5, 6));
                for (int half = 0; half < wide; half++, at++)
                {
                    texts!.WriteCell(at, rows / 2, half == 0 ? sign : default, style, isContinuation: half > 0);
                    blocks.WriteCell(at, rows / 2, half == 0 ? sign : default, IsBadge ? style : style.On(At(at, rows / 2)), isContinuation: half > 0);
                }
            }

            if (!WindowPictures.IsPossible) return blocks;
            var print = new PicturePrint();
            foreach (int number in (int[])[columns, rows, seed, Holes, Faint]) print.Add((ulong)number);
            if (_mark is null || IsNew) _mark = new PictureMark(blocks, texts, print.Value, Pixels);
            return _mark.Marked;
        }

        private byte[] Pixels(int width, int height)
        {
            var pixels = new byte[width * height * 4];
            for (int i = 0; i < width * height; i++)
            {
                if (At((int)((i % width + 0.5) * columns / width), (int)((i / width + 0.5) * rows / height)) is not { Kind: not ColorKind.None } color) continue;
                (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2]) = color.ToRgb();
                pixels[i * 4 + 3] = 255;
            }

            return pixels;
        }

        public override (int Width, int Height) Measure(int availableWidth) => (Math.Min(columns, availableWidth), rows);

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height) => Copy(Drawn(), 0, 0, buffer, x, y, Math.Min(columns, width), Math.Min(rows, height));

        // Like the real ones it is never wider than its place, so nobody has to shorten its rows.
        internal override List<List<TextSegment>> RowsFor(int width)
        {
            var part = ScreenBuffer.Create(Math.Min(columns, width), rows);
            Copy(Drawn(), 0, 0, part, 0, 0, part.Width, rows);
            return Whole(part);
        }
    }

    /// <summary>A part of another component, as in an area that is scrolled.</summary>
    private sealed class Moved(UiComponent child, int left, int top, int columns, int rows) : UiComponent
    {
        public override (int Width, int Height) Measure(int availableWidth) => (Math.Min(columns, availableWidth), rows);

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        {
            (width, height) = (Math.Min(columns, width), Math.Min(rows, height));
            var all = ScreenBuffer.Create(width + left, height + top);
            child.RenderComponent(all, 0, 0, all.Width, all.Height);
            return Copy(all, left, top, buffer, x, y, width, height);
        }

        internal override List<List<TextSegment>> RowsFor(int width)
        {
            var part = ScreenBuffer.Create(Math.Min(columns, width), rows);
            RenderComponent(part, 0, 0, part.Width, part.Height);
            return Whole(part);
        }
    }

    /// <summary>A part of a program that gives other colors to what stands in it.</summary>
    private sealed class Red(UiComponent child) : UiComponent
    {
        public override (int Width, int Height) Measure(int availableWidth) => child.Measure(availableWidth);

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        {
            int rows = child.RenderComponent(buffer, x, y, width, height);
            for (int i = 0; i < width * rows; i++)
            {
                (int column, int row) = (x + i % width, y + i / width);
                if (buffer.ReadCell(column, row) is { Rune.Value: not (0 or ' ') } cell) buffer.SetStyle(column, row, cell.Style.Color(UiColor.Rgb(255, 0, 0)));
            }

            return rows;
        }
    }

    /// <summary>All pictures keep their width, also when they are transparent on the right.</summary>
    private static List<List<TextSegment>> Whole(ScreenBuffer drawn)
    {
        List<List<TextSegment>> all = RowKit.FromBuffer(drawn);
        if (all[^1].Columns() < drawn.Width) all[^1].Pad(drawn.Width);
        return all;
    }

    private static int Copy(ScreenBuffer from, int left, int top, ScreenBuffer to, int x, int y, int width, int height)
    {
        for (int row = 0; row < height; row++)
        {
            for (int column = 0; column < width; column++)
            {
                Cell cell = from.ReadCell(left + column, top + row);
                // Half of a wide character is blank.
                bool isHalf = (cell.IsContinuation && column == 0) || (column == width - 1 && left + column + 1 < from.Width && from.ReadCell(left + column + 1, top + row).IsContinuation);
                if (!cell.IsEmpty) to.WriteCell(x + column, y + row, isHalf ? new Rune(' ') : cell.Rune, cell.Style, cell.IsContinuation && !isHalf);
            }
        }

        return height;
    }

    /// <summary>The answer of a terminal whose characters have this size. It can say only whole numbers.</summary>
    private static string Answer(PictureMode mode, double wide, double high) => $"{(mode == PictureMode.Kitty ? "\e_Gi=31;OK\e\\" : "")}\e[6;{high:0};{wide:0}t\e[?62;{(mode == PictureMode.Blocks ? 22 : 4)}c";

    /// <summary>A window with its terminal.</summary>
    private sealed class Watched
    {
        private int _read;

        public Watched(int width, int height, PictureMode mode, (double Width, double Height) cell, bool loses = false)
        {
            Memory = new MemoryScreen(width, height) { TakesPixels = mode != PictureMode.Blocks };
            Terminal = new PixelTerminal(width, height, cell, loses);
            PictureSheet.Forget();
            PictureSheet.TestCell = cell.Width == Math.Floor(cell.Width) ? null : cell;
            TerminalQuestion.Test = _ => Encoding.ASCII.GetBytes(Answer(mode, cell.Width, cell.Height));
        }

        public MemoryScreen Memory { get; }

        public PixelTerminal Terminal { get; }

        /// <summary>The number of characters that were written since the last look.</summary>
        public int Look()
        {
            string codes = Memory.Codes[_read..];
            _read += codes.Length;
            Terminal.Read(codes);
            return codes.Length;
        }

        /// <summary>The program works for some time and draws nothing. The clock gives the pictures their pixels.</summary>
        public int Rest(double seconds = 1)
        {
            Memory.Wait(seconds);
            return Look();
        }

        public void Resize(int width, int height)
        {
            Look();
            if (Memory.Size == (width, height)) return; // then a terminal does nothing
            Memory.Resize(width, height);
            Terminal.Resize(width, height);
        }

        public PixelTerminal.Look this[int column, int row] => Terminal[column, row];

        public PixelTerminal.Look[] Looks() => [.. Enumerable.Range(0, Terminal.Width * Terminal.Height).Select(i => Terminal[i % Terminal.Width, i / Terminal.Width])];
    }

    private static UiComponent Part(Random random, int depth)
    {
        switch (random.Next(depth > 0 ? 9 : 4))
        {
            case 0 or 1 or 2:
                bool isBadge = random.Next(2) == 0;
                return new Tiles(random.Next(1, 16), random.Next(1, 7), random.Next(1000))
                {
                    Text = random.Next(3) > 0 ? null : isBadge ? "Ann-in-York" : random.Next(3) == 0 ? "東京-in-York" : "Ann in York",
                    IsBadge = isBadge,
                    Holes = random.Next(3) == 0 ? random.Next(2, 9) : 0,
                    IsNew = random.Next(2) == 0,
                };
            case 3: return (string[])["London", "Ann and Evan\nlive in Leeds", "", "東京 and York"] is var texts ? texts[random.Next(4)] : "";
            case 4 or 5: return new Stack(Part(random, depth - 1), Part(random, depth - 1));
            case 6: return new Columns(Part(random, depth - 1), Part(random, depth - 1));
            case 7: return new Pane(Part(random, depth - 1));
            default: return new Moved(Part(random, depth - 1), random.Next(4), random.Next(3), random.Next(4, 24), random.Next(1, 8));
        }
    }

    /// <summary>True when both look the same to a person. Sixels say a color in percent, so it can be off by a little.</summary>
    private static bool IsSame(PixelTerminal.Look one, PixelTerminal.Look other, PictureMode mode) =>
        one == other || (mode == PictureMode.Sixel && one.Sign == other.Sign && IsNear(one.Front, other.Front) && IsNear(one.Back, other.Back));

    private static bool IsNear(int one, int other)
    {
        if (one == other) return true;
        if (one is < 0 or > 0xFFFFFF || other is < 0 or > 0xFFFFFF) return false;
        for (int shift = 0; shift <= 16; shift += 8)
        {
            if (Math.Abs((one >> shift & 255) - (other >> shift & 255)) > 2) return false;
        }

        return true;
    }

    private static int Number(UiColor color) => color.ToRgb() is var (r, g, b) ? r << 16 | g << 8 | b : 0;

    /// <summary>How a color looks on a page behind a question.</summary>
    private static UiColor Quiet(UiColor color, UiColor paper = default)
    {
        var page = ScreenBuffer.Create(3, 1);
        for (int column = 0; column < 3; column++) page.WriteCell(column, 0, ' ', UiStyle.Plain.On(paper));
        page.WriteCell(1, 0, '█', UiStyle.Plain.Color(color).On(paper));
        Layers.Put(page, ((UiComponent)"?").RowsFor(1), Spot.Left, OverlayStyles.Focus, UI.Theme);
        return page.ReadCell(1, 0).Style.Foreground;
    }

    private static readonly OverlayStyle[] Styles = [OverlayStyles.Soft, OverlayStyles.Focus, OverlayStyles.Solid, OverlayStyles.Dotted, OverlayStyles.Glow, OverlayStyles.Space, OverlayStyles.Veil];

    private static readonly UiColor Paint = UiColor.Rgb(7, 8, 9); // of a page that has one

    /// <summary>What a program does, always the same for a number. Each look is what somebody sees after one step.</summary>
    private static List<(string Step, int Width, PixelTerminal.Look[] Looks, string Text, int Pixels)> Play(int seed, PictureMode mode, (double Width, double Height) cell, bool loses, out Watched seen)
    {
        var random = new Random(seed);
        var watched = seen = new Watched(random.Next(6, 50), random.Next(3, 16), mode, cell, loses);
        var looks = new List<(string, int, PixelTerminal.Look[], string, int)>();
        watched.Memory.Run(() => UI.FullScreen(screen =>
        {
            UiComponent content = Part(random, 3);
            (int left, int top) = (0, 0);
            UiScreen.Layer? layer = null;
            screen.Show(Page);
            Note("begin");
            for (int steps = random.Next(3, 9); steps > 0; steps--)
            {
                switch (random.Next(9))
                {
                    case 0:
                        content = Part(random, 3);
                        (left, top) = (0, 0);
                        Draw("other content");
                        break;
                    case 1 or 2 or 3:
                        (left, top) = (Math.Max(0, left + random.Next(-1, 2)), Math.Max(0, top + random.Next(-2, 3)));
                        Draw($"scrolled to {left}, {top}");
                        break;
                    case 4 when layer is null:
                        UiComponent question = new Pane(Part(random, 1));
                        layer = new UiScreen.Layer(new LayerPlace(Styles[random.Next(Styles.Length)], (Spot)random.Next(6))) { Rows = screen.OnTop(() => question.RowsFor(Math.Max(1, watched.Memory.Size.Width / 2))) };
                        screen.Lay(layer);
                        Note($"a dialog, {layer.Place}");
                        break;
                    case 4:
                        screen.Lift(layer);
                        layer = null;
                        Note("no dialog");
                        break;
                    case 5:
                        screen.Toast("Saved");
                        Note("a message");
                        break;
                    case 6:
                        watched.Resize(random.Next(6, 50), random.Next(3, 16));
                        Draw($"{watched.Memory.Size}");
                        break;
                    case 7:
                        watched.Memory.Wait(random.Next(1, 30) / 20.0);
                        Note("later");
                        break;
                    default:
                        Draw("the same");
                        break;
                }
            }

            watched.Memory.Wait(5);
            Note("at rest");

            UiComponent Page()
            {
                (int width, int height) = watched.Memory.Size;
                var part = new Moved(content, left, top, width, height);
                return seed % 3 == 0 ? new Place(part).Height(height).Fill(Paint) : part;
            }

            void Draw(string step)
            {
                screen.Show(Page);
                Note(step);
            }

            void Note(string step)
            {
                watched.Look();
                looks.Add((step, watched.Terminal.Width, watched.Looks(), watched.Terminal.Text, watched.Terminal.Cells));
            }
        }));
        return looks;
    }

    [Theory]
    [InlineData(PictureMode.Kitty, 2, 3, false)]
    [InlineData(PictureMode.Kitty, 2, 3, true)]
    [InlineData(PictureMode.Sixel, 3, 6, false)]
    [InlineData(PictureMode.Sixel, 3, 6, true)]
    [InlineData(PictureMode.Sixel, 2, 7, false)]
    [InlineData(PictureMode.Sixel, 2, 7, true)]
    [InlineData(PictureMode.Sixel, 1, 10, true)]
    [InlineData(PictureMode.Sixel, 6.4, 12.3, false)] // an editor
    public void Everybody_sees_the_same_in_every_cell_of_any_window(PictureMode mode, double wide, double high, bool loses)
    {
        int tries = int.TryParse(Environment.GetEnvironmentVariable("CONSOLETTE_TRIES"), out int wanted) ? wanted : 150, shown = 0, colored = 0;
        UiColor[] tiles = [.. Enumerable.Range(0, 216).Select(number => new Tiles(216, 1, 0).At(number * 31 % 216, 0))];
        HashSet<int> colors = [.. tiles.Concat(tiles.Select(color => Quiet(color))).Concat(tiles.Select(color => Quiet(color, Paint))).Select(Number)];
        for (int seed = 0; seed < tries; seed++)
        {
            var expected = Play(seed, PictureMode.Blocks, (wide, high), false, out _);
            var found = Play(seed, mode, (wide, high), loses, out Watched watched);
            Assert.Equal(expected.Count, found.Count);
            for (int step = 0; step < expected.Count; step++)
            {
                int wrong = Enumerable.Range(0, expected[step].Looks.Length).FirstOrDefault(i => !IsSame(expected[step].Looks[i], found[step].Looks[i], mode), -1);
                if (wrong < 0) continue;
                int width = expected[step].Width;
                Assert.Fail($"Window {seed}, after {string.Join(" > ", expected.Take(step + 1).Select(one => one.Step))}: the cell {wrong % width}, {wrong / width} is {found[step].Looks[wrong]} and not {expected[step].Looks[wrong]}.\n{found[step].Text}\n--- blocks:\n{expected[step].Text}");
            }

            shown += found[^1].Pixels;
            int seen = expected[^1].Looks.Length - (mode == PictureMode.Sixel ? expected[^1].Width : 0); // pixels in the last row would move the window up
            int all = expected[^1].Looks.Take(seen).Count(look => look.Sign == " " && colors.Contains(look.Back));
            if (mode == PictureMode.Sixel) all -= Regex.Count(expected[^1].Text, "(?<=n)█|█(?=[iY])"); // the blanks in "Ann in York": a text cannot stand on sixels
            colored += all;
        }

        Assert.True(shown > colored * 0.999, $"{shown} of {colored} cells have pixels.");
    }

    // ------------------------------------------------------------------ one thing after the other

    private static Watched Window(PictureMode mode, Action<UiScreen, Watched> work, (double Width, double Height)? cell = null, bool ends = true, bool loses = false)
    {
        var watched = new Watched(60, 20, mode, cell ?? (mode == PictureMode.Kitty ? (2, 3) : (3, 6)), loses);
        watched.Memory.Run(() => UI.FullScreen(screen => work(screen, watched)));
        if (ends) watched.Look();
        return watched;
    }

    [Fact]
    public void A_picture_that_is_scrolled_needs_a_few_bytes_where_the_terminal_keeps_it() => Window(PictureMode.Kitty, (screen, watched) =>
    {
        var photo = new Tiles(50, 60, 1);
        int top = 0;
        screen.Show(() => new Moved(photo, 0, top, 60, 20));
        watched.Rest();
        Assert.Equal(50 * 20, watched.Terminal.Cells);
        foreach (int next in (int[])[1, 2, 3, 13, 12, 40, 0])
        {
            top = next;
            screen.Show(() => new Moved(photo, 0, top, 60, 20));
            Assert.InRange(watched.Look(), 1, 200);
            Assert.Equal(50 * 20, watched.Terminal.Cells);
        }

        Assert.Equal(1, watched.Terminal.Sent);
    });

    /// <summary>In some terminals a character takes the pixels of its cell away, so this part is shown once more. But nobody has to send the picture again.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Another_text_on_a_picture_needs_a_few_bytes(bool loses) => Window(PictureMode.Kitty, (screen, watched) =>
    {
        screen.Show(new Tiles(50, 15, 1));
        watched.Rest();
        foreach (string text in (string[])["Ann", "Eve", "Evan", "Ann in York"])
        {
            screen.Show(new Tiles(50, 15, 1) { Text = text });
            Assert.InRange(watched.Look(), 1, 900);
            Assert.StartsWith("▒" + text.Replace(' ', '▒') + "▒", watched.Terminal.Text.Split('\n')[7]);
            Assert.Equal((50 * 15, 1), (watched.Terminal.Cells, watched.Terminal.Sent));
        }
    }, loses: loses);

    [Theory]
    [InlineData(PictureMode.Kitty)]
    [InlineData(PictureMode.Sixel)]
    public void A_dialog_hides_only_what_is_below_it(PictureMode mode) => Window(mode, (screen, watched) =>
    {
        screen.Show(new Tiles(60, 18, 1));
        watched.Rest();
        Assert.Equal(60 * 18, watched.Terminal.Cells);
        var layer = new UiScreen.Layer(new LayerPlace(OverlayStyles.Solid with { Shadow = ShadowKind.None }, Spot.Center)) { Rows = new Pane("Remove it?").RowsFor(20) };
        screen.Lay(layer);
        watched.Look();
        int hidden = 60 * 18 - watched.Terminal.Cells;
        Assert.InRange(hidden, 3 * 14, 5 * 24);
        Assert.Contains("Remove it?", watched.Terminal.Text);
        screen.Lift(layer);
        watched.Look();
        Assert.Equal(60 * 18, watched.Terminal.Cells);
        if (mode == PictureMode.Kitty) Assert.Equal(1, watched.Terminal.Sent);
    });

    [Theory]
    [InlineData(PictureMode.Kitty)]
    [InlineData(PictureMode.Sixel)]
    public void A_dialog_can_have_a_picture_too(PictureMode mode) => Window(mode, (screen, watched) =>
    {
        screen.Show("London");
        screen.Lay(new UiScreen.Layer(new LayerPlace(OverlayStyles.Solid, Spot.Center)) { Rows = screen.OnTop(() => new Stack("Remove it?", new Tiles(10, 4, 1)).RowsFor(20)) });
        watched.Rest();
        Assert.Equal(40, watched.Terminal.Cells);
    });

    /// <summary>Behind a question a picture gets as quiet as the rest of the page, and it stays sharp. Nothing of the bright one is left, also where only pixels are.</summary>
    [Theory]
    [InlineData(PictureMode.Kitty)]
    [InlineData(PictureMode.Sixel)]
    public void A_picture_behind_a_question_gets_quiet(PictureMode mode) => Window(mode, (screen, watched) =>
    {
        var tiles = new Tiles(30, 8, 1) { Faint = 3, Holes = 7, IsNew = true };
        screen.Show(() => new Stack(tiles, "Leeds"));
        watched.Rest();
        PixelTerminal.Look[] before = watched.Looks();
        var question = new UiScreen.Layer(new LayerPlace(OverlayStyles.Focus, Spot.Bottom)) { Rows = new Pane("Remove it?").RowsFor(20) };
        for (int times = 0; times < 3; times++)
        {
            Check(color => color);
            screen.Lay(question);
            watched.Look();
            Check(color => Quiet(color));
            watched.Rest(); // so the change was no movement
            Check(color => Quiet(color));
            screen.Lift(question);
            watched.Look();
            Assert.Equal(before, watched.Looks());
            watched.Rest();
        }

        if (mode == PictureMode.Kitty) Assert.Equal(2, watched.Terminal.Sent); // the bright one and the quiet one, and the terminal keeps both

        void Check(Func<UiColor, UiColor> look)
        {
            for (int row = 0; row < 8; row++)
            {
                for (int column = 0; column < 30; column++)
                {
                    int color = tiles.At(column, row) is { Kind: not ColorKind.None } own ? Number(look(own)) : PixelTerminal.None;
                    Assert.True(IsSame(new PixelTerminal.Look(" ", PixelTerminal.None, color), watched[column, row], mode), $"{column}, {row}: {watched[column, row]} and not #{color:x6}");
                }
            }
        }
    });

    [Theory]
    [InlineData(PictureMode.Kitty)]
    [InlineData(PictureMode.Sixel)]
    public void A_picture_whose_colors_were_changed_has_blocks(PictureMode mode) => Window(mode, (screen, watched) =>
    {
        var tiles = new Tiles(20, 6, 1) { Faint = 3 };
        screen.Show(tiles);
        watched.Rest();
        Assert.Equal(120, watched.Terminal.Cells);
        screen.Show(new Red(tiles));
        watched.Rest();
        Assert.Equal(0, watched.Terminal.Cells);
        Assert.Equal(new PixelTerminal.Look(" ", PixelTerminal.None, 0xFF0000), watched[1, 0]);
        Assert.Equal(new PixelTerminal.Look(" ", PixelTerminal.None, PixelTerminal.None), watched[0, 0]);
        screen.Show(tiles);
        watched.Rest();
        Assert.Equal(120, watched.Terminal.Cells);
    });

    /// <summary>The program works and waits for nothing, so the clock looks after the pictures. It does not ask the program for a page.</summary>
    [Theory]
    [InlineData(PictureMode.Kitty)]
    [InlineData(PictureMode.Sixel)]
    public void What_changes_all_the_time_has_blocks_until_it_rests(PictureMode mode) => Window(mode, (screen, watched) =>
    {
        int asked = 0;
        screen.Show(new Tiles(2, 1, 1));
        watched.Rest(); // the terminal has answered
        for (int i = 0; i < 20; i++)
        {
            int number = i;
            screen.Show(() =>
            {
                asked++;
                return new Tiles(20, 5, number);
            });
            watched.Look();
            Assert.Equal(i == 0 ? 100 : 0, watched.Terminal.Cells); // after a long rest one change is not a movement
            watched.Rest(0.05);
        }

        int before = asked;
        watched.Rest();
        Assert.Equal((100, before), (watched.Terminal.Cells, asked));
        if (mode == PictureMode.Kitty) Assert.Equal(3, watched.Terminal.Sent);
    });

    /// <summary>These have 1.7 million pixels. Nobody waits for them: the page comes with blocks, and the clock makes the rest.</summary>
    [Fact]
    public void Many_pixels_come_a_moment_after_the_page() => Window(PictureMode.Kitty, (screen, watched) =>
    {
        screen.Show(new Tiles(2, 1, 1));
        watched.Rest(); // the terminal has answered
        screen.Show(new Stack([.. Enumerable.Range(0, 6).Select(i => new Tiles(60, 3, i))]));
        watched.Look();
        Assert.Equal(3 * 180, watched.Terminal.Cells);
        Assert.Equal(new string('█', 60), watched.Terminal.Text.Split('\n')[17]);
        watched.Rest(0.05);
        Assert.Equal(6 * 180, watched.Terminal.Cells);
        Assert.Equal(new string('▒', 60), watched.Terminal.Text.Split('\n')[17]);
    }, (20, 80));

    [Theory]
    [InlineData(PictureMode.Kitty)]
    [InlineData(PictureMode.Sixel)]
    public void Another_program_finds_no_pixels_of_the_window(PictureMode mode)
    {
        Watched done = Window(mode, (screen, watched) =>
        {
            screen.Show(new Tiles(20, 5, 1));
            watched.Rest();
            Assert.Equal(100, watched.Terminal.Cells);
            using (UI.Pause())
            {
                watched.Look();
                Assert.Equal((0, 0), (watched.Terminal.Cells, watched.Terminal.Kept));
            }

            watched.Rest();
            Assert.Equal(100, watched.Terminal.Cells);
            UI.FullScreen(inner =>
            {
                inner.Show(new Tiles(10, 5, 2));
                watched.Rest();
                Assert.Equal((50, mode == PictureMode.Kitty ? 1 : 0), (watched.Terminal.Cells, watched.Terminal.Kept));
            });
            watched.Rest();
            Assert.Equal(100, watched.Terminal.Cells);
        });
        Assert.Equal((0, 0), (done.Terminal.Cells, done.Terminal.Kept));
    }

    [Fact]
    public void The_program_can_choose_another_way_at_any_time() => Window(PictureMode.Kitty, (screen, watched) =>
    {
        foreach ((PictureMode way, int cells) in ((PictureMode, int)[])[(PictureMode.Auto, 100), (PictureMode.Blocks, 0), (PictureMode.Kitty, 100), (PictureMode.Blocks, 0), (PictureMode.Auto, 100)])
        {
            UI.Pictures = way;
            screen.Show(new Tiles(20, 5, 1));
            watched.Rest();
            Assert.Equal(cells, watched.Terminal.Cells);
            Assert.InRange(watched.Terminal.Kept, 0, 1); // the terminal can keep it: perhaps it comes back
        }
    });

    /// <summary>A window takes parts of a picture away and shows them again. Who loses the whole picture then gets it in another way.</summary>
    [Theory]
    [InlineData(4, true)]
    [InlineData(22, false)]
    public void A_terminal_that_forgets_pictures_gets_no_kitty_codes(int knows, bool isReal)
    {
        string question = "";
        var watched = new Watched(60, 20, PictureMode.Sixel, (3, 6));
        TerminalQuestion.Test = asked => Encoding.ASCII.GetBytes($"\e_Gi=31;OK\e\\{Regex.Match(question = asked, @"\x1b_Gi=\d+(?=,a=t)")};ENOENT:image not found\e\\\e[6;6;3t\e[?62;{knows}c");
        watched.Memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show(new Tiles(20, 5, 1));
            watched.Rest();
            Assert.Equal(isReal ? 100 : 0, watched.Terminal.Cells);
        }));
        Assert.DoesNotContain("\e_G", watched.Memory.Codes);

        // The picture of this question: a pixel that nobody sees. It is shown only behind the code that takes a place of it away, because this terminal would
        // draw a pattern where a lost picture stands. Others show it, and nothing of it is left.
        string trial = Regex.Match(question, @"\x1b_Gi=\d+,a=t.*\x1b\\").Value;
        Assert.InRange(trial.IndexOf("a=p", StringComparison.Ordinal), trial.IndexOf("a=d", StringComparison.Ordinal), trial.LastIndexOf("a=d", StringComparison.Ordinal));
        Assert.DoesNotContain("a=T", trial);
        var terminal = new PixelTerminal(60, 20, (3, 6));
        terminal.Read(trial.Replace("q=1", "q=2"));
        Assert.Equal((1, 0, 0), (terminal.Sent, terminal.Cells, terminal.Kept));
        Assert.Equal(PictureMode.Kitty, PictureSheet.Found.Mode); // a printed picture stays where it is
    }

    /// <summary>For a printed picture the terminal was not asked whether it keeps it.</summary>
    [Fact]
    public void A_window_asks_once_more_after_a_printed_picture()
    {
        var questions = new List<string>();
        var watched = new Watched(60, 20, PictureMode.Kitty, (2, 3));
        TerminalQuestion.Test = asked =>
        {
            questions.Add(asked);
            return Encoding.ASCII.GetBytes(Answer(PictureMode.Kitty, 2, 3));
        };
        Assert.Equal(PictureMode.Kitty, PictureSheet.Found.Mode);
        Assert.Null(PictureSheet.InWindow);
        for (int i = 0; i < 2; i++)
        {
            watched.Memory.Run(() => UI.FullScreen(screen =>
            {
                screen.Show(new Tiles(20, 5, 1));
                watched.Rest();
                Assert.Equal(100, watched.Terminal.Cells);
            }));
        }

        Assert.Equal(2, questions.Count);
        Assert.DoesNotContain("a=p", questions[0]);
        Assert.Contains("a=p", questions[1]);
    }

    [Theory]
    [InlineData("TERM", "xterm-kitty", null, true)]
    [InlineData("TERM", "dumb", null, false)]
    [InlineData("TMUX", "/tmp/tmux-0/default,1,0", null, false)]
    [InlineData("SSH_TTY", "/dev/pts/1", null, false)]
    [InlineData("SSH_TTY", "/dev/pts/1", "kitty", true)]
    [InlineData("TERM", "xterm-kitty", "blocks", false)]
    public void Some_places_keep_their_blocks(string name, string value, string? wanted, bool isReal)
    {
        using var more = new Variables(("TERM", "xterm-256color"), (name, value), ("CONSOLETTE_PICTURES", wanted ?? "auto"));
        Window(PictureMode.Kitty, (screen, watched) =>
        {
            screen.Show(new Tiles(20, 5, 1));
            watched.Rest();
            Assert.Equal(isReal ? 100 : 0, watched.Terminal.Cells);
        });
    }

    [Fact]
    public void A_photo_in_a_large_window_is_scrolled_quickly()
    {
        TerminalQuestion.Test = _ => Encoding.ASCII.GetBytes(Answer(PictureMode.Kitty, 10, 20));
        Picture photo = Picture.From(400, 400, (x, y) => UiColor.Rgb((byte)(x / 2), (byte)(y / 2), 90)).Expand();
        var memory = new MemoryScreen(200, 50) { TakesPixels = true };
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show(photo);
            memory.Wait(1);
            Assert.Contains("\e_Ga=p", memory.Codes);
            Speed.AssertFast(600, () =>
            {
                for (int i = 0; i < 50; i++) screen.Show(new Stack($"{i}", photo));
            });
        }));
    }

    /// <summary>What a program really shows. Its pixels are finer than the blocks, but the place, the colors and the texts are the same.</summary>
    [Theory]
    [InlineData(PictureMode.Kitty)]
    [InlineData(PictureMode.Sixel)]
    public void Photos_and_drawings_stand_where_their_blocks_were(PictureMode mode)
    {
        UiColor red = UiColor.Rgb(204, 51, 0), blue = UiColor.Rgb(0, 51, 204), white = UiColor.Rgb(255, 255, 255);
        Picture Photo() => Picture.From(20, 20, (x, y) => x < 10 == y < 10 ? red : blue);
        Picture film = Picture.From(new GifWriter(8, 8, red.ToRgb(), blue.ToRgb()).Loop().Add((x, _) => x < 4 ? 0 : 1, pause: 10).Add((_, _) => 1, pause: 10).Write());
        Canvas canvas = new Canvas(24, 16).Fill(blue).Fill(0, 0, 8, 16, red).Text(2, 2, "東京 Leeds").Text(2, 8, $"<black on white>York</>").Erase(16, 8, 8, 8);
        UiComponent[] all =
        [
            Photo(), film, canvas, Photo().Cover(10, 3), new Pane(Photo()).Title("London"), new Columns(canvas, Photo()), new Stack("Leeds", canvas, "York"),
            new Stack(Photo().On(white), canvas),
        ];
        foreach (UiComponent one in all)
        {
            Watched blocks = Seen(PictureMode.Blocks, one), found = Seen(mode, one);
            for (int i = 0; i < 60 * 20; i++)
            {
                (int column, int row) = (i % 60, i / 60);
                (PixelTerminal.Look wanted, PixelTerminal.Look look) = (blocks.Terminal[column, row], found.Terminal[column, row]);
                string where = $"The cell {column}, {row} is {look} and not {wanted}.\n{found.Terminal.Text}\n--- blocks:\n{blocks.Terminal.Text}";
                if (wanted.Sign is "▀" or "▄" && look.Back == PixelTerminal.Mixed) continue;
                Assert.True(wanted.Sign == look.Sign && wanted.Front == look.Front && (look.Back == PixelTerminal.Mixed || IsNear(wanted.Back, look.Back)), where);
            }

            Assert.True(found.Terminal.Cells > 25, found.Terminal.Text);
        }

        static bool IsNear(int color, int other) => color == other || (color >= 0 && other >= 0 && Enumerable.Range(0, 3).All(i => Math.Abs((color >> i * 8 & 255) - (other >> i * 8 & 255)) < 4));

        static Watched Seen(PictureMode mode, UiComponent component) => Window(mode, (screen, watched) =>
        {
            screen.Show(component);
            watched.Rest();
        }, (6, 12), ends: false);
    }

    /// <summary>Nothing of it is asked, sent or drawn for a program that has no pictures.</summary>
    [Fact]
    public void A_window_without_pictures_writes_the_same_in_every_terminal()
    {
        string blocks = Codes(PictureMode.Blocks);
        Assert.Contains("Leeds", blocks);
        Assert.Equal(blocks, Codes(PictureMode.Kitty));
        Assert.Equal(blocks, Codes(PictureMode.Sixel));

        static string Codes(PictureMode mode)
        {
            TerminalQuestion.Test = _ => throw new InvalidOperationException("Nobody needs an answer.");
            var memory = new MemoryScreen(40, 12) { TakesPixels = mode != PictureMode.Blocks };
            memory.Run(() => UI.FullScreen(screen =>
            {
                screen.Show(new Stack("<b>London</>", new Pane("Ann and Evan\nlive in Leeds").Title("People"), new BarChart().Add("York", 3).Add("Leeds", 5)));
                screen.Toast("Saved");
                memory.Wait(0.5);
                memory.Resize(30, 9);
                screen.Show("London");
                screen.Lay(new UiScreen.Layer(new LayerPlace(OverlayStyles.Focus, Spot.Center)) { Rows = new Pane("Remove it?").RowsFor(20) });
                memory.Wait(5);
            }));
            return memory.Codes;
        }
    }
}
