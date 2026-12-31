using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The pictures of a window in a terminal that knows sixels. It draws the pixels over its characters and forgets them, and what is written later stands on them.
/// So the window remembers in which cells there are pixels: a cell that loses them is written again, and one that has lost them gets them again.
/// </summary>
internal sealed class SixelWindow : PictureWriter
{
    private const int MostImages = 8;

    private static readonly Rune Nowhere = new(0x10FFFD); // stands in no frame, so a cell with it is always written

    private readonly List<Image> _images = []; // the ones that were seen last stand at the end
    private HashSet<Spot> _settled = [];
    private Spot?[] _covered = [], _wanted = []; // which pixels stand in a cell of the window now, and which ones have to

    /// <summary>A picture at a place.</summary>
    private readonly record struct Spot(ulong Print, int Left, int Top);

    /// <summary>The number of a color for every pixel, see <see cref="FewColors"/>.</summary>
    private sealed class Image(PictureMark mark, byte[] numbers, List<(byte R, byte G, byte B)> colors, int width) : PictureImage(mark)
    {
        public List<(byte R, byte G, byte B)> Colors => colors;

        public bool HasHoles { get; } = numbers.AsSpan().Contains(FewColors.None);

        /// <summary>Some pixels of one line.</summary>
        public ReadOnlySpan<byte> Line(int y, int first, int end) => numbers.AsSpan(y * width + first, end - first);
    }

    public override PictureMode Mode => PictureMode.Sixel;

    public override bool CanMove => false;

    public override bool CanBeLast => false;

    public override bool CanBeBelow => false;

    /// <summary>Behind solid pixels the blocks can stay. Should the terminal not draw a picture, they are still there.</summary>
    public override Rune? Below(PicturePlace place) => ImageOf(place.Mark)!.HasHoles ? Blank : null;

    public override (int Width, int Height)? SizeOf(PictureMark mark) =>
        mark.Columns * Cell.Width * mark.Rows * Cell.Height > MostPixels ? null : (Across(mark.Columns), Down(mark.Rows));

    /// <summary>So many pixels have some cells beside each other. It is also the place where the next cell begins.</summary>
    private int Across(int columns) => PictureSheet.PixelsIn(columns, Cell.Width);

    private int Down(int rows) => PictureSheet.PixelsIn(rows, Cell.Height);

    public override bool Knows(PicturePlace place) => _settled.Contains(SpotOf(place)) && Has(place.Mark);

    public override bool Has(PictureMark mark) => ImageOf(mark) is not null;

    private static Spot SpotOf(PicturePlace place) => new(place.Mark.Print, place.Left, place.Top);

    private Image? ImageOf(PictureMark mark) => _images.Find(image => image.Print == mark.Print);

    public override PictureImage Make(PictureMark mark, int width, int height) =>
        new Image(mark, FewColors.Of(mark.Pixels(width, height), width, out List<(byte R, byte G, byte B)> colors), colors, width);

    public override void Learn(PicturePlace place, PictureImage? image)
    {
        _settled.Add(SpotOf(place));
        if (image is Image own) _images.Add(own);
    }

    public override PictureCodes Write(List<PicturePlace> places, ScreenBuffer frame, ScreenBuffer shown, bool all, ColorMode colors)
    {
        int width = frame.Width, cells = width * frame.Height;
        if (all || _covered.Length != cells) _covered = new Spot?[cells];
        _wanted = new Spot?[cells];
        foreach (PicturePlace place in places)
        {
            Image image = ImageOf(place.Mark)!;
            _images.Remove(image);
            _images.Add(image);
            foreach (int cell in place.SeenIn(width))
            {
                if (HasPixels(image, cell % width - place.Left, cell / width - place.Top)) _wanted[cell] = SpotOf(place);
            }
        }

        ScreenBuffer old = shown;
        for (int i = 0; i < cells; i++)
        {
            if (_covered[i] is not { } spot || (spot == _wanted[i] && frame.Cells[i].Equals(shown.Cells[i]))) continue;
            _covered[i] = null; // the cell is written again, and then its pixels are gone
            if (spot == _wanted[i]) continue;
            if (ReferenceEquals(old, shown)) old = Copy(shown);
            Renew(old, frame, i);
        }

        using var after = new MemoryStream();
        var spoiled = new HashSet<int>(); // cells that have to be written again, because some terminals lose what is below a picture, also where it is transparent
        var queue = new Queue<PicturePlace>(places);
        while (queue.TryDequeue(out PicturePlace? place))
        {
            Spot spot = SpotOf(place);
            foreach (CellBox box in PartsOf(place, frame))
            {
                foreach (int cell in spoiled)
                {
                    if (_wanted[cell] != spot) continue;
                    WriteAgain(); // the pixels come on top of it
                    break;
                }

                bool isWhole = Draw(after, place, box, frame);
                foreach (int cell in CellsOf(box, width))
                {
                    if (_wanted[cell] == spot) _covered[cell] = spot;
                    else spoiled.Add(cell);
                }

                if (isWhole) continue;
                foreach (int cell in CellsOf(new CellBox(box.Column, box.Row + box.Down, box.Across, 1), width))
                {
                    spoiled.Add(cell);
                    if (_covered[cell] is not { } other || other != _wanted[cell]) continue;
                    _covered[cell] = null;
                    if (places.Find(one => SpotOf(one) == other) is { } next && !queue.Contains(next)) queue.Enqueue(next);
                }
            }
        }

        WriteAgain();
        _settled = [.. places.ConvertAll(SpotOf)];
        if (_images.Count > MostImages + places.Count) _images.RemoveRange(0, _images.Count - MostImages - places.Count);
        return new PictureCodes(frame, old, [], after.ToArray());

        void WriteAgain()
        {
            if (spoiled.Count == 0) return;
            ScreenBuffer again = Copy(frame);
            foreach (int cell in spoiled) Renew(again, frame, cell);
            var diff = new FrameDiff();
            diff.Compute(again, frame, colors);
            Write(after, "\e[H");
            after.Write(diff.Bytes);
            spoiled.Clear();
        }
    }

    /// <summary>False for a cell where the picture is wholly transparent. It is written like every other one.</summary>
    private bool HasPixels(Image image, int column, int row)
    {
        for (int y = Down(row); y < Down(row + 1); y++)
        {
            if (image.Line(y, Across(column), Across(column + 1)).ContainsAnyExcept(FewColors.None)) return true;
        }

        return false;
    }

    private static IEnumerable<int> CellsOf(CellBox box, int width)
    {
        for (int row = box.Row; row < box.Row + box.Down; row++)
        {
            for (int column = box.Column; column < box.Column + box.Across; column++) yield return row * width + column;
        }
    }

    /// <summary>
    /// Writes the pixels that a picture has in a part of the window. False when its last stripe of six rows reaches into the row below. Behind the last but one
    /// row it is left out: from the last row on the window would move up.
    /// </summary>
    private bool Draw(Stream to, PicturePlace place, CellBox box, ScreenBuffer frame)
    {
        Image image = ImageOf(place.Mark)!;
        int high = Down(box.Down), across = Across(box.Across), rest = high % 6, left = Across(box.Column - place.Left), top = Down(box.Row - place.Top);
        var part = new byte[across * high];
        Array.Fill(part, FewColors.None);
        foreach (int cell in CellsOf(box, frame.Width))
        {
            if (_wanted[cell] != SpotOf(place)) continue;
            (int column, int row) = (cell % frame.Width - place.Left, cell / frame.Width - place.Top);
            (int first, int end) = (Across(column), Math.Min(Across(column + 1), left + across)); // the last cell can have a pixel more than there is room for
            for (int y = Down(row); y < Math.Min(Down(row + 1), top + high); y++) image.Line(y, first, end).CopyTo(part.AsSpan((y - top) * across + first - left));
        }

        bool isLast = box.Row + box.Down == frame.Height - 1;
        Write(to, At(box.Column, box.Row));
        SixelPicture.Write(to, part, image.Colors, across, isLast ? high - rest : high);
        return rest == 0 || isLast;
    }

    /// <summary>
    /// The parts of the window where the pixels of a picture have to be drawn: one around all cells that miss them, or some small ones when another picture stands
    /// between them. Each one has more rows where that is possible, until its last stripe of six rows is full, so what is below it can stay.
    /// </summary>
    private List<CellBox> PartsOf(PicturePlace place, ScreenBuffer frame)
    {
        (Spot spot, int width) = (SpotOf(place), frame.Width);
        var missing = new PicturePlace(place.Mark, place.Left, place.Top);
        foreach (int cell in place.SeenIn(width))
        {
            if (_wanted[cell] == spot && _covered[cell] != spot) missing.Show(cell % width - place.Left, cell / width - place.Top);
        }

        List<CellBox> parts = missing.Boxes().ConvertAll(box => box with { Column = place.Left + box.Column, Row = place.Top + box.Row });
        if (parts.Count > 1)
        {
            (int left, int top, int right, int bottom) = (int.MaxValue, int.MaxValue, 0, 0);
            foreach (CellBox box in parts) (left, top, right, bottom) = (Math.Min(left, box.Column), Math.Min(top, box.Row), Math.Max(right, box.Column + box.Across), Math.Max(bottom, box.Row + box.Down));
            var whole = new CellBox(left, top, right - left, bottom - top);
            if (IsFree(whole, out _)) parts = [whole];
        }

        return parts.ConvertAll(box =>
        {
            while (!IsFull(box) && box.Row + box.Down < frame.Height - 1 && IsFree(box with { Row = box.Row + box.Down, Down = 1 }, out bool goesOn) && goesOn) box = box with { Down = box.Down + 1 };
            while (!IsFull(box) && box.Row + box.Down == frame.Height - 1 && box.Row > 0 && IsFree(box with { Row = box.Row - 1, Down = 1 }, out _)) box = box with { Row = box.Row - 1, Down = box.Down + 1 };
            return box;
        });

        bool IsFull(CellBox box) => Down(box.Down) % 6 == 0;

        // No other picture is there.
        bool IsFree(CellBox box, out bool hasOwn)
        {
            hasOwn = false;
            foreach (int cell in CellsOf(box, width))
            {
                if (_wanted[cell] is not { } found) continue;
                if (found != spot) return false;
                hasOwn = true;
            }

            return true;
        }
    }

    /// <summary>This cell has to be written, whatever stands in it.</summary>
    private static void Renew(ScreenBuffer old, ScreenBuffer frame, int cell)
    {
        if (frame.Cells[cell].IsContinuation && cell % frame.Width > 0) cell--; // a wide character is written with its first half
        old.Cells[cell].Rune = Nowhere;
    }

    private static ScreenBuffer Copy(ScreenBuffer frame)
    {
        var copy = ScreenBuffer.Create(frame.Width, frame.Height);
        copy.Start(frame);
        return copy;
    }

    public override string Leave()
    {
        (_covered, _settled) = ([], []);
        return string.Empty; // pixels go with the characters
    }
}
