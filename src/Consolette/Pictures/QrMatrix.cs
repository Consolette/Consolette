using System.Buffers.Binary;
using System.Text;

namespace Consolette;

/// <summary>How much of a QR code can be dirty or covered. The code grows with it.</summary>
public enum QrLevel
{
    /// <summary>About 7 percent (L).</summary>
    Low,

    /// <summary>About 15 percent (M). The default.</summary>
    Medium,

    /// <summary>About 25 percent (Q).</summary>
    High,

    /// <summary>About 30 percent (H).</summary>
    Highest,
}

/// <summary>The modules of a QR code, made as ISO/IEC 18004 says: versions 1 to 40, numbers, capital letters and bytes (UTF-8).</summary>
internal sealed class QrMatrix
{
    private const int LargestVersion = 40;
    private const string Capitals = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";

    // For every level and version: the bytes for repair in one block, and the number of blocks.
    private static readonly byte[][] Repair =
    [
        [7, 10, 15, 20, 26, 18, 20, 24, 30, 18, 20, 24, 26, 30, 22, 24, 28, 30, 28, 28, 28, 28, 30, 30, 26, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [10, 16, 26, 18, 24, 16, 18, 22, 22, 26, 30, 22, 22, 24, 24, 28, 28, 26, 26, 26, 26, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28, 28],
        [13, 22, 18, 26, 18, 24, 18, 22, 20, 24, 28, 26, 24, 20, 30, 24, 28, 28, 26, 30, 28, 30, 30, 30, 30, 28, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
        [17, 28, 22, 16, 22, 28, 26, 26, 24, 28, 24, 28, 22, 24, 24, 30, 28, 28, 26, 28, 30, 24, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30, 30],
    ];

    private static readonly byte[][] Blocks =
    [
        [1, 1, 1, 1, 1, 2, 2, 2, 2, 4, 4, 4, 4, 4, 6, 6, 6, 6, 7, 8, 8, 9, 9, 10, 12, 12, 12, 13, 14, 15, 16, 17, 18, 19, 19, 20, 21, 22, 24, 25],
        [1, 1, 1, 2, 2, 4, 4, 4, 5, 5, 5, 8, 9, 9, 10, 10, 11, 13, 14, 16, 17, 17, 18, 20, 21, 23, 25, 26, 28, 29, 31, 33, 35, 37, 38, 40, 43, 45, 47, 49],
        [1, 1, 2, 2, 4, 4, 6, 6, 8, 8, 8, 10, 12, 16, 12, 17, 16, 18, 21, 20, 23, 23, 25, 27, 29, 34, 34, 35, 38, 40, 43, 45, 48, 51, 53, 56, 59, 62, 65, 68],
        [1, 1, 2, 4, 4, 4, 5, 6, 8, 8, 11, 11, 16, 16, 18, 16, 19, 21, 25, 25, 25, 34, 30, 32, 35, 37, 40, 42, 45, 48, 51, 54, 57, 60, 63, 66, 70, 74, 77, 81],
    ];

    private readonly bool[,] _dark, _fixed;

    private QrMatrix(int version, QrLevel level)
    {
        (Version, Level) = (version, level);
        Size = 17 + 4 * version;
        (_dark, _fixed) = (new bool[Size, Size], new bool[Size, Size]);
    }

    public int Version { get; }
    public QrLevel Level { get; private set; }
    public int Size { get; }
    public int Mask { get; private set; }

    /// <summary>True for a dark module. Outside of the code everything is light.</summary>
    public bool this[int x, int y] => (uint)x < (uint)Size && (uint)y < (uint)Size && _dark[x, y];

    /// <summary>Makes the smallest code for a text. If a better level needs no more room, it is used. Null: as good as the room allows.</summary>
    public static QrMatrix Encode(string text, QrLevel? wanted)
    {
        int mode = text.Length > 0 && text.All(char.IsAsciiDigit) ? 1 : text.Length > 0 && text.All(c => Capitals.Contains(c)) ? 2 : 4;
        byte[] bytes = mode == 4 ? Encoding.UTF8.GetBytes(text) : [];
        int count = mode == 4 ? bytes.Length : text.Length;
        int bits = mode switch { 1 => count / 3 * 10 + (count % 3) switch { 0 => 0, 1 => 4, _ => 7 }, 2 => count / 2 * 11 + count % 2 * 6, _ => count * 8 };

        QrLevel level = wanted ?? QrLevel.Medium;
        int version = SmallestVersion(mode, bits, level);
        if (version > LargestVersion && wanted is null) version = SmallestVersion(mode, bits, level = QrLevel.Low);
        if (version > LargestVersion)
        {
            string size = mode == 4 ? $"{count} bytes" : $"{count} characters", why = level == QrLevel.Low
                ? $"The most is {mode switch { 1 => 7089, 2 => 4296, _ => 2953 }}, with QrLevel.Low."
                : "Use a shorter text or QrLevel.Low.";
            throw new ArgumentException($"The text is too long for a QR code: {size} with the level {level}. {why}", nameof(text));
        }

        while (level < QrLevel.Highest && 4 + CountBits(mode, version) + bits <= 8 * DataBytes(version, level + 1)) level++;

        var data = new Bits();
        data.Add(mode, 4);
        data.Add(count, CountBits(mode, version));
        if (mode == 1)
        {
            for (int i = 0; i < count; i += 3)
            {
                ReadOnlySpan<char> part = text.AsSpan(i, Math.Min(3, count - i));
                data.Add(int.Parse(part, System.Globalization.CultureInfo.InvariantCulture), part.Length * 3 + 1);
            }
        }
        else if (mode == 2)
        {
            for (int i = 0; i < count; i += 2)
            {
                if (i + 1 < count) data.Add(Capitals.IndexOf(text[i]) * 45 + Capitals.IndexOf(text[i + 1]), 11);
                else data.Add(Capitals.IndexOf(text[i]), 6);
            }
        }
        else
        {
            foreach (byte b in bytes) data.Add(b, 8);
        }

        var code = new QrMatrix(version, level);
        code.DrawFixed();
        code.DrawData(Protect(data.Fill(DataBytes(version, level)), version, level));
        code.ChooseMask();
        return code;
    }

    /// <summary>The first version with enough room, or one more than there are.</summary>
    private static int SmallestVersion(int mode, int bits, QrLevel level)
    {
        int version = 1;
        while (version <= LargestVersion && 4 + CountBits(mode, version) + bits > 8 * DataBytes(version, level)) version++;
        return version;
    }

    private static int CountBits(int mode, int version)
    {
        int size = version < 10 ? 0 : version < 27 ? 1 : 2;
        return mode switch { 1 => 10 + 2 * size, 2 => 9 + 2 * size, _ => size == 0 ? 8 : 16 };
    }

    /// <summary>All bytes of a version: every module that is not part of a pattern.</summary>
    private static int AllBytes(int version)
    {
        int size = 17 + 4 * version, modules = size * size - 3 * 64 - 2 * (size - 16) - 31;
        int marks = Marks(version).Length;
        if (marks > 0) modules -= 25 * (marks * marks - 3) - 10 * (marks - 2); // two rows of marks lie on the timing lines
        if (version >= 7) modules -= 36;
        return modules / 8;
    }

    internal static int DataBytes(int version, QrLevel level) =>
        AllBytes(version) - Repair[(int)level][version - 1] * Blocks[(int)level][version - 1];

    /// <summary>The middle of the small square marks, across and down.</summary>
    internal static int[] Marks(int version)
    {
        if (version == 1) return [];
        int count = version / 7 + 2, last = 10 + 4 * version;
        // The same even distance between all of them, only the first one can be smaller.
        int step = version == 32 ? 26 : (int)Math.Ceiling((last - 6) / (2.0 * (count - 1))) * 2;
        return [6, .. Enumerable.Range(0, count - 1).Select(i => last - step * (count - 2 - i))];
    }

    // ------------------------------------------------------------------ bytes

    private sealed class Bits
    {
        private readonly List<byte> _bytes = [];
        private int _length;

        public void Add(int value, int count)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                if (_length % 8 == 0) _bytes.Add(0);
                _bytes[^1] |= (byte)((value >> i & 1) << (7 - _length % 8));
                _length++;
            }
        }

        /// <summary>Ends the text and fills up the rest.</summary>
        public byte[] Fill(int size)
        {
            Add(0, Math.Min(4, size * 8 - _length));
            for (byte pad = 236; _bytes.Count < size; pad = pad == 236 ? (byte)17 : (byte)236) _bytes.Add(pad);
            return [.. _bytes];
        }
    }

    /// <summary>Cuts the bytes into blocks, adds the bytes for repair and mixes the blocks, so that a scratch hits all of them a little.</summary>
    private static byte[] Protect(byte[] data, int version, QrLevel level)
    {
        int blocks = Blocks[(int)level][version - 1], repair = Repair[(int)level][version - 1];
        int small = data.Length / blocks, large = data.Length % blocks; // the last ones have one byte more
        var parts = new byte[blocks][];
        for (int i = 0, at = 0; i < blocks; i++)
        {
            int length = small + (i >= blocks - large ? 1 : 0);
            parts[i] = data[at..(at + length)];
            at += length;
        }

        byte[][] repairs = [.. parts.Select(p => Remainder(p, repair))];
        var all = new List<byte>(AllBytes(version));
        for (int i = 0; i <= small; i++) all.AddRange(parts.Where(p => i < p.Length).Select(p => p[i]));
        for (int i = 0; i < repair; i++) all.AddRange(repairs.Select(r => r[i]));
        return [.. all];
    }

    /// <summary>Multiplies in the field of 256 numbers that QR codes use.</summary>
    internal static int Times(int a, int b)
    {
        int product = 0;
        for (; b > 0; b >>= 1, a = a << 1 ^ (a >= 128 ? 0x11D : 0)) product ^= (b & 1) != 0 ? a : 0;
        return product;
    }

    /// <summary>The bytes for repair (Reed-Solomon): what is left when the data is divided by (x - 1)(x - 2)(x - 4)…</summary>
    internal static byte[] Remainder(byte[] data, int count)
    {
        var divisor = new int[count + 1];
        divisor[0] = 1;
        for (int i = 0, root = 1; i < count; i++, root = Times(root, 2))
        {
            for (int k = i + 1; k > 0; k--) divisor[k] ^= Times(divisor[k - 1], root);
        }

        var rest = new byte[count];
        foreach (byte b in data)
        {
            int factor = b ^ rest[0];
            for (int i = 0; i < count; i++) rest[i] = (byte)((i + 1 < count ? rest[i + 1] : 0) ^ Times(divisor[i + 1], factor));
        }

        return rest;
    }

    // ------------------------------------------------------------------ modules

    private void Set(int x, int y, bool dark)
    {
        if ((uint)x >= (uint)Size || (uint)y >= (uint)Size) return;
        (_dark[x, y], _fixed[x, y]) = (dark, true);
    }

    private void DrawFixed()
    {
        for (int i = 0; i < Size; i++)
        {
            Set(6, i, i % 2 == 0);
            Set(i, 6, i % 2 == 0);
        }

        // The three large squares with their light edge.
        foreach ((int cx, int cy) in new[] { (3, 3), (Size - 4, 3), (3, Size - 4) })
        {
            for (int y = -4; y <= 4; y++)
            {
                for (int x = -4; x <= 4; x++) Set(cx + x, cy + y, Math.Max(Math.Abs(x), Math.Abs(y)) is not (2 or 4));
            }
        }

        int[] marks = Marks(Version);
        foreach (int cx in marks)
        {
            foreach (int cy in marks)
            {
                if ((cx == 6 && cy == 6) || (cx == 6 && cy == marks[^1]) || (cx == marks[^1] && cy == 6)) continue; // there is a large square
                for (int y = -2; y <= 2; y++)
                {
                    for (int x = -2; x <= 2; x++) Set(cx + x, cy + y, Math.Max(Math.Abs(x), Math.Abs(y)) != 1);
                }
            }
        }

        DrawFormat(0); // keeps the place free
        if (Version < 7) return;
        int bits = Version << 12 | Check(Version, 12, 0x1F25);
        for (int i = 0; i < 18; i++)
        {
            Set(Size - 11 + i % 3, i / 3, (bits >> i & 1) != 0);
            Set(i / 3, Size - 11 + i % 3, (bits >> i & 1) != 0);
        }
    }

    /// <summary>The check bits of a number: what is left after a division without carry.</summary>
    private static int Check(int value, int bits, int divisor)
    {
        int rest = value << bits;
        for (int i = 31; i >= bits; i--) rest ^= (rest >> i & 1) != 0 ? divisor << (i - bits) : 0;
        return rest;
    }

    /// <summary>Level and mask as 15 bits, the first one on the left.</summary>
    internal static int Format(QrLevel level, int mask)
    {
        int value = level switch { QrLevel.Low => 1, QrLevel.Medium => 0, QrLevel.High => 3, _ => 2 } << 3 | mask;
        return (value << 10 | Check(value, 10, 0x537)) ^ 0x5412;
    }

    private void DrawFormat(int mask)
    {
        int bits = Format(Level, mask);
        for (int i = 0; i < 15; i++)
        {
            bool dark = (bits >> i & 1) != 0;
            // Once around the upper left square, once beside the two others.
            if (i < 6) Set(8, i, dark);
            else if (i < 8) Set(8, i + 1, dark);
            else if (i == 8) Set(7, 8, dark);
            else Set(14 - i, 8, dark);
            if (i < 8) Set(Size - 1 - i, 8, dark);
            else Set(8, Size - 15 + i, dark);
        }

        Set(8, Size - 8, true);
    }

    private void DrawData(byte[] bytes)
    {
        int bit = 0;
        // In pairs of columns from the right, up and down in turns. The column of the timing line is left out.
        for (int right = Size - 1; right > 0; right -= 2)
        {
            if (right == 6) right = 5;
            bool up = (right + 1 & 2) == 0;
            for (int i = 0; i < Size; i++)
            {
                int y = up ? Size - 1 - i : i;
                for (int x = right; x > right - 2; x--)
                {
                    if (_fixed[x, y] || bit >= bytes.Length * 8) continue;
                    _dark[x, y] = (bytes[bit / 8] >> (7 - bit % 8) & 1) != 0;
                    bit++;
                }
            }
        }
    }

    internal static bool IsMasked(int mask, int x, int y) => mask switch
    {
        0 => (x + y) % 2 == 0,
        1 => y % 2 == 0,
        2 => x % 3 == 0,
        3 => (x + y) % 3 == 0,
        4 => (x / 3 + y / 2) % 2 == 0,
        5 => x * y % 2 + x * y % 3 == 0,
        6 => (x * y % 2 + x * y % 3) % 2 == 0,
        _ => ((x + y) % 2 + x * y % 3) % 2 == 0,
    };

    private void ApplyMask(int mask)
    {
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++) _dark[x, y] ^= !_fixed[x, y] && IsMasked(mask, x, y);
        }
    }

    /// <summary>Tries all eight patterns and keeps the one that is easiest to read.</summary>
    private void ChooseMask()
    {
        int least = int.MaxValue;
        for (int mask = 0; mask < 8; mask++)
        {
            ApplyMask(mask);
            DrawFormat(mask);
            int points = Points();
            if (points < least) (least, Mask) = (points, mask);
            ApplyMask(mask); // takes it away again
        }

        ApplyMask(Mask);
        DrawFormat(Mask);
    }

    /// <summary>Bad points for what confuses a camera: long lines, large squares, false corners, too much of one color.</summary>
    private int Points()
    {
        int points = 0, dark = 0;
        for (int way = 0; way < 2; way++)
        {
            for (int row = 0; row < Size; row++)
            {
                int run = 0, last = 0; // last: the 11 modules before, as bits
                bool before = false;
                for (int i = 0; i < Size; i++)
                {
                    bool now = way == 0 ? _dark[i, row] : _dark[row, i];
                    run = i > 0 && now == before ? run + 1 : 1;
                    points += run == 5 ? 3 : run > 5 ? 1 : 0;
                    before = now;
                    last = (last << 1 | (now ? 1 : 0)) & 0x7FF;
                    if (i >= 10 && last is 0b10111010000 or 0b00001011101) points += 40;
                }
            }
        }

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                bool now = _dark[x, y];
                dark += now ? 1 : 0;
                if (x > 0 && y > 0 && now == _dark[x - 1, y] && now == _dark[x, y - 1] && now == _dark[x - 1, y - 1]) points += 3;
            }
        }

        int all = Size * Size;
        return points + Math.Abs(dark * 20 - all * 10) / all * 10;
    }
}
