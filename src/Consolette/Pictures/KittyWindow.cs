using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The pictures of a window in a terminal that knows the graphics codes of kitty. The terminal keeps the pixels, and the window says which part of them stands
/// where. So a picture that is scrolled or comes out from below a dialog needs only a few bytes.
/// </summary>
internal sealed class KittyWindow : PictureWriter
{
    private const int MostHidden = 8;
    private const long MostHiddenPixels = 16_000_000;

    private static uint _last; // so many pictures had a number

    private readonly List<Image> _images = []; // the ones that were seen last stand at the end
    private Dictionary<(uint Image, int Part), (CellBox Source, int Column, int Row)> _placed = [];

    /// <summary>A picture that the terminal has, or gets with the next frame.</summary>
    private sealed class Image(PictureMark mark, uint number, int width, int height) : PictureImage(mark)
    {
        /// <summary>Its number in the terminal.</summary>
        public uint Number => number;

        public int Width => width;

        public int Height => height;

        public long Pixels => (long)width * height;

        /// <summary>The codes with its pixels. Null: the terminal has them.</summary>
        public byte[]? Data { get; set; }
    }

    public override PictureMode Mode => PictureMode.Kitty;

    public override bool CanMove => true;

    public override bool CanBeLast => true;

    public override bool CanBeBelow => true;

    public override Rune? Below(PicturePlace place) => Blank;

    /// <summary>
    /// This terminal makes a picture larger by itself, so a very large one does not need all of its pixels. Every cell has the same number of them, so each part
    /// can be shown alone.
    /// </summary>
    public override (int Width, int Height)? SizeOf(PictureMark mark)
    {
        double all = mark.Columns * Cell.Width * mark.Rows * Cell.Height, less = all > MostPixels ? Math.Sqrt(MostPixels / all) : 1;
        return (mark.Columns * Math.Max(1, (int)(Cell.Width * less)), mark.Rows * Math.Max(1, (int)(Cell.Height * less)));
    }

    public override bool Knows(PicturePlace place) => Has(place.Mark);

    public override bool Has(PictureMark mark) => ImageOf(mark) is not null;

    private Image? ImageOf(PictureMark mark) => _images.Find(image => image.Print == mark.Print);

    public override PictureImage Make(PictureMark mark, int width, int height)
    {
        uint number = KittyPicture.NumberOf(Interlocked.Increment(ref _last) % 1023 + 1);
        using var data = new MemoryStream();
        KittyPicture.Keep(data, mark.Pixels(width, height), width, height, number);
        return new Image(mark, number, width, height) { Data = data.ToArray() };
    }

    public override void Learn(PicturePlace place, PictureImage? image)
    {
        if (image is Image own) _images.Add(own);
    }

    public override PictureCodes Write(List<PicturePlace> places, ScreenBuffer frame, ScreenBuffer shown, bool all, ColorMode colors)
    {
        using MemoryStream before = new(), after = new();
        var wanted = new Dictionary<(uint Image, int Part), (CellBox, int, int)>();
        foreach (PicturePlace place in places)
        {
            Image image = ImageOf(place.Mark)!;
            _images.Remove(image);
            _images.Add(image);
            int part = 0;
            foreach (CellBox box in place.Boxes())
            {
                if (image.Data is { } data)
                {
                    // The window is cleared after the first codes, and what has no place in it would go too.
                    (all ? after : before).Write(data);
                    image.Data = null;
                }

                do part++;
                while (wanted.ContainsKey((image.Number, part)));
                var now = (box, Column: place.Left + box.Column, Row: place.Top + box.Row);
                wanted.Add((image.Number, part), now);
                if (_placed.TryGetValue((image.Number, part), out var old) && old == now && !IsWritten(now.Column, now.Row, box, frame, shown)) continue;
                (int wide, int high) = (image.Width / place.Mark.Columns, image.Height / place.Mark.Rows);
                // With the same numbers it moves: the old place is gone in the same moment. C=1: the cursor stays. z=-1: below the text, and in some terminals also
                // below the color behind it, so only what a character stands on is there.
                Write(after, $"{At(now.Column, now.Row)}\e_Ga=p,i={image.Number},p={part},x={box.Column * wide},y={box.Row * high},w={box.Across * wide},h={box.Down * high},c={box.Across},r={box.Down},C=1{(box.HasSigns ? ",z=-1" : string.Empty)},q=2\e\\");
            }
        }

        foreach ((uint image, int part) in _placed.Keys)
        {
            if (!wanted.ContainsKey((image, part))) Write(after, $"\e_Ga=d,d=i,i={image},p={part},q=2\e\\");
        }

        _placed = wanted;
        Forget(after);
        return new PictureCodes(frame, shown, before.ToArray(), after.ToArray());
    }

    /// <summary>True when something is written into these cells now. In some terminals a character takes the pixels of its cell away, so they are shown once more.</summary>
    private static bool IsWritten(int left, int top, CellBox box, ScreenBuffer frame, ScreenBuffer shown)
    {
        for (int row = top; row < top + box.Down; row++)
        {
            int first = row * frame.Width + left;
            if (!FrameDiff.SameBytes(frame.Cells.AsSpan(first, box.Across), shown.Cells.AsSpan(first, box.Across))) return true;
        }

        return false;
    }

    /// <summary>A picture that is not seen now can come back soon, for example when a dialog closes. But the terminal does not have to keep all of them.</summary>
    private void Forget(Stream to)
    {
        var seen = new HashSet<uint>();
        foreach ((uint image, _) in _placed.Keys) seen.Add(image);
        List<Image> hidden = _images.FindAll(image => !seen.Contains(image.Number));
        long pixels = 0;
        foreach (Image image in hidden) pixels += image.Pixels;
        for (int i = 0; i < hidden.Count && (hidden.Count - i > MostHidden || pixels > MostHiddenPixels); i++)
        {
            pixels -= hidden[i].Pixels;
            _images.Remove(hidden[i]);
            if (hidden[i].Data is null) Write(to, Free(hidden[i]));
        }
    }

    private static string Free(Image image) => $"\e_Ga=d,d=I,i={image.Number},q=2\e\\";

    public override string Leave()
    {
        List<Image> sent = _images.FindAll(image => image.Data is null);
        _images.RemoveAll(sent.Contains);
        _placed = [];
        return string.Concat(sent.ConvertAll(Free));
    }
}
