using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Consolette.Tests;

/// <summary>
/// A terminal with real pixels. It reads the codes of a window as kitty or as a terminal with sixels does, and knows what somebody sees in every cell. It is as
/// strict as the strictest one: what is not allowed ends the test, sixels go away with the characters below them, and the cursor stands anywhere after a picture.
/// </summary>
internal sealed class PixelTerminal
{
    /// <summary>What somebody sees in a cell: a sign with its color, and the color behind it.</summary>
    public readonly record struct Look(string Sign, int Front, int Back)
    {
        public override string ToString() => $"\"{Sign}\" {Name(Front)} on {Name(Back)}";

        private static string Name(int color) => color switch { None => "none", Mixed => "several colors", Dirt => "dirt", _ => $"#{color:x6}" };
    }

    public const int None = -1, Mixed = -2, Dirt = -3;

    private readonly record struct Glyph(string Sign, int Front, int Back);

    /// <summary>A picture that the terminal keeps: one color for each of its cells.</summary>
    private sealed record Image(int Width, int Height, byte[] Pixels);

    private readonly record struct Place(uint Image, uint Part, int Column, int Row, int Across, int Down, int[] Colors, int Level);

    private const double Nearly = 0.000_001;

    private readonly (double Width, double Height) _cell;
    private readonly bool _loses;
    private readonly Dictionary<uint, Image> _images = [];
    private readonly List<Place> _places = [];
    private readonly Random _random = new(1);
    private Glyph[] _glyphs = [];
    private int[] _sixels = []; // the color of the pixels in a cell, or None
    private int _x, _y, _front = None, _back = None;
    private bool _swaps;
    private string _rest = string.Empty;
    private (Dictionary<string, string> Keys, StringBuilder Data)? _open; // a picture that comes in several parts

    /// <summary>
    /// <paramref name="loses"/>: a cell has either a character or pixels, as in some terminals. There a sixel picture takes away everything that stands in its cells,
    /// also where it is transparent, and a character takes away the pixels, also those that came with the codes of kitty.
    /// </summary>
    public PixelTerminal(int width, int height, (double Width, double Height) cell, bool loses = false)
    {
        (_cell, _loses) = (cell, loses);
        Resize(width, height);
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>So many times the pixels of a picture were sent.</summary>
    public int Sent { get; private set; }

    /// <summary>The pictures that the terminal keeps.</summary>
    public int Kept => _images.Count;

    /// <summary>So many cells show real pixels.</summary>
    public int Cells
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _glyphs.Length; i++) count += PixelsOf(i).Color == None ? 0 : 1;
            return count;
        }
    }

    public bool ShowsPixels(int column, int row) => PixelsOf(row * Width + column).Color != None;

    public void Resize(int width, int height)
    {
        (Width, Height) = (width, height);
        (_x, _y) = (Math.Min(_x, width), Math.Min(_y, height - 1));
        Clear();
    }

    private void Clear()
    {
        _glyphs = new Glyph[Width * Height];
        Array.Fill(_glyphs, new Glyph(" ", None, None));
        _sixels = new int[Width * Height];
        Array.Fill(_sixels, None);
        _places.Clear();
        _images.Clear(); // kitty forgets the ones that stand nowhere
    }

    public Look this[int column, int row]
    {
        get
        {
            int cell = row * Width + column;
            (string sign, int front, int back) = _glyphs[cell];
            (int pixels, int level) = PixelsOf(cell);
            if (pixels != None && level >= 0) return new Look(" ", None, pixels);
            if (pixels != None)
            {
                // For some terminals "below the text" is also below the color behind it. So only a character stands on a picture, and it has the same color behind it.
                Assert.True(sign is not (" " or "\u00a0") && (pixels == Mixed || pixels == back), $"In some terminals nobody sees the picture in the cell {column}, {row}.");
                back = pixels;
            }

            if (sign == "█") return new Look(" ", None, front);
            return sign is " " or "\u00a0" ? new Look(" ", None, back) : new Look(sign, front, back);
        }
    }

    /// <summary>The color of the pixels in a cell, and whether they lie above the text (0) or below it (-1).</summary>
    private (int Color, int Level) PixelsOf(int cell)
    {
        if (_sixels[cell] != None) return (_sixels[cell], 0);
        (int column, int row) = (cell % Width, cell / Width);
        (int Color, int Level) seen = (None, 0);
        foreach (Place place in _places)
        {
            if (column < place.Column || row < place.Row || column >= place.Column + place.Across || row >= place.Row + place.Down) continue;
            int color = place.Colors[(row - place.Row) * place.Across + column - place.Column];
            if (color == None) continue;
            Assert.True(seen.Color == None, "Two pictures stand in one cell.");
            seen = (color, place.Level);
        }

        return seen;
    }

    /// <summary>The whole window, for messages.</summary>
    public string Text => string.Join('\n', Enumerable.Range(0, Height).Select(row => string.Concat(Enumerable.Range(0, Width).Select(column =>
        ShowsPixels(column, row) ? (_glyphs[row * Width + column].Sign is " " or "\u00a0" or "█" ? "▒" : _glyphs[row * Width + column].Sign) : this[column, row] is { Sign: " ", Back: not None } ? "█" : this[column, row].Sign))));

    // ------------------------------------------------------------------ codes

    public void Read(string codes)
    {
        codes = _rest + codes;
        _rest = string.Empty;
        for (int i = 0; i < codes.Length;)
        {
            char c = codes[i];
            if (c == '\e')
            {
                int end = EndOf(codes, i);
                if (end < 0)
                {
                    _rest = codes[i..];
                    return;
                }

                Code(codes[i..end]);
                i = end;
            }
            else if (c == '\r')
            {
                _x = 0;
                i++;
            }
            else if (c == '\n')
            {
                Assert.True(++_y < Height, "The window moves up.");
                i++;
            }
            else
            {
                int length = 1;
                while (i + length < codes.Length && codes[i + length] is not ('\e' or '\r' or '\n')) length++;
                Type(codes.Substring(i, length));
                i += length;
            }
        }
    }

    private static int EndOf(string codes, int start)
    {
        if (start + 1 >= codes.Length) return -1;
        switch (codes[start + 1])
        {
            case '[':
                for (int i = start + 2; i < codes.Length; i++)
                {
                    if (codes[i] is >= '@' and <= '~') return i + 1;
                }

                return -1;
            case ']' or '_' or 'P':
                for (int i = start + 2; i < codes.Length; i++)
                {
                    if (codes[i] == '\a') return i + 1;
                    if (codes[i] == '\e') return i + 1 < codes.Length ? i + 2 : -1;
                }

                return -1;
            default:
                return start + 2;
        }
    }

    private void Type(string text)
    {
        for (int i = 0; i < text.Length;)
        {
            int length = CharacterWidth.NextCluster(text.AsSpan(i), out int wide);
            if (wide > 0)
            {
                Assert.True(_x + wide <= Width, "The text is longer than the row.");
                for (int j = 0; j < wide; j++) Put(_y * Width + _x + j, new Glyph(j == 0 ? text.Substring(i, length) : string.Empty, _front, _back));
                _x += wide;
            }

            i += length;
        }
    }

    private void Put(int cell, Glyph glyph)
    {
        if (_glyphs[cell].Sign.Length == 0 && glyph.Sign.Length > 0) _glyphs[cell - 1] = _glyphs[cell - 1] with { Sign = " " };
        if (cell % Width < Width - 1 && _glyphs[cell + 1].Sign.Length == 0) _glyphs[cell + 1] = _glyphs[cell + 1] with { Sign = " " };
        _glyphs[cell] = _swaps ? glyph with { Front = glyph.Back, Back = glyph.Front } : glyph;
        _sixels[cell] = None;
        foreach (Place place in _places)
        {
            (int column, int row) = (cell % Width - place.Column, cell / Width - place.Row);
            if (_loses && column >= 0 && row >= 0 && column < place.Across && row < place.Down) place.Colors[row * place.Across + column] = None;
        }
    }

    private void Code(string code)
    {
        if (code[1] == '_') Graphics(code[2..^2]);
        else if (code[1] == 'P') Sixels(code);
        if (code[1] != '[') return;
        char last = code[^1];
        string inside = code[2..^1];
        if (inside.StartsWith('?'))
        {
            if (inside == "?1049" && last is 'h' or 'l') Clear();
            return;
        }

        int[] numbers = inside.Length == 0 ? [] : Array.ConvertAll(inside.Split(';', ':'), one => one.Length == 0 ? 0 : int.Parse(one));
        int first = Math.Max(1, numbers.Length > 0 ? numbers[0] : 1);
        switch (last)
        {
            case 'm': Paint(numbers); break;
            case 'H': (_y, _x) = (first - 1, numbers.Length > 1 ? numbers[1] - 1 : 0); break;
            case 'A': _y = Math.Max(0, _y - first); break;
            case 'B': _y = Math.Min(Height - 1, _y + first); break;
            case 'C': _x = Math.Min(Width, _x + first); break;
            case 'D': _x = Math.Max(0, _x - first); break;
            case 'J' when numbers is [2]: Clear(); break;
            case 'K' when numbers.Length == 0:
                for (int x = _x; x < Width; x++) Put(_y * Width + x, new Glyph(" ", None, _back));
                break;
            default: throw new NotSupportedException($"What is {code[1..]}?");
        }

        Assert.True(_y < Height && _x <= Width, $"The cursor goes out of the window to {_x}, {_y}.");
    }

    private void Paint(int[] numbers)
    {
        if (numbers.Length == 0) numbers = [0];
        for (int i = 0; i < numbers.Length; i++)
        {
            switch (numbers[i])
            {
                case 0: (_front, _back, _swaps) = (None, None, false); break;
                case 7: _swaps = true; break;
                case 27: _swaps = false; break;
                case 39: _front = None; break;
                case 49: _back = None; break;
                case 38 or 48:
                    int color = numbers[i + 1] == 2 ? numbers[i + 2] << 16 | numbers[i + 3] << 8 | numbers[i + 4] : 1 << 24 | numbers[i + 2];
                    if (numbers[i] == 38) _front = color;
                    else _back = color;
                    i += numbers[i + 1] == 2 ? 4 : 2;
                    break;
                case >= 30 and <= 37 or >= 90 and <= 97: _front = 1 << 25 | numbers[i]; break;
                case >= 40 and <= 47 or >= 100 and <= 107: _back = 1 << 25 | numbers[i] - 10; break;
            }
        }
    }

    // ------------------------------------------------------------------ the codes of kitty

    private void Graphics(string code)
    {
        Assert.StartsWith("G", code);
        int split = code.IndexOf(';');
        string head = split < 0 ? code[1..] : code[1..split], data = split < 0 ? string.Empty : code[(split + 1)..];
        Dictionary<string, string> keys = head.Split(',').Select(one => one.Split('=')).ToDictionary(one => one[0], one => one[1]);
        Assert.True(data.Length <= 4096);
        if (_open is { } open)
        {
            Assert.Equal("m", Assert.Single(keys).Key);
            open.Data.Append(data);
        }
        else _open = open = (keys, new StringBuilder(data));
        if (keys.GetValueOrDefault("m") == "1") return;
        _open = null;
        keys = open.Keys;
        Assert.Equal("2", keys["q"]); // else the terminal would answer, and that would come as keys
        uint image = uint.Parse(keys["i"]), part = uint.Parse(keys.GetValueOrDefault("p") ?? "0");
        switch (keys["a"])
        {
            case "t" or "T":
                Sent++;
                Assert.Equal("32", keys["f"]);
                byte[] pixels = Convert.FromBase64String(open.Data.ToString());
                if (keys.ContainsKey("o")) pixels = Unpacked(pixels);
                (int width, int height) = (int.Parse(keys["s"]), int.Parse(keys["v"]));
                Assert.Equal(width * height * 4, pixels.Length);
                _places.RemoveAll(place => place.Image == image);
                _images[image] = new Image(width, height, pixels);
                if (keys["a"] == "T") Show(image, part, keys);
                break;
            case "p":
                Show(image, part, keys);
                break;
            case "d" when keys["d"] is "i" or "I":
                if (keys.ContainsKey("p")) _places.RemoveAll(place => (place.Image, place.Part) == (image, part));
                else _places.RemoveAll(place => place.Image == image);
                if (keys["d"] == "I" && !_places.Exists(place => place.Image == image)) _images.Remove(image);
                break;
            default: throw new NotSupportedException($"What is {head}?");
        }
    }

    private static byte[] Unpacked(byte[] data)
    {
        using var unpack = new ZLibStream(new MemoryStream(data), CompressionMode.Decompress);
        using var all = new MemoryStream();
        unpack.CopyTo(all);
        return all.ToArray();
    }

    private void Show(uint image, uint part, Dictionary<string, string> keys)
    {
        Image found = _images.GetValueOrDefault(image) ?? throw new InvalidOperationException($"The terminal has no picture {image}.");
        Assert.Equal("1", keys["C"]);
        (string Key, int Else)[] all = [("x", 0), ("y", 0), ("w", found.Width), ("h", found.Height), ("c", 1), ("r", 1)];
        int[] numbers = Array.ConvertAll(all, one => keys.TryGetValue(one.Key, out string? number) ? int.Parse(number) : one.Else);
        _places.RemoveAll(place => (place.Image, place.Part) == (image, part));
        Assert.True(_x + numbers[4] <= Width && _y + numbers[5] <= Height, "The picture goes out of the window.");
        _places.Add(new Place(image, part, _x, _y, numbers[4], numbers[5], ColorsOf(found, numbers), int.Parse(keys.GetValueOrDefault("z") ?? "0")));
    }

    private static int[] ColorsOf(Image image, int[] place)
    {
        (int left, int top, int width, int height, int across, int down) = (place[0], place[1], place[2], place[3], place[4], place[5]);
        Assert.Equal((0, 0), (width % across, height % down)); // else a cell would begin in the middle of a pixel
        Assert.True(left >= 0 && top >= 0 && left + width <= image.Width && top + height <= image.Height);
        (int wide, int high) = (width / across, height / down);
        var colors = new int[across * down];
        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = ColorOf(image.Pixels, image.Width, left + i % across * wide, top + i / across * high, wide, high);
        }

        return colors;
    }

    /// <summary>The one color of a rectangle.</summary>
    private static int ColorOf(byte[] pixels, int width, int left, int top, int wide, int high)
    {
        int found = At(left, top);
        for (int y = top; y < top + high; y++)
        {
            for (int x = left; x < left + wide; x++)
            {
                if (At(x, y) != found) return Mixed;
            }
        }

        return found;

        int At(int x, int y)
        {
            int at = (y * width + x) * 4;
            return pixels[at + 3] switch { 0 => None, 255 => pixels[at] << 16 | pixels[at + 1] << 8 | pixels[at + 2], _ => Mixed };
        }
    }

    // ------------------------------------------------------------------ sixels

    private void Sixels(string code)
    {
        Sent++;
        (int width, int height, byte[] pixels) = Unpack(code);
        // A cell that has only a few of its pixels belongs to the picture too.
        int across = (int)Math.Ceiling(width / _cell.Width - Nearly), down = (int)Math.Ceiling(height / _cell.Height - Nearly), stripes = (height + 5) / 6 * 6;
        Assert.True(across * _cell.Width - width < 1 - Nearly, $"{width} pixels do not fill {across} cells.");
        Assert.True(_x + across <= Width, "The picture goes out of the window.");
        Assert.True(_y * _cell.Height + stripes <= (Height - 1) * _cell.Height + Nearly, "The window moves up."); // some terminals put the cursor below the picture
        for (int row = 0; row < down; row++)
        {
            for (int column = 0; column < across; column++)
            {
                (int left, int right) = Inside(column, _cell.Width, width);
                (int top, int bottom) = Inside(row, _cell.Height, height);
                int cell = (_y + row) * Width + _x + column, color = ColorOf(pixels, width, left, top, right - left, bottom - top);
                if (color != None || _loses) _sixels[cell] = color == None ? Dirt : color;
            }
        }

        for (int cell = 0; _loses && stripes > down * _cell.Height + Nearly && cell < across; cell++) _sixels[(_y + down) * Width + _x + cell] = Dirt;
        (_x, _y) = (_random.Next(Width), _random.Next(Height));
        (_front, _back) = (Dirt, Dirt);
    }

    /// <summary>The pixels of a column or a row. When a cell has no whole number of them, nobody can say to which one those at its edges belong.</summary>
    private static (int From, int To) Inside(int cell, double size, int all)
    {
        int edge = size == Math.Floor(size) ? 0 : 2;
        return ((int)(cell * size + Nearly) + edge, Math.Min(all, (int)((cell + 1) * size + Nearly)) - edge);
    }

    /// <summary>Reads sixels like a terminal: four bytes for each pixel.</summary>
    public static (int Width, int Height, byte[] Pixels) Unpack(string codes)
    {
        Match found = Regex.Match(codes, "\eP0;1q\"1;1;(\\d+);(\\d+)([^\e]*)\e\\\\");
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
}
