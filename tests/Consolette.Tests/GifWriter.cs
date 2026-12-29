namespace Consolette.Tests;

/// <summary>Writes GIF files for the tests, in every way the reader must know. The codes are packed as the specification says, and it shares nothing with the reader.</summary>
internal sealed class GifWriter(int width, int height, params (byte R, byte G, byte B)[] colors)
{
    private readonly List<byte> _file = [.. "GIF89a"u8, (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), colors.Length > 0 ? (byte)(0xF0 | Bits(colors.Length) - 1) : (byte)0, 0, 0, .. Palette(colors)];

    private static int Bits(int count) => Math.Max(1, (int)Math.Ceiling(Math.Log2(count)));

    private static byte[] Palette((byte R, byte G, byte B)[] colors)
    {
        if (colors.Length == 0) return [];
        var all = new byte[3 << Bits(colors.Length)];
        for (int i = 0; i < colors.Length; i++) (all[i * 3], all[i * 3 + 1], all[i * 3 + 2]) = colors[i];
        return all;
    }

    /// <summary>It starts again: 0 for ever, else so many times more.</summary>
    public GifWriter Loop(int more = 0)
    {
        _file.AddRange([0x21, 0xFF, 11, .. "NETSCAPE2.0"u8, 3, 1, (byte)more, (byte)(more >> 8), 0]);
        return this;
    }

    public GifWriter Note(string text)
    {
        _file.AddRange([0x21, 0xFE, (byte)text.Length, .. System.Text.Encoding.ASCII.GetBytes(text), 0]);
        return this;
    }

    /// <summary>Adds a picture. The pixels are the numbers of the colors.</summary>
    public GifWriter Add(Func<int, int, int> pixel, int x = 0, int y = 0, int? wide = null, int? high = null, int pause = 10, int remove = 0, int empty = -1, bool interlaced = false, (byte, byte, byte)[]? own = null)
    {
        (int w, int h) = (wide ?? width, high ?? height);
        _file.AddRange([0x21, 0xF9, 4, (byte)(remove << 2 | (empty >= 0 ? 1 : 0)), (byte)pause, (byte)(pause >> 8), (byte)Math.Max(0, empty), 0]);
        _file.AddRange([0x2C, (byte)x, (byte)(x >> 8), (byte)y, (byte)(y >> 8), (byte)w, (byte)(w >> 8), (byte)h, (byte)(h >> 8)]);
        _file.Add((byte)((interlaced ? 0x40 : 0) | (own is null ? 0 : 0x80 | Bits(own.Length) - 1)));
        _file.AddRange(Palette(own ?? []));
        int[] rows = interlaced ? [.. new[] { (0, 8), (4, 8), (2, 4), (1, 2) }.SelectMany(pass => Enumerable.Range(0, h).Where(row => row % pass.Item2 == pass.Item1))] : [.. Enumerable.Range(0, h)];
        Pack([.. rows.SelectMany(row => Enumerable.Range(0, w).Select(column => (byte)pixel(column, row)))], Math.Max(2, Bits((own ?? colors).Length)));
        return this;
    }

    public byte[] Write() => [.. _file, 0x3B];

    private void Pack(byte[] pixels, int least)
    {
        _file.Add((byte)least);
        var packed = new List<byte>();
        (int bits, int room) = (0, 0);
        int clear = 1 << least, size = least + 1;
        void Put(int code)
        {
            bits |= code << room;
            for (room += size; room >= 8; room -= 8, bits >>= 8) packed.Add((byte)bits);
        }

        var known = new Dictionary<(int Before, byte Pixel), int>();
        Put(clear);
        int now = pixels[0], next = clear + 2;
        foreach (byte pixel in pixels.Skip(1))
        {
            if (known.TryGetValue((now, pixel), out int longer))
            {
                now = longer;
                continue;
            }

            Put(now);
            if (next < 4096)
            {
                known[(now, pixel)] = next++;
                // The reader knows each code one step later, so the numbers grow one step later too.
                if (next - 1 == 1 << size && size < 12) size++;
            }
            else
            {
                Put(clear);
                known.Clear();
                (next, size) = (clear + 2, least + 1);
            }

            now = pixel;
        }

        Put(now);
        if (next == 1 << size && size < 12) size++;
        Put(clear + 1);
        if (room > 0) packed.Add((byte)bits);
        for (int i = 0; i < packed.Count; i += 255) _file.AddRange([(byte)Math.Min(255, packed.Count - i), .. packed.Skip(i).Take(255)]);
        _file.Add(0);
    }
}
