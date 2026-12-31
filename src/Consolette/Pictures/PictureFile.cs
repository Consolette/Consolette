using System.Buffers.Binary;
using System.IO.Compression;

namespace Consolette;

/// <summary>The pixels of a picture file: four bytes for each one, red, green, blue and how solid it is.</summary>
internal sealed record PixelData(int Width, int Height, byte[] Rgba)
{
    private const long MostPixels = 100_000_000; // 400 MB: a larger size is a broken file

    /// <summary>The kinds of files that can be read, for lists of files.</summary>
    public static bool CanRead(string path) => Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp";

    // Where the first pixel is, and the way to the next one at the right and below. So a picture is turned without moving its pixels.
    private int First { get; init; }
    private int Right { get; init; } = 4;
    private int Down { get; init; } = Width * 4;

    /// <summary>The other pictures of a file that moves, or null. It changes these pixels when it is their time.</summary>
    public GifFile? Movie { get; init; }

    private readonly ulong[] _print = new ulong[1]; // turned and cut pictures have the same one, because they have the same pixels

    /// <summary>Everything that decides how these pixels look. All of them are read once, and that takes some milliseconds for a photo.</summary>
    public void AddTo(ref PicturePrint print)
    {
        if (_print[0] == 0)
        {
            var own = new PicturePrint();
            own.Add(Rgba);
            _print[0] = own.Value | 1;
        }

        print.Add(_print[0]);
        foreach (int number in (ReadOnlySpan<int>)[Width, Height, First, Right, Down]) print.Add((ulong)number);
    }

    /// <summary>The place of a pixel in <see cref="Rgba"/>.</summary>
    public int At(int x, int y) => First + x * Right + y * Down;

    /// <summary>The same pixels, turned to the right by so many quarters.</summary>
    public PixelData Turn(int quarters)
    {
        PixelData turned = this;
        for (int i = 0; i < (quarters & 3); i++)
            turned = turned with { Width = turned.Height, Height = turned.Width, First = turned.At(0, turned.Height - 1), Right = -turned.Down, Down = turned.Right };
        return turned;
    }

    /// <summary>A part of the same pixels.</summary>
    public PixelData Cut(int x, int y, int width, int height) => this with { Width = width, Height = height, First = At(x, y) };

    /// <summary>The same pixels as in a mirror: left and right are changed.</summary>
    private PixelData Mirror() => this with { First = At(Width - 1, 0), Right = -Right };

    /// <summary>A photo as it was seen. The number is from its file (EXIF): 1 to 8, how the camera was held.</summary>
    public PixelData Upright(int number) => number switch
    {
        2 => Mirror(),
        3 => Turn(2),
        4 => Mirror().Turn(2),
        5 => Mirror().Turn(3),
        6 => Turn(1),
        7 => Mirror().Turn(1),
        8 => Turn(3),
        _ => this,
    };

    /// <summary>
    /// The size of a picture, or a message that it cannot be right. The room for the pixels is made later, when the file has really enough
    /// bytes for them: a small broken file must not take all the memory.
    /// </summary>
    public static (int Width, int Height) Size(long width, long height)
    {
        if (width < 1 || height < 1) throw new InvalidDataException($"The picture file is broken: its size is {width} × {height}.");
        if (width * height > MostPixels) throw new InvalidDataException($"The picture is too large: {width} × {height} pixels.");
        return ((int)width, (int)height);
    }

    /// <summary>Makes the room for the pixels.</summary>
    public static PixelData Create(int width, int height)
    {
        Size(width, height);
        return new PixelData(width, height, new byte[(long)width * height * 4]);
    }

    public void Set(int x, int y, byte r, byte g, byte b, byte a = 255)
    {
        int at = (y * Width + x) * 4;
        (Rgba[at], Rgba[at + 1], Rgba[at + 2], Rgba[at + 3]) = (r, g, b, a);
    }

    /// <summary>Reads a PNG, JPEG, GIF or BMP file. Anything else ends with a message that says what the file is.</summary>
    public static PixelData Read(ReadOnlySpan<byte> file)
    {
        if (file.StartsWith(PngFile.Signature)) return new PngFile(file).Read();
        if (file.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return new JpegFile(file).Read();
        if (file.StartsWith("GIF8"u8)) return GifFile.Read(file);
        if (file.StartsWith("BM"u8)) return BmpFile.Read(file);
        string kind = file switch
        {
            [] => "The picture file is empty.",
            [(byte)'R', (byte)'I', (byte)'F', (byte)'F', ..] => "This is a WebP file. Pictures can be PNG, JPEG, GIF or BMP files; save it as PNG first.",
            _ => "This is not a picture file. Pictures can be PNG, JPEG, GIF or BMP files.",
        };
        throw new InvalidDataException(kind);
    }
}

/// <summary>
/// Reads PNG files: gray, colors, palette, with and without transparency, 1 to 16 bits, also interlaced ones.
/// Written from the PNG specification.
/// </summary>
internal readonly ref struct PngFile(ReadOnlySpan<byte> file)
{
    public static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Packed data gets at most about this many times larger: 258 bytes in 2 bits.</summary>
    private const long MostPacking = 1032;

    private const int Gray = 0, Color = 2, Palette = 3, GrayAlpha = 4, ColorAlpha = 6;

    private readonly ReadOnlySpan<byte> _file = file;

    private static InvalidDataException Broken(string why) => new($"The PNG file is broken: {why}.");

    public PixelData Read()
    {
        int width = 0, height = 0, bits = 0, kind = 0;
        bool interlaced = false, ended = false;
        byte[] palette = [], clear = [];
        using var data = new MemoryStream();

        for (int at = Signature.Length; at < _file.Length && !ended;)
        {
            if (at + 12 > _file.Length) throw Broken("it ends too early");
            uint length = BinaryPrimitives.ReadUInt32BigEndian(_file[at..]);
            if (length > _file.Length - at - 12) throw Broken("it ends too early");
            ReadOnlySpan<byte> name = _file.Slice(at + 4, 4), body = _file.Slice(at + 8, (int)length);
            if (Crc(_file.Slice(at + 4, (int)length + 4)) != BinaryPrimitives.ReadUInt32BigEndian(_file[(at + 8 + (int)length)..]))
                throw Broken("a part of it is damaged");
            if (width == 0 && !name.SequenceEqual("IHDR"u8)) throw Broken("the header is missing");

            if (name.SequenceEqual("IHDR"u8))
            {
                if (length < 13) throw Broken("the header is too short");
                (bits, kind, interlaced) = (body[8], body[9], body[12] == 1);
                bool known = kind switch
                {
                    Gray => bits is 1 or 2 or 4 or 8 or 16,
                    Palette => bits is 1 or 2 or 4 or 8,
                    Color or GrayAlpha or ColorAlpha => bits is 8 or 16,
                    _ => false,
                };
                if (!known || body[10] != 0 || body[11] != 0 || body[12] > 1) throw Broken("the header has unknown values");
                (width, height) = PixelData.Size(BinaryPrimitives.ReadUInt32BigEndian(body), BinaryPrimitives.ReadUInt32BigEndian(body[4..]));
            }
            else if (name.SequenceEqual("PLTE"u8)) palette = body.ToArray();
            else if (name.SequenceEqual("tRNS"u8)) clear = body.ToArray();
            else if (name.SequenceEqual("IDAT"u8)) data.Write(body);
            else if (name.SequenceEqual("IEND"u8)) ended = true;
            at += (int)length + 12;
        }

        if (width == 0) throw Broken("the header is missing");
        if (data.Length == 0) throw Broken("the pixels are missing");
        if (kind == Palette && palette.Length < 3) throw Broken("the colors are missing");
        if ((long)width * height * Samples(kind) * bits / 8 > (data.Length + 1) * MostPacking) throw Broken("some of the pixels are missing");
        PixelData picture = PixelData.Create(width, height);
        data.Position = 0;
        try
        {
            using var pixels = new ZLibStream(data, CompressionMode.Decompress);
            Unpack(pixels, picture, bits, kind, interlaced, palette, clear);
        }
        catch (EndOfStreamException)
        {
            throw Broken("some of the pixels are missing");
        }
        catch (InvalidDataException e) when (!e.Message.StartsWith("The PNG", StringComparison.Ordinal))
        {
            throw Broken("the pixels are damaged");
        }

        return picture;
    }

    // Start and step of the seven passes of an interlaced picture.
    private static readonly (int X, int Y, int StepX, int StepY)[] Passes =
        [(0, 0, 8, 8), (4, 0, 8, 8), (0, 4, 4, 8), (2, 0, 4, 4), (0, 2, 2, 4), (1, 0, 2, 2), (0, 1, 1, 2)];

    /// <summary>The numbers for one pixel.</summary>
    private static int Samples(int kind) => kind switch { Color => 3, GrayAlpha => 2, ColorAlpha => 4, _ => 1 };

    private static void Unpack(Stream pixels, PixelData picture, int bits, int kind, bool interlaced, byte[] palette, byte[] clear)
    {
        int samples = Samples(kind);
        int back = Math.Max(1, samples * bits / 8); // the bytes of one pixel: filters look that far to the left
        foreach ((int startX, int startY, int stepX, int stepY) in interlaced ? Passes : [(0, 0, 1, 1)])
        {
            int columns = (picture.Width - startX + stepX - 1) / stepX, rows = (picture.Height - startY + stepY - 1) / stepY;
            if (columns < 1 || rows < 1) continue;
            int length = checked((int)(((long)columns * samples * bits + 7) / 8));
            byte[] above = new byte[length], line = new byte[length];
            for (int y = 0; y < rows; y++)
            {
                int filter = pixels.ReadByte();
                if (filter < 0) throw new EndOfStreamException();
                pixels.ReadExactly(line);
                Unfilter(filter, line, above, back);
                for (int x = 0; x < columns; x++) Put(picture, startX + x * stepX, startY + y * stepY, line, x, bits, kind, palette, clear);
                (above, line) = (line, above);
            }
        }
    }

    /// <summary>A line is stored as the difference to its neighbours. This adds them again.</summary>
    private static void Unfilter(int filter, byte[] line, byte[] above, int back)
    {
        for (int i = 0; i < line.Length; i++)
        {
            int left = i >= back ? line[i - back] : 0, up = above[i], corner = i >= back ? above[i - back] : 0;
            line[i] += filter switch
            {
                0 => (byte)0,
                1 => (byte)left,
                2 => (byte)up,
                3 => (byte)((left + up) / 2),
                4 => (byte)Nearest(left, up, corner),
                _ => throw Broken("a line has an unknown filter"),
            };
        }
    }

    private static int Nearest(int left, int up, int corner)
    {
        int guess = left + up - corner;
        int a = Math.Abs(guess - left), b = Math.Abs(guess - up), c = Math.Abs(guess - corner);
        return a <= b && a <= c ? left : b <= c ? up : corner;
    }

    private static void Put(PixelData picture, int x, int y, byte[] line, int column, int bits, int kind, byte[] palette, byte[] clear)
    {
        // One sample as it is in the file, and as a number from 0 to 255.
        int Raw(int sample)
        {
            if (bits == 16) return line[sample * 2] << 8 | line[sample * 2 + 1];
            if (bits == 8) return line[sample];
            int bit = sample * bits;
            return line[bit / 8] >> (8 - bits - bit % 8) & ((1 << bits) - 1);
        }

        byte Byte(int raw) => bits switch { 16 => (byte)(raw >> 8), 8 => (byte)raw, _ => (byte)(raw * 255 / ((1 << bits) - 1)) };
        int Clear(int sample) => clear.Length >= sample * 2 + 2 ? clear[sample * 2] << 8 | clear[sample * 2 + 1] : -1;

        switch (kind)
        {
            case Palette:
                int index = Raw(column);
                if (index * 3 + 2 >= palette.Length) throw Broken("a pixel has an unknown color");
                picture.Set(x, y, palette[index * 3], palette[index * 3 + 1], palette[index * 3 + 2], index < clear.Length ? clear[index] : (byte)255);
                break;
            case Gray:
                int gray = Raw(column);
                picture.Set(x, y, Byte(gray), Byte(gray), Byte(gray), gray == Clear(0) ? (byte)0 : (byte)255);
                break;
            case GrayAlpha:
                byte light = Byte(Raw(column * 2));
                picture.Set(x, y, light, light, light, Byte(Raw(column * 2 + 1)));
                break;
            default:
                int first = column * (kind == Color ? 3 : 4), r = Raw(first), g = Raw(first + 1), b = Raw(first + 2);
                byte solid = kind == ColorAlpha ? Byte(Raw(first + 3)) : r == Clear(0) && g == Clear(1) && b == Clear(2) ? (byte)0 : (byte)255;
                picture.Set(x, y, Byte(r), Byte(g), Byte(b), solid);
                break;
        }
    }

    private static readonly uint[] CrcTable = [.. Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        return c;
    })];

    private static uint Crc(ReadOnlySpan<byte> bytes)
    {
        uint crc = uint.MaxValue;
        foreach (byte b in bytes) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return ~crc;
    }
}

/// <summary>Reads BMP files without compression: 1, 4, 8, 16, 24 and 32 bits for a pixel.</summary>
internal static class BmpFile
{
    private static InvalidDataException Broken(string why) => new($"The BMP file is broken: {why}.");

    public static PixelData Read(ReadOnlySpan<byte> file)
    {
        if (file.Length < 26) throw Broken("it ends too early");
        int start = BinaryPrimitives.ReadInt32LittleEndian(file[10..]), header = BinaryPrimitives.ReadInt32LittleEndian(file[14..]);
        bool old = header == 12;
        if (!old && (header < 40 || file.Length < 14 + 40)) throw Broken("the header is too short");
        if (header > file.Length - 14) throw Broken("it ends too early");
        long width = old ? BinaryPrimitives.ReadUInt16LittleEndian(file[18..]) : BinaryPrimitives.ReadInt32LittleEndian(file[18..]);
        long height = old ? BinaryPrimitives.ReadUInt16LittleEndian(file[20..]) : BinaryPrimitives.ReadInt32LittleEndian(file[22..]);
        int bits = BinaryPrimitives.ReadUInt16LittleEndian(file[(old ? 24 : 28)..]), packing = old ? 0 : BinaryPrimitives.ReadInt32LittleEndian(file[30..]);
        if (packing is not (0 or 3 or 6)) throw new InvalidDataException("This BMP file is compressed. Save it without compression, or as PNG.");
        if (bits is not (1 or 4 or 8 or 16 or 24 or 32)) throw Broken($"{bits} bits for a pixel are unknown");

        bool topDown = height < 0; // normally the last row comes first
        (int columns, int rows) = PixelData.Size(width, Math.Abs(height));
        long line = (columns * (long)bits + 31) / 32 * 4;
        if (start < 0 || start + line * rows > file.Length) throw Broken("some of the pixels are missing");

        // Which bits of a pixel are red, green, blue and alpha.
        uint red = bits == 16 ? 0x7C00u : 0xFF0000, green = bits == 16 ? 0x3E0u : 0xFF00, blue = bits == 16 ? 0x1Fu : 0xFF, alpha = 0;
        int colors = 14 + header;
        if (packing != 0)
        {
            if (file.Length < 14 + 40 + 12) throw Broken("it ends too early");
            (red, green, blue) = (Number(file, 54), Number(file, 58), Number(file, 62));
            if ((packing == 6 || header >= 56) && file.Length >= 70) alpha = Number(file, 66);
            if (header == 40) colors += packing == 6 ? 16 : 12;
        }

        PixelData picture = PixelData.Create(columns, rows);
        int entry = old ? 3 : 4;
        for (int y = 0; y < picture.Height; y++)
        {
            ReadOnlySpan<byte> row = file.Slice((int)(start + line * (topDown ? y : picture.Height - 1 - y)), (int)line);
            for (int x = 0; x < picture.Width; x++)
            {
                if (bits <= 8)
                {
                    int index = row[x * bits / 8] >> (8 - bits - x * bits % 8) & ((1 << bits) - 1), at = colors + index * entry;
                    if (at + 2 >= file.Length || at + 2 >= start) throw Broken("a pixel has an unknown color");
                    picture.Set(x, y, file[at + 2], file[at + 1], file[at]);
                }
                else if (bits == 24)
                {
                    picture.Set(x, y, row[x * 3 + 2], row[x * 3 + 1], row[x * 3]);
                }
                else
                {
                    uint pixel = bits == 16 ? BinaryPrimitives.ReadUInt16LittleEndian(row[(x * 2)..]) : BinaryPrimitives.ReadUInt32LittleEndian(row[(x * 4)..]);
                    picture.Set(x, y, Part(pixel, red), Part(pixel, green), Part(pixel, blue), alpha == 0 ? (byte)255 : Part(pixel, alpha));
                }
            }
        }

        return picture;
    }

    private static uint Number(ReadOnlySpan<byte> file, int at) => BinaryPrimitives.ReadUInt32LittleEndian(file[at..]);

    private static byte Part(uint pixel, uint mask)
    {
        if (mask == 0) return 0;
        int shift = System.Numerics.BitOperations.TrailingZeroCount(mask);
        return (byte)((ulong)((pixel & mask) >> shift) * 255 / (mask >> shift));
    }
}
