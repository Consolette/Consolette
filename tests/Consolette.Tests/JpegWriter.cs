using System.Buffers.Binary;

namespace Consolette.Tests;

/// <summary>
/// Writes small JPEG files for the tests, in every way the reader must know. It follows the formulas of the specification word by word and
/// is slow, so it shares nothing with the reader.
/// </summary>
internal sealed class JpegWriter(int width, int height, Func<int, int, int[]> values)
{
    /// <summary>The blocks of each part beside and below each other. One entry is a gray picture.</summary>
    public (int Across, int Down)[] Parts { get; init; } = [(1, 1), (1, 1), (1, 1)];
    public string Names { get; init; } = "\x01\x02\x03\x04";
    public int? Adobe { get; init; }
    public int Restart { get; init; }
    public bool Progressive { get; init; }

    /// <summary>Every part in a scan of its own.</summary>
    public bool Apart { get; init; }

    /// <summary>The steps are larger and need 16 bits.</summary>
    public bool LongSteps { get; init; }
    public (int Turn, bool Little)? Exif { get; init; }
    public byte Kind { get; init; } = 0xC0;
    public byte Bits { get; init; } = 8;

    private readonly List<byte> _file = [];
    private long _bits;
    private int _count, _run;
    private readonly List<int> _later = []; // bits that belong behind the end of a run of empty blocks

    private static readonly int[] Order = [.. Enumerable.Range(0, 15).SelectMany(sum => Enumerable.Range(0, sum + 1)
        .Select(i => sum % 2 == 0 ? (X: i, Y: sum - i) : (X: sum - i, Y: i)).Where(at => at is { X: < 8, Y: < 8 }).Select(at => at.Y * 8 + at.X))];

    /// <summary>The numbers of a pixel as light and two hues.</summary>
    public static int[] Hues(int r, int g, int b) =>
        [(int)Math.Round(0.299 * r + 0.587 * g + 0.114 * b), (int)Math.Round(128 - 0.168736 * r - 0.331264 * g + 0.5 * b), (int)Math.Round(128 + 0.5 * r - 0.418688 * g - 0.081312 * b)];

    private int Step(int at) => (LongSteps ? 3 : 1) + (at % 8 + 2 * (at / 8)) / 4;

    public byte[] Write()
    {
        int most = Parts.Max(p => p.Across), high = Parts.Max(p => p.Down);
        _file.AddRange([0xFF, 0xD8]);
        if (Exif is { } exif) Add(0xE1, [.. "Exif\0\0"u8, .. Tiff(exif.Turn, exif.Little)]);
        Add(0xFE, "a note\xFF"u8.ToArray());
        if (Adobe is { } adobe) Add(0xEE, [.. "Adobe"u8, 0, 100, 0, 0, 0, 0, (byte)adobe]);
        Add(0xDB, [(byte)(LongSteps ? 0x10 : 0), .. Order.SelectMany(at => LongSteps ? [(byte)(Step(at) >> 8), (byte)Step(at)] : new[] { (byte)Step(at) })]);
        Add(Progressive ? (byte)0xC2 : Kind, [Bits, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, (byte)Parts.Length,
            .. Parts.SelectMany((p, i) => new[] { (byte)Names[i], (byte)(p.Across << 4 | p.Down), (byte)0 })]);
        // Two tables in one part. The second one has codes of up to 16 bits, as normal files have them.
        Add(0xC4, [0x00, .. Flat.Table, 0x10, .. Flat.Table]);
        Add(0xC4, [0x11, .. Long.Table]);
        if (Restart > 0) Add(0xDD, [(byte)(Restart >> 8), (byte)Restart]);

        int groupsX = Up(width, most * 8), groupsY = Up(height, high * 8);
        int[][][] blocks = [.. Parts.Select((p, i) => Blocks(i, p.Across, p.Down, most, high, groupsX, groupsY))];

        void Scan(int[] parts, int from, int to, int before, int shift, Action<int, int[]> block)
        {
            Add(0xDA, [(byte)parts.Length, .. parts.SelectMany(p => new[] { (byte)Names[p], (byte)(!Progressive && p == 0 ? 0x01 : 0x00) }), (byte)from, (byte)to, (byte)(before << 4 | shift)]);
            (int across, int down) = Parts[parts[0]];
            if (Parts.Length == 1) (across, down) = (1, 1); // one part alone has no groups
            bool alone = parts.Length == 1;
            int columns = alone ? Up(Up(width * across, Parts.Length == 1 ? 1 : most), 8) : groupsX, rows = alone ? Up(Up(height * down, Parts.Length == 1 ? 1 : high), 8) : groupsY;
            for (int i = 0; i < columns * rows; i++)
            {
                if (Restart > 0 && i > 0 && i % Restart == 0)
                {
                    End();
                    _file.AddRange([0xFF, (byte)(0xD0 + (i / Restart - 1) % 8)]);
                    _last.Clear();
                }

                foreach (int part in parts)
                {
                    int wide = Parts.Length == 1 ? groupsX * most : groupsX * Parts[part].Across;
                    if (alone) block(part, blocks[part][i / columns * wide + i % columns]);
                    else
                    {
                        for (int k = 0; k < Parts[part].Across * Parts[part].Down; k++)
                            block(part, blocks[part][(i / columns * Parts[part].Down + k / Parts[part].Across) * wide + i % columns * Parts[part].Across + k % Parts[part].Across]);
                    }
                }
            }

            End();
            _last.Clear();
        }

        int[] all = [.. Enumerable.Range(0, Parts.Length)];
        int[][] scans = Apart ? [.. all.Select(p => new[] { p })] : [all];
        if (!Progressive)
        {
            foreach (int[] parts in scans) Scan(parts, 0, 63, 0, 0, (part, block) => Whole(part, block, part == 0 ? Long : Flat));
        }
        else
        {
            foreach (int[] parts in scans) Scan(parts, 0, 0, 0, 1, (part, block) => First(part, block[0] >> 1));
            foreach (int part in all)
            {
                Scan([part], 1, 5, 0, 2, (_, block) => Piece(block, 1, 5, 2));
                Scan([part], 6, 63, 0, 2, (_, block) => Piece(block, 6, 63, 2));
                Scan([part], 1, 63, 2, 1, (_, block) => Finer(block, 1, 63, 1));
            }

            foreach (int[] parts in scans) Scan(parts, 0, 0, 1, 0, (_, block) => Put(block[0] & 1, 1));
            foreach (int part in all) Scan([part], 1, 63, 1, 0, (_, block) => Finer(block, 1, 63, 0));
        }

        _file.AddRange([0xFF, 0xD9]);
        return [.. _file];
    }

    private static int Up(int value, int by) => (value + by - 1) / by;

    private void Add(byte marker, byte[] body) => _file.AddRange([0xFF, marker, (byte)(body.Length + 2 >> 8), (byte)(body.Length + 2), .. body]);

    private static byte[] Tiff(int turn, bool little)
    {
        var tiff = new byte[8 + 2 + 2 * 12 + 4];
        void Short(int at, int value) { if (little) BinaryPrimitives.WriteUInt16LittleEndian(tiff.AsSpan(at), (ushort)value); else BinaryPrimitives.WriteUInt16BigEndian(tiff.AsSpan(at), (ushort)value); }
        void Long(int at, int value) { if (little) BinaryPrimitives.WriteInt32LittleEndian(tiff.AsSpan(at), value); else BinaryPrimitives.WriteInt32BigEndian(tiff.AsSpan(at), value); }
        (tiff[0], tiff[1]) = little ? ((byte)'I', (byte)'I') : ((byte)'M', (byte)'M');
        Short(2, 42);
        Long(4, 8);
        Short(8, 2);
        Short(10, 0x0110); // another entry comes first
        Short(12, 2);
        Long(14, 1);
        Short(22, 0x0112);
        Short(24, 3);
        Long(26, 1);
        Short(30, turn);
        return tiff;
    }

    // ------------------------------------------------------------------ the values of the blocks

    private int[][] Blocks(int part, int across, int down, int most, int high, int groupsX, int groupsY)
    {
        if (Parts.Length == 1) (across, down) = (most, high);
        int columns = groupsX * across, rows = groupsY * down;
        (double wide, double tall) = ((double)most / across, (double)high / down);
        double Pixel(int x, int y)
        {
            double sum = 0;
            int count = 0;
            for (int py = (int)(y * tall); py < (y + 1) * tall; py++)
            {
                for (int px = (int)(x * wide); px < (x + 1) * wide; px++, count++) sum += values(Math.Min(px, width - 1), Math.Min(py, height - 1))[part];
            }

            return sum / count;
        }

        var blocks = new int[columns * rows][];
        for (int i = 0; i < blocks.Length; i++)
        {
            var pixels = new double[64];
            for (int k = 0; k < 64; k++) pixels[k] = Pixel(i % columns * 8 + k % 8, i / columns * 8 + k / 8) - 128;
            blocks[i] = [.. Order.Select(at => (int)Math.Round(Wave(pixels, at % 8, at / 8) / Step(at)))];
        }

        return blocks;
    }

    /// <summary>The formula of the specification (A.3.3).</summary>
    private static double Wave(double[] pixels, int u, int v)
    {
        double sum = 0;
        for (int k = 0; k < 64; k++) sum += pixels[k] * Math.Cos((2 * (k % 8) + 1) * u * Math.PI / 16) * Math.Cos((2 * (k / 8) + 1) * v * Math.PI / 16);
        return sum / 4 * (u == 0 ? Math.Sqrt(0.5) : 1) * (v == 0 ? Math.Sqrt(0.5) : 1);
    }

    private readonly Dictionary<int, int> _last = [];

    private static int Size(int value) => value == 0 ? 0 : (int)Math.Log2(Math.Abs(value)) + 1;

    private void First(int part, int value)
    {
        int difference = value - _last.GetValueOrDefault(part), size = Size(difference);
        _last[part] = value;
        Code(Flat, size);
        Put(difference < 0 ? difference + (1 << size) - 1 : difference, size);
    }

    private void Whole(int part, int[] block, Codes rest)
    {
        First(part, block[0]);
        int zeros = 0;
        for (int i = 1; i < 64; i++)
        {
            if (block[i] == 0)
            {
                zeros++;
                continue;
            }

            for (; zeros > 15; zeros -= 16) Code(rest, 0xF0);
            Value(rest, zeros, block[i]);
            zeros = 0;
        }

        if (zeros > 0) Code(rest, 0);
    }

    private void Value(Codes codes, int zeros, int value)
    {
        int size = Size(value);
        Code(codes, zeros << 4 | size);
        Put(value < 0 ? value + (1 << size) - 1 : value, size);
    }

    private static int Cut(int value, int shift) => value < 0 ? -(-value >> shift) : value >> shift;

    private void Piece(int[] block, int from, int to, int shift)
    {
        int zeros = 0;
        for (int i = from; i <= to; i++)
        {
            int value = Cut(block[i], shift);
            if (value == 0)
            {
                zeros++;
                continue;
            }

            EndRun();
            for (; zeros > 15; zeros -= 16) Code(Flat, 0xF0);
            Value(Flat, zeros, value);
            zeros = 0;
        }

        if (zeros > 0) _run++;
    }

    private void Finer(int[] block, int from, int to, int shift)
    {
        int Now(int i) => Math.Abs(block[i]) >> shift;
        int last = to;
        while (last >= from && Now(last) != 1) last--;
        var more = new List<int>();
        int zeros = 0, at = from;
        for (; at <= last; at++)
        {
            int now = Now(at);
            if (now > 1) more.Add(now & 1);
            else if (now == 0 && ++zeros < 16) continue;
            else if (now == 0 || now == 1)
            {
                EndRun();
                Code(Flat, now == 0 ? 0xF0 : zeros << 4 | 1);
                if (now == 1) Put(block[at] > 0 ? 1 : 0, 1);
                foreach (int bit in more) Put(bit, 1);
                more.Clear();
                zeros = 0;
            }
        }

        if (last == to) return;
        _run++;
        for (; at <= to; at++)
        {
            if (Now(at) > 1) _later.Add(Now(at) & 1);
        }
    }

    // ------------------------------------------------------------------ bits

    /// <summary>A table of codes: how many have each length, and their values.</summary>
    private sealed class Codes
    {
        private readonly Dictionary<int, (int Code, int Size)> _all = [];

        public Codes(byte[] counts, byte[] symbols)
        {
            Table = [.. counts, .. symbols];
            for (int size = 1, code = 0, at = 0; size <= 16; size++, code <<= 1)
            {
                for (int i = 0; i < counts[size - 1]; i++) _all[symbols[at++]] = (code++, size);
            }
        }

        public byte[] Table { get; }

        public (int Code, int Size) this[int symbol] => _all[symbol];
    }

    private static readonly Codes Flat = new([0, 0, 0, 0, 0, 0, 0, 254, 2, 0, 0, 0, 0, 0, 0, 0], [.. Enumerable.Range(0, 256).Select(i => (byte)(255 - i))]);

    private static readonly Codes Long = new([0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 125],
        [.. Enumerable.Range(0, 256).Where(i => (i & 15) is > 0 and < 11 || i is 0 or 0xF0).OrderBy(i => (i >> 4) + 2 * (i & 15) - (i == 0 ? -4 : 0)).ThenBy(i => i).Select(i => (byte)i)]);

    private void Code(Codes codes, int symbol) => Put(codes[symbol].Code, codes[symbol].Size);

    private void Put(int value, int size)
    {
        for (int i = size - 1; i >= 0; i--)
        {
            _bits = _bits << 1 | (value >> i & 1L);
            if (++_count < 8) continue;
            _file.Add((byte)_bits);
            if ((byte)_bits == 0xFF) _file.Add(0);
            (_bits, _count) = (0, 0);
        }
    }

    private void EndRun()
    {
        if (_run == 0) return;
        int size = Size(_run) - 1;
        Code(Flat, size << 4);
        Put(_run - (1 << size), size);
        foreach (int bit in _later) Put(bit, 1);
        _later.Clear();
        _run = 0;
    }

    private void End()
    {
        EndRun();
        while (_count > 0) Put(1, 1);
    }
}
