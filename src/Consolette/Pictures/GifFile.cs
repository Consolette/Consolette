using System.Buffers.Binary;

namespace Consolette;

/// <summary>
/// A GIF file, still or moving. It keeps the packed bytes and has only one picture in full size, so a long one does not need much memory. All
/// pictures after the first one are unpacked when it is their time.
/// Written from the GIF89a specification.
/// </summary>
internal sealed class GifFile
{
    /// <summary>One picture. It can be smaller than the whole and change only a part of it.</summary>
    private readonly record struct Part(int Start, int X, int Y, int Width, int Height, int Palette, int Colors, int Empty, bool Interlaced, int Remove, long End);

    private const int MostCodes = 4096, ClearIt = 2, TakeBack = 3;

    private readonly byte[] _file;
    private readonly List<Part> _parts = [];
    private readonly PixelData _picture;
    private readonly int _plays; // 0: again and again
    private int _shown = -1;
    private byte[]? _under; // what was below the picture that is shown, when it has to come back

    private static InvalidDataException Broken(string why) => new($"The GIF file is broken: {why}.");

    /// <summary>Reads a file and gives its first picture. <see cref="PixelData.Movie"/> has all of them, when there is more than one.</summary>
    public static PixelData Read(ReadOnlySpan<byte> file)
    {
        var gif = new GifFile(file);
        return gif._parts.Count > 1 ? gif._picture with { Movie = gif } : gif._picture;
    }

    private GifFile(ReadOnlySpan<byte> file)
    {
        if (file.Length < 13) throw Broken("it ends too early");
        int width = BinaryPrimitives.ReadUInt16LittleEndian(file[6..]), height = BinaryPrimitives.ReadUInt16LittleEndian(file[8..]);
        int at = 13, colors = Colors(file[10]), shared = colors > 0 ? at : -1, plays = 1;
        long time = 0, bytes = 0;
        at += colors * 3;
        (int pause, int empty, int remove) = (0, -1, 0);
        while (true)
        {
            int kind = Byte(file, at++, isEnd: _parts.Count > 0);
            if (kind is -1 or 0x3B) break;
            if (kind == 0x21)
            {
                int name = Byte(file, at++), length = Byte(file, at);
                if (at + 1 + length > file.Length) throw Broken("it ends too early");
                ReadOnlySpan<byte> body = file.Slice(at + 1, length);
                if (name == 0xF9 && length >= 4) (remove, pause, empty) = (body[0] >> 2 & 7, BinaryPrimitives.ReadUInt16LittleEndian(body[1..]), (body[0] & 1) != 0 ? body[3] : -1);
                bool isLoop = name == 0xFF && (body.SequenceEqual("NETSCAPE2.0"u8) || body.SequenceEqual("ANIMEXTS1.0"u8)) && at + 16 <= file.Length && file[at + 12] == 3 && file[at + 13] == 1;
                if (isLoop) plays = BinaryPrimitives.ReadUInt16LittleEndian(file[(at + 14)..]) is > 0 and var more ? more + 1 : 0;
                at = Skip(file, at, out _);
                continue;
            }

            if (kind == 0) continue; // some programs write too many ends
            if (kind != 0x2C) throw Broken("it has an unknown part");
            if (at + 9 > file.Length) throw Broken("it ends too early");
            int x = BinaryPrimitives.ReadUInt16LittleEndian(file[at..]), y = BinaryPrimitives.ReadUInt16LittleEndian(file[(at + 2)..]);
            int wide = BinaryPrimitives.ReadUInt16LittleEndian(file[(at + 4)..]), high = BinaryPrimitives.ReadUInt16LittleEndian(file[(at + 6)..]);
            int own = Colors(file[at + 8]), palette = own > 0 ? at + 9 : shared;
            bool interlaced = (file[at + 8] & 0x40) != 0;
            at += 9 + own * 3;
            int start = at;
            if (Byte(file, at) is < 1 or > 8) throw Broken("the pixels are damaged");
            if (palette < 0) throw Broken("the colors are missing");
            at = Skip(file, at + 1, out int packed);
            if (_parts.Count == 0)
            {
                if (width == 0 || height == 0) (width, height) = (x + wide, y + high);
                PixelData.Size(wide, high);
                if ((long)wide * high > Most(packed, file[start])) throw Broken("some of the pixels are missing");
            }

            bytes += packed;
            time += pause > 1 ? pause * 10 : 100; // nobody can show a hundred pictures in a second, and all programs take this instead
            _parts.Add(new Part(start, x, y, wide, high, palette, own > 0 ? own : colors, empty, interlaced, remove, time));
            (pause, empty, remove) = (0, -1, 0);
        }

        if (_parts.Count == 0) throw Broken("there is no picture in it");
        (width, height) = PixelData.Size(width, height);
        // The whole can be larger than its pictures, but a tiny file must not ask for a very large one.
        if ((long)width * height > 1_000_000 && (long)width * height > Most(bytes, 1)) throw Broken("some of the pixels are missing");
        _plays = plays;
        _file = _parts.Count > 1 ? file.ToArray() : [];
        _picture = PixelData.Create(width, height);
        if (!Draw(file, _parts[0])) throw Broken("some of the pixels are missing");
        _shown = 0;
    }

    private static int Colors(byte flags) => (flags & 0x80) != 0 ? 2 << (flags & 7) : 0;

    private static int Byte(ReadOnlySpan<byte> file, int at, bool isEnd = false) => at < file.Length ? file[at] : isEnd ? -1 : throw Broken("it ends too early");

    /// <summary>The place behind the blocks that start here. Each one says its length, the last one is empty.</summary>
    private static int Skip(ReadOnlySpan<byte> file, int at, out int length)
    {
        length = 0;
        while (Byte(file, at) is > 0 and var next)
        {
            length += next;
            at += next + 1;
        }

        return at + 1;
    }

    /// <summary>So many pixels can be in these bytes: every code adds one pixel to the longest text that is known, until all codes are used.</summary>
    private static long Most(long bytes, int bits)
    {
        long codes = bytes * 8 / (bits + 1);
        return codes * Math.Min(codes, MostCodes);
    }

    /// <summary>The number of pictures.</summary>
    public int Count => _parts.Count;

    /// <summary>The picture that is unpacked now.</summary>
    public int Shown => _shown;

    /// <summary>Which picture is shown after this time. The last one stays when the file does not say that it starts again.</summary>
    public int At(TimeSpan time)
    {
        double all = _parts[^1].End, now = Math.Max(0, time.TotalMilliseconds);
        if (_plays > 0 && now >= all * _plays) return _parts.Count - 1;
        now %= all;
        (int first, int last) = (0, _parts.Count - 1);
        while (first < last)
        {
            int middle = (first + last) / 2;
            if (now < _parts[middle].End) last = middle;
            else first = middle + 1;
        }

        return first;
    }

    /// <summary>The time at which a picture begins, in the same round as <paramref name="time"/>.</summary>
    public TimeSpan Begin(int index, TimeSpan time)
    {
        double all = _parts[^1].End, round = Math.Floor(Math.Max(0, time.TotalMilliseconds) / all);
        if (_plays > 0) round = Math.Min(round, _plays - 1);
        return TimeSpan.FromMilliseconds(round * all + (index > 0 ? _parts[index - 1].End : 0));
    }

    /// <summary>The pixels that have to be unpacked for a picture, when the one before is shown.</summary>
    public long PixelsOf(int index) => (long)_parts[index].Width * _parts[index].Height;

    /// <summary>Unpacks up to this picture. It is then in the pixels that <see cref="Read"/> gave.</summary>
    public void Show(int index)
    {
        if (index < _shown)
        {
            Array.Clear(_picture.Rgba);
            (_shown, _under) = (-1, null);
        }

        while (_shown < index)
        {
            if (_shown >= 0) Remove(_parts[_shown]);
            Draw(_file, _parts[++_shown]); // when it is damaged, a part of it stays as it was
        }
    }

    private void Remove(Part part)
    {
        if (part.Remove is not (ClearIt or TakeBack)) return;
        (int from, int length, int top, int bottom) = Place(part);
        for (int y = top; y < bottom; y++)
        {
            Span<byte> row = _picture.Rgba.AsSpan(_picture.At(from, y), length);
            if (part.Remove == TakeBack && _under is not null) _under.AsSpan((y - top) * length, length).CopyTo(row);
            else row.Clear();
        }

        _under = null;
    }

    /// <summary>The part of the whole that a picture covers: its first column, its bytes in a row, and its rows.</summary>
    private (int From, int Length, int Top, int Bottom) Place(Part part)
    {
        int from = Math.Min(part.X, _picture.Width), to = Math.Min(part.X + part.Width, _picture.Width);
        return from == to ? default : (from, (to - from) * 4, Math.Min(part.Y, _picture.Height), Math.Min(part.Y + part.Height, _picture.Height));
    }

    /// <summary>Unpacks a picture over the ones before. False when some of its pixels are not there.</summary>
    private bool Draw(ReadOnlySpan<byte> file, Part part)
    {
        if (part.Remove == TakeBack)
        {
            (int from, int length, int top, int bottom) = Place(part);
            _under = new byte[length * (bottom - top)];
            for (int y = top; y < bottom; y++) _picture.Rgba.AsSpan(_picture.At(from, y), length).CopyTo(_under.AsSpan((y - top) * length));
        }

        // A code is one pixel, or a text that is known already and one more pixel: so each one has the code before it and its last pixel.
        Span<ushort> before = stackalloc ushort[MostCodes];
        Span<byte> last = stackalloc byte[MostCodes], text = stackalloc byte[MostCodes + 1];
        int least = file[part.Start], clear = 1 << least, count = clear + 2, size = least + 1, old = -1, first = 0;
        int at = part.Start + 1, left = file[at++], bits = 0, room = 0;
        long done = 0, all = (long)part.Width * part.Height;
        (int column, int row, int pass) = (0, 0, 0);
        while (done < all)
        {
            while (room < size)
            {
                if (left == 0) return false;
                bits |= file[at++] << room;
                room += 8;
                if (--left == 0) left = file[at++];
            }

            int code = bits & ((1 << size) - 1);
            (bits, room) = (bits >> size, room - size);
            if (code == clear)
            {
                (count, size, old) = (clear + 2, least + 1, -1);
                continue;
            }

            if (code == clear + 1 || code > count || (code == count && old < 0) || (code >= clear && old < 0)) return false;
            int length = 0, next = code;
            if (code == count)
            {
                // It is the one that is made right now: the text before and its first pixel again.
                text[length++] = (byte)first;
                next = old;
            }

            for (; next >= clear; next = before[next]) text[length++] = last[next];
            text[length++] = (byte)(first = next);
            if (old >= 0 && count < MostCodes)
            {
                (before[count], last[count]) = ((ushort)old, (byte)first);
                if (++count == 1 << size && size < 12) size++;
            }

            old = code;
            while (length > 0 && done < all)
            {
                int color = text[--length], x = part.X + column, y = part.Y + row;
                if (color != part.Empty && color < part.Colors && x < _picture.Width && y < _picture.Height)
                    _picture.Set(x, y, file[part.Palette + color * 3], file[part.Palette + color * 3 + 1], file[part.Palette + color * 3 + 2]);
                done++;
                if (++column < part.Width) continue;
                column = 0;
                if (part.Interlaced) (row, pass) = Below(row, pass, part.Height);
                else row++;
            }
        }

        return true;
    }

    /// <summary>The next row of an interlaced picture: every eighth one, the ones in the middle of them, then every fourth and every second.</summary>
    private static (int Row, int Pass) Below(int row, int pass, int height)
    {
        row += pass switch { 0 or 1 => 8, 2 => 4, _ => 2 };
        while (row >= height && pass < 3) row = 4 >> pass++;
        return (row, pass);
    }
}
