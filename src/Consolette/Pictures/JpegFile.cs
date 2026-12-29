using System.Buffers.Binary;

namespace Consolette;

/// <summary>
/// Reads JPEG files: normal and progressive ones, gray, with colors, and with the four colors of a printer. A photo that lies on its side,
/// because the camera only wrote down how it was held (EXIF), stands upright. Written from the specification, ITU T.81.
/// </summary>
internal ref struct JpegFile(ReadOnlySpan<byte> file)
{
    private const int Side = 8, Values = Side * Side; // a picture is made of blocks of 8 × 8 pixels
    private const int MostScans = 100; // normal are 1 to 15. A small evil file could have thousands that say nothing about millions of blocks.

    private readonly ReadOnlySpan<byte> _file = file;
    private readonly ushort[]?[] _steps = new ushort[4][];
    private readonly JpegCodes?[] _first = new JpegCodes[4], _rest = new JpegCodes[4];
    private Part[] _parts = [];
    private int _at, _width, _height, _restart;
    private int _across, _down; // the most blocks that a part has beside and below each other in one group
    private bool _progressive;
    private int _turn = 1, _adobe = -1;
    private PixelData? _picture;

    /// <summary>One part of the colors: the light, or one of the two or three hues. Hues often have fewer pixels.</summary>
    private sealed class Part(int id, int across, int down, int table)
    {
        public int Id => id;
        public int Across => across;
        public int Down => down;
        public int Table => table;

        /// <summary>The blocks beside and below each other, without the ones that only fill the last group.</summary>
        public (int Columns, int Rows) Size { get; set; }

        /// <summary>The blocks of a whole row, and all of them.</summary>
        public int Wide { get; set; }
        public int Count { get; set; }

        public ushort[]? Steps { get; set; }
        public JpegCodes? First { get; set; }
        public JpegCodes? Rest { get; set; }

        /// <summary>The first value of the block before: a file has only the difference to it.</summary>
        public int Last { get; set; }

        /// <summary>The values of all blocks, when they come in several pieces.</summary>
        public short[]? Stored { get; set; }

        /// <summary>The pixels of one row of groups, and one line of them in the full width.</summary>
        public byte[] Pixels { get; set; } = [];
        public byte[] Line { get; set; } = [];
    }

    /// <summary>The order in which the 64 values of a block are written: from the smooth ones to the fine ones.</summary>
    private static ReadOnlySpan<byte> Order =>
    [
        0, 1, 8, 16, 9, 2, 3, 10, 17, 24, 32, 25, 18, 11, 4, 5, 12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6, 7, 14, 21, 28,
        35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51, 58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63,
    ];

    internal static InvalidDataException Broken(string why) => new($"The JPEG file is broken: {why}.");

    private static InvalidDataException Unknown(string what) => new($"This JPEG file {what}. Save it as a normal JPEG or as PNG.");

    public PixelData Read()
    {
        _at = 2;
        int scans = 0;
        while (NextMarker() is >= 0 and var marker && marker != 0xD9)
        {
            if (marker is 0x01 or 0xD8) continue; // marks without a content
            ReadOnlySpan<byte> body = Body();
            switch (marker)
            {
                case 0xC0 or 0xC1 or 0xC2:
                    Head(body, marker == 0xC2);
                    break;
                case 0xC3 or 0xC5 or 0xC6 or 0xC7:
                    throw Unknown("is packed without a loss, which is rare");
                case >= 0xC8 and <= 0xCF and not 0xCC:
                    throw Unknown("is packed with arithmetic codes, which is rare");
                case 0xC4:
                    ReadCodes(body);
                    break;
                case 0xDB:
                    ReadSteps(body);
                    break;
                case 0xDD:
                    if (body.Length < 2) throw Broken("a part of it is too short");
                    _restart = BinaryPrimitives.ReadUInt16BigEndian(body);
                    break;
                case 0xDA:
                    if (++scans > MostScans) throw Broken("it has too many parts");
                    Scan(body);
                    if (_picture is not null) return _picture.Upright(_turn);
                    break;
                case 0xE1 when body.StartsWith("Exif\0\0"u8):
                    if (TurnOf(body[6..]) is > 1 and <= 8 and var turn) _turn = turn;
                    break;
                case 0xEE when body.Length >= 12 && body.StartsWith("Adobe"u8):
                    _adobe = body[11];
                    break;
            }
        }

        // The values came in pieces, and now all of them are there.
        if (_parts.Length == 0 || Array.Exists(_parts, part => part.Stored is null)) throw Broken("some of the pixels are missing");
        Start();
        for (int row = 0; row * _down * Side < _height; row++)
        {
            foreach (Part part in _parts)
            {
                for (int i = 0; i < part.Wide * part.Down; i++) Smooth(part, part.Stored.AsSpan((row * part.Wide * part.Down + i) * Values, Values), i % part.Wide, i / part.Wide);
            }

            Show(row);
        }

        return _picture!.Upright(_turn);
    }

    /// <summary>Goes behind the next marker and gives its number, or -1 at the end of the file.</summary>
    private int NextMarker()
    {
        for (; _at + 1 < _file.Length; _at++)
        {
            if (_file[_at] != 0xFF || _file[_at + 1] is 0 or 0xFF or (>= 0xD0 and <= 0xD7)) continue;
            _at += 2;
            return _file[_at - 1];
        }

        return -1;
    }

    /// <summary>The content behind a marker. It begins with its own length.</summary>
    private ReadOnlySpan<byte> Body()
    {
        int length = _at + 2 <= _file.Length ? BinaryPrimitives.ReadUInt16BigEndian(_file[_at..]) : 0;
        if (length < 2 || length > _file.Length - _at) throw Broken("it ends too early");
        ReadOnlySpan<byte> body = _file.Slice(_at + 2, length - 2);
        _at += length;
        return body;
    }

    // ------------------------------------------------------------------ what stands before the pixels

    private void Head(ReadOnlySpan<byte> body, bool progressive)
    {
        if (_parts.Length > 0) throw Broken("it has two headers");
        if (body.Length < 6 || body.Length < 6 + body[5] * 3) throw Broken("the header is too short");
        if (body[0] == 12) throw Unknown("has 12 bits for every color, which is rare");
        if (body[0] != 8) throw Broken("the header has unknown values");
        (_width, _height) = PixelData.Size(BinaryPrimitives.ReadUInt16BigEndian(body[3..]), BinaryPrimitives.ReadUInt16BigEndian(body[1..]));
        if (body[5] is not (1 or 3 or 4)) throw Broken($"{body[5]} kinds of colors are unknown");
        _progressive = progressive;
        var parts = new Part[body[5]];
        for (int i = 0; i < parts.Length; i++)
        {
            ReadOnlySpan<byte> about = body.Slice(6 + i * 3, 3);
            (int across, int down) = (about[1] >> 4, about[1] & 15);
            if (across is < 1 or > 4 || down is < 1 or > 4 || about[2] > 3) throw Broken("the header has unknown values");
            parts[i] = parts.Length == 1 ? new Part(about[0], 1, 1, about[2]) : new Part(about[0], across, down, about[2]);
            (_across, _down) = (Math.Max(_across, parts[i].Across), Math.Max(_down, parts[i].Down));
        }

        foreach (Part part in parts)
        {
            part.Size = (Up(Up(_width * part.Across, _across), Side), Up(Up(_height * part.Down, _down), Side));
            part.Wide = Up(_width, _across * Side) * part.Across;
            part.Count = Up(_height, _down * Side) * part.Down * part.Wide;
        }

        _parts = parts;
    }

    private static int Up(int value, int by) => (value + by - 1) / by;

    private readonly void ReadSteps(ReadOnlySpan<byte> body)
    {
        while (body.Length > 0)
        {
            (int size, int number) = (body[0] >> 4, body[0] & 15);
            if (size > 1 || number > 3 || body.Length < 1 + Values * (size + 1)) throw Broken("a table is damaged");
            var steps = new ushort[Values];
            for (int i = 0; i < Values; i++) steps[Order[i]] = size == 0 ? body[1 + i] : BinaryPrimitives.ReadUInt16BigEndian(body[(1 + i * 2)..]);
            _steps[number] = steps;
            body = body[(1 + Values * (size + 1))..];
        }
    }

    private readonly void ReadCodes(ReadOnlySpan<byte> body)
    {
        while (body.Length > 0)
        {
            (int kind, int number) = (body[0] >> 4, body[0] & 15);
            if (kind > 1 || number > 3 || body.Length < 17) throw Broken("a table is damaged");
            var codes = new JpegCodes(body[1..], out int length);
            (kind == 0 ? _first : _rest)[number] = codes;
            body = body[(1 + length)..];
        }
    }

    /// <summary>How the camera was held, 1 to 8. This is only a hint, so a damaged one is no reason to refuse the photo.</summary>
    private static int TurnOf(ReadOnlySpan<byte> exif)
    {
        bool little = exif.StartsWith("II"u8);
        if (exif.Length < 8 || (!little && !exif.StartsWith("MM"u8))) return 1;
        uint start = little ? BinaryPrimitives.ReadUInt32LittleEndian(exif[4..]) : BinaryPrimitives.ReadUInt32BigEndian(exif[4..]);
        if (start > exif.Length - 2) return 1;
        ReadOnlySpan<byte> list = exif[(int)start..];
        int count = Short(list);
        for (int i = 0; i < count && list.Length >= 14 + i * 12; i++)
        {
            ReadOnlySpan<byte> entry = list.Slice(2 + i * 12, 12);
            if (Short(entry) == 0x0112) return Short(entry[8..]);
        }

        return 1;

        int Short(ReadOnlySpan<byte> bytes) => little ? BinaryPrimitives.ReadUInt16LittleEndian(bytes) : BinaryPrimitives.ReadUInt16BigEndian(bytes);
    }

    // ------------------------------------------------------------------ the values of the blocks

    /// <summary>
    /// Reads a scan: all values of all parts, or only some of them. When one scan has everything, the pixels are made at once, so the
    /// values never need room. A block needs at least one bit, and that is checked before there is room for the pixels.
    /// </summary>
    private void Scan(ReadOnlySpan<byte> body)
    {
        if (_parts.Length == 0) throw Broken("the header is missing");
        if (body.Length < 1 || body[0] is < 1 or > 4 || body.Length < 4 + body[0] * 2) throw Broken("a part of it is too short");
        var parts = new Part[body[0]];
        for (int i = 0; i < parts.Length; i++)
        {
            byte id = body[1 + i * 2], tables = body[2 + i * 2];
            if (Array.Find(_parts, p => p.Id == id) is not { } part || Array.IndexOf(parts, part) >= 0 || tables >> 4 > 3 || (tables & 15) > 3) throw Broken("a part of it has unknown values");
            (parts[i], part.First, part.Rest, part.Last) = (part, _first[tables >> 4], _rest[tables & 15], 0);
        }

        ReadOnlySpan<byte> range = body.Slice(1 + parts.Length * 2, 3);
        (int from, int to, int before, int shift) = _progressive ? (range[0], range[1], range[2] >> 4, range[2] & 15) : (0, Values - 1, 0, 0);
        if (to >= Values || from > to || shift > 13 || (_progressive && from == 0 && to > 0) || (from > 0 && parts.Length > 1)) throw Broken("a part of it has unknown values");

        bool whole = !_progressive && parts.Length == _parts.Length && Array.TrueForAll(parts, part => part.Stored is null);
        long room = (_file.Length - _at) * 8L;
        foreach (Part part in parts)
        {
            if ((part.First is null && from == 0 && before == 0) || (part.Rest is null && to > 0)) throw Broken("a table is missing");
            if (part.Stored is not null) continue;
            if (from > 0 || before > 0) throw Broken("the first values of the pixels are missing");
            part.Steps = _steps[part.Table] ?? throw Broken("a table is missing");
            room -= to > 0 ? part.Count * 2L : part.Count;
            if (room < 0) throw Broken("some of the pixels are missing");
        }

        if (whole) Start();
        else
        {
            foreach (Part part in parts) part.Stored ??= new short[part.Count * Values];
        }

        // One part alone has no groups: its blocks come row by row, and only the ones that can be seen.
        bool alone = parts.Length == 1;
        (int columns, int rows) = alone ? parts[0].Size : (Up(_width, _across * Side), Up(_height, _down * Side));
        var bits = new JpegBits(_file, _at);
        int left = _restart, empty = 0;
        Span<short> block = stackalloc short[Values];
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                if (_restart > 0 && left-- == 0)
                {
                    bits.Restart();
                    foreach (Part part in parts) part.Last = 0;
                    (left, empty) = (_restart - 1, 0);
                }

                foreach (Part part in parts)
                {
                    for (int i = 0; i < (alone ? 1 : part.Across * part.Down); i++)
                    {
                        int x = alone ? column : column * part.Across + i % part.Across, y = i / part.Across;
                        if (whole)
                        {
                            block.Clear();
                            Block(ref bits, part, block);
                            Smooth(part, block, x, y);
                            continue;
                        }

                        Span<short> values = part.Stored.AsSpan(((alone ? row : row * part.Down + y) * part.Wide + x) * Values, Values);
                        if (!_progressive) Block(ref bits, part, values);
                        else if (from == 0 && before == 0) values[0] = (short)(Next(ref bits, part) << shift);
                        else if (from == 0) values[0] |= (short)(bits.Take(1) << shift);
                        else if (before == 0) Piece(ref bits, part.Rest!, values, from, to, shift, ref empty);
                        else Finer(ref bits, part.Rest!, values, from, to, shift, ref empty);
                    }
                }

                if (bits.IsOver) throw Broken("some of the pixels are missing");
            }

            if (whole) Show(row);
        }

        _at = bits.At;
    }

    /// <summary>The first value of a block: how light it is as a whole.</summary>
    private static int Next(ref JpegBits bits, Part part)
    {
        int size = bits.Next(part.First!);
        if (size > 15) throw Broken("the pixels are damaged");
        return part.Last += bits.Signed(size);
    }

    /// <summary>All values of a block.</summary>
    private static void Block(ref JpegBits bits, Part part, scoped Span<short> values)
    {
        values[0] = (short)Next(ref bits, part);
        JpegCodes rest = part.Rest!;
        for (int i = 1; i < Values; i++)
        {
            int code = bits.Next(rest), size = code & 15;
            if (size == 0 && code != 0xF0) break; // nothing but zeros up to the end
            i += code >> 4;
            if (i >= Values) throw Broken("the pixels are damaged");
            if (size > 0) values[Order[i]] = (short)bits.Signed(size);
        }
    }

    /// <summary>Some values of a block, without their last bits. <paramref name="empty"/> blocks have nothing.</summary>
    private static void Piece(ref JpegBits bits, JpegCodes codes, Span<short> values, int from, int to, int shift, ref int empty)
    {
        if (empty > 0)
        {
            empty--;
            return;
        }

        for (int i = from; i <= to; i++)
        {
            int code = bits.Next(codes), zeros = code >> 4, size = code & 15;
            if (size == 0 && zeros < 15)
            {
                empty = (1 << zeros) - 1 + bits.Take(zeros);
                return;
            }

            i += zeros;
            if (i > to) throw Broken("the pixels are damaged");
            if (size > 0) values[Order[i]] = (short)(bits.Signed(size) << shift);
        }
    }

    /// <summary>One bit more for some values of a block. A value that was zero until now can become 1 or -1.</summary>
    private static void Finer(ref JpegBits bits, JpegCodes codes, Span<short> values, int from, int to, int shift, ref int empty)
    {
        if (empty > 0 && values[1..].IndexOfAnyExcept((short)0) < 0)
        {
            empty--;
            return;
        }

        int one = 1 << shift, i = from;
        for (; empty == 0 && i <= to; i++)
        {
            int code = bits.Next(codes), zeros = code >> 4, size = code & 15, value = 0;
            if (size > 1) throw Broken("the pixels are damaged");
            if (size == 1) value = bits.Take(1) == 1 ? one : -one;
            else if (zeros < 15)
            {
                empty = (1 << zeros) + bits.Take(zeros);
                break;
            }

            // The zeros are counted, and between them the other values get their bit.
            for (; i <= to; i++)
            {
                ref short known = ref values[Order[i]];
                if (known != 0) More(ref bits, ref known, one);
                else if (zeros-- == 0) break;
            }

            if (value != 0 && i > to) throw Broken("the pixels are damaged");
            if (value != 0) values[Order[i]] = (short)value;
        }

        if (empty == 0) return;
        empty--;
        for (; i <= to; i++)
        {
            ref short known = ref values[Order[i]];
            if (known != 0) More(ref bits, ref known, one);
        }
    }

    private static void More(ref JpegBits bits, ref short value, int one)
    {
        if (bits.Take(1) == 1 && (value & one) == 0) value += (short)(value > 0 ? one : -one);
    }

    // ------------------------------------------------------------------ from values to pixels

    // cos(n · 45° / 4) in 1/8192.
    private const int C1 = 8035, C2 = 7568, C3 = 6811, C4 = 5793, C5 = 4551, C6 = 3135, C7 = 1598;

    /// <summary>
    /// Makes the 64 pixels of a block from its values. Each value says how strong one wave is in the block, and a pixel is the sum of all
    /// waves: first for each column, then for each row.
    /// </summary>
    private static void Smooth(Part part, ReadOnlySpan<short> values, int column, int row)
    {
        int wide = part.Wide * Side;
        Span<byte> to = part.Pixels.AsSpan(row * Side * wide + column * Side);
        ReadOnlySpan<ushort> steps = part.Steps;
        if (values[1..].IndexOfAnyExcept((short)0) < 0)
        {
            byte all = Byte((values[0] * steps[0] + 4 >> 3) + 128); // one color
            for (int y = 0; y < Side; y++) to.Slice(y * wide, Side).Fill(all);
            return;
        }

        Span<int> half = stackalloc int[Values];
        steps = steps[..Values];
        values = values[..Values];
        for (int x = 0; x < Side; x++)
        {
            int v0 = values[x] * steps[x], v1 = values[x + 8] * steps[x + 8], v2 = values[x + 16] * steps[x + 16], v3 = values[x + 24] * steps[x + 24];
            int v4 = values[x + 32] * steps[x + 32], v5 = values[x + 40] * steps[x + 40], v6 = values[x + 48] * steps[x + 48], v7 = values[x + 56] * steps[x + 56];
            if ((v1 | v2 | v3 | v4 | v5 | v6 | v7) == 0)
            {
                int same = v0 * C4 + (1 << 10) >> 11;
                for (int y = 0; y < Side; y++) half[y * 8 + x] = same;
                continue;
            }

            Waves(v0, v1, v2, v3, v4, v5, v6, v7, 1 << 10, half[x..], 8, 11);
        }

        Span<int> line = stackalloc int[Side];
        for (int y = 0; y < Side; y++)
        {
            ReadOnlySpan<int> v = half.Slice(y * 8, 8);
            Waves(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], (128 << 17) + (1 << 16), line, 1, 17);
            Span<byte> pixels = to.Slice(y * wide, Side);
            for (int x = 0; x < Side; x++) pixels[x] = Byte(line[x]);
        }
    }

    /// <summary>
    /// The sum of eight waves at eight places. The waves with an even number are the same from both ends, the odd ones are turned around, so
    /// half of the work gives all of it.
    /// </summary>
    private static void Waves(int v0, int v1, int v2, int v3, int v4, int v5, int v6, int v7, int round, Span<int> to, int step, int shift)
    {
        int sum = (v0 + v4) * C4 + round, rest = (v0 - v4) * C4 + round, wave = v2 * C2 + v6 * C6, other = v2 * C6 - v6 * C2;
        int even0 = sum + wave, even1 = rest + other, even2 = rest - other, even3 = sum - wave;
        int odd0 = v1 * C1 + v3 * C3 + v5 * C5 + v7 * C7, odd1 = v1 * C3 - v3 * C7 - v5 * C1 - v7 * C5;
        int odd2 = v1 * C5 - v3 * C1 + v5 * C7 + v7 * C3, odd3 = v1 * C7 - v3 * C5 + v5 * C3 - v7 * C1;
        to[7 * step] = even0 - odd0 >> shift;
        to[6 * step] = even1 - odd1 >> shift;
        to[5 * step] = even2 - odd2 >> shift;
        to[4 * step] = even3 - odd3 >> shift;
        to[3 * step] = even3 + odd3 >> shift;
        to[2 * step] = even2 + odd2 >> shift;
        to[step] = even1 + odd1 >> shift;
        to[0] = even0 + odd0 >> shift;
    }

    private static byte Byte(int value) => (byte)((uint)value <= 255 ? value : value < 0 ? 0 : 255);

    private void Start()
    {
        _picture = PixelData.Create(_width, _height);
        foreach (Part part in _parts)
        {
            part.Pixels = new byte[part.Wide * Side * part.Down * Side];
            if (part.Across < _across) part.Line = new byte[_width];
        }
    }

    /// <summary>Puts one row of groups into the picture: mixes the parts of the colors.</summary>
    private readonly void Show(int row)
    {
        int top = row * _down * Side, bottom = Math.Min(_height, top + _down * Side);
        // Without a hint three parts are light and two hues, except when they are called R, G and B.
        bool named = _parts.Length == 3 && _parts[0].Id == 'R' && _parts[1].Id == 'G' && _parts[2].Id == 'B';
        bool hues = _parts.Length == 3 ? _adobe != 0 && (_adobe > 0 || !named) : _adobe == 2;
        for (int y = top; y < bottom; y++)
        {
            Span<byte> to = _picture!.Rgba.AsSpan(y * _width * 4, _width * 4);
            ReadOnlySpan<byte> first = Line(_parts[0], y - top);
            if (_parts.Length == 1)
            {
                for (int x = 0; x < first.Length; x++) (to[x * 4], to[x * 4 + 1], to[x * 4 + 2], to[x * 4 + 3]) = (first[x], first[x], first[x], 255);
                continue;
            }

            Mix(to, first, Line(_parts[1], y - top), Line(_parts[2], y - top), hues);
            if (_parts.Length == 4) Print(to, Line(_parts[3], y - top), hues, turned: _adobe >= 0);
        }
    }

    /// <summary>One line of a part in the full width.</summary>
    private readonly ReadOnlySpan<byte> Line(Part part, int y)
    {
        ReadOnlySpan<byte> from = part.Pixels.AsSpan(y * part.Down / _down * part.Wide * Side, part.Wide * Side);
        if (part.Across == _across) return from[.._width];
        Span<byte> line = part.Line;
        if (part.Across * 2 == _across)
        {
            for (int x = 0; x < line.Length; x++) line[x] = from[x >> 1];
        }
        else
        {
            for (int x = 0; x < line.Length; x++) line[x] = from[x * part.Across / _across];
        }

        return line;
    }

    private static void Mix(Span<byte> to, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, ReadOnlySpan<byte> third, bool hues)
    {
        second = second[..first.Length];
        third = third[..first.Length];
        to = to[..(first.Length * 4)];
        for (int x = 0; x < first.Length; x++)
        {
            int light = first[x], blue = second[x] - 128, red = third[x] - 128;
            Span<byte> pixel = to.Slice(x * 4, 4);
            pixel[3] = 255;
            if (hues)
            {
                // 1.402, 0.34414, 0.71414 and 1.772 in 1/65536.
                pixel[2] = Byte(light + (116130 * blue + 32768 >> 16));
                pixel[1] = Byte(light + (32768 - 22554 * blue - 46802 * red >> 16));
                pixel[0] = Byte(light + (91881 * red + 32768 >> 16));
            }
            else (pixel[2], pixel[1], pixel[0]) = (third[x], second[x], first[x]);
        }
    }

    /// <summary>
    /// The colors of a printer: cyan, magenta and yellow take light away, and black takes it from all. Files with the mark of Adobe have the
    /// numbers the other way round: 255 is no ink.
    /// </summary>
    private static void Print(Span<byte> to, ReadOnlySpan<byte> black, bool hues, bool turned)
    {
        for (int x = 0; x < black.Length; x++)
        {
            int paper = turned ? black[x] : 255 - black[x];
            for (int i = x * 4; i < x * 4 + 3; i++)
            {
                int light = hues == turned ? 255 - to[i] : to[i];
                to[i] = (byte)((light * paper + 127) / 255);
            }
        }
    }
}

/// <summary>The codes of a table: short ones for values that come often (Huffman).</summary>
internal sealed class JpegCodes
{
    public const int QuickBits = 9;

    private const int Longest = 16;

    private readonly byte[] _symbols;
    private readonly ushort[] _quick = new ushort[1 << QuickBits]; // the length and the value of short codes
    private readonly int[] _end = new int[Longest + 1], _shift = new int[Longest + 1]; // for each length: behind the last code, and the way to the value

    /// <summary>Reads how many codes have 1, 2, 3 ... 16 bits, and then their values. The codes themselves are only counted up.</summary>
    public JpegCodes(ReadOnlySpan<byte> body, out int length)
    {
        int count = 0, code = 0;
        for (int size = 1; size <= Longest; size++) count += body[size - 1];
        length = Longest + count;
        if (count is < 1 or > 256 || body.Length < length) throw JpegFile.Broken("a table is damaged");
        _symbols = body.Slice(Longest, count).ToArray();
        for (int size = 1, at = 0; size <= Longest; size++)
        {
            _shift[size] = at - code;
            for (int i = 0; i < body[size - 1]; i++, at++, code++)
            {
                if (code >= 1 << size) throw JpegFile.Broken("a table is damaged");
                if (size <= QuickBits) _quick.AsSpan(code << (QuickBits - size), 1 << (QuickBits - size)).Fill((ushort)(size << 8 | _symbols[at]));
            }

            _end[size] = code;
            code <<= 1;
        }
    }

    /// <summary>Finds the value of the code at the start of these bits, and how many of them it has.</summary>
    public int Find(ulong bits, out int size)
    {
        int quick = _quick[(int)(bits >> (64 - QuickBits))];
        size = quick >> 8;
        if (quick != 0) return quick & 255;
        for (size = QuickBits + 1; size <= Longest; size++)
        {
            int code = (int)(bits >> (64 - size));
            if (code < _end[size]) return _symbols[code + _shift[size]];
        }

        throw JpegFile.Broken("the pixels are damaged");
    }
}

/// <summary>Reads the pixels of a JPEG file bit by bit, up to the next marker.</summary>
internal ref struct JpegBits(ReadOnlySpan<byte> file, int at)
{
    private readonly ReadOnlySpan<byte> _file = file;
    private ulong _bits; // the next bit is the highest one
    private int _count, _invented;

    public int At { get; private set; } = at;

    /// <summary>True when more bits were read than there are.</summary>
    public readonly bool IsOver => _count < _invented;

    private void Fill()
    {
        // Four bytes at once, when none of them is 255.
        if (_count <= 32 && At + 4 <= _file.Length && BinaryPrimitives.ReadUInt32BigEndian(_file[At..]) is var four && ((~four - 0x01010101) & four & 0x80808080) == 0)
        {
            _bits |= (ulong)four << (32 - _count);
            _count += 32;
            At += 4;
            return;
        }

        while (_count <= 56)
        {
            // A 255 in the pixels has a 0 behind it, else it is a marker. Behind the end come zeros, which are counted.
            int next = At < _file.Length ? _file[At] : 0;
            if (At < _file.Length && (next < 255 || (At + 1 < _file.Length && _file[At + 1] == 0))) At += next < 255 ? 1 : 2;
            else (next, _invented) = (0, _invented + 8);
            _bits |= (ulong)next << (56 - _count);
            _count += 8;
        }
    }

    public int Next(JpegCodes codes)
    {
        if (_count < 32) Fill();
        int value = codes.Find(_bits, out int size);
        _bits <<= size;
        _count -= size;
        return value;
    }

    /// <summary>The next bits as a number, at most 16.</summary>
    public int Take(int size)
    {
        if (size == 0) return 0;
        if (_count < size) Fill();
        int value = (int)(_bits >> (64 - size));
        _bits <<= size;
        _count -= size;
        return value;
    }

    /// <summary>The next bits as a number that can be negative: when the first bit is 0.</summary>
    public int Signed(int size)
    {
        int value = Take(size);
        return size > 0 && value < 1 << (size - 1) ? value - (1 << size) + 1 : value;
    }

    /// <summary>Goes behind a mark that stands between the pixels, so that an error does not reach further.</summary>
    public void Restart()
    {
        while (At + 1 < _file.Length && _file[At] == 0xFF && _file[At + 1] == 0xFF) At++;
        if (IsOver || At + 1 >= _file.Length || _file[At] != 0xFF || _file[At + 1] is < 0xD0 or > 0xD7) throw JpegFile.Broken("some of the pixels are missing");
        At += 2;
        (_bits, _count, _invented) = (0, 0, 0);
    }
}
