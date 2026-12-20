using System.Text;
using Xunit;

namespace Consolette.Tests;

/// <summary>
/// QR codes are read back from the picture by a decoder that shares nothing with the library: its tables are the ones of
/// the standard in another form. (The same codes were also read with the decoder of macOS.)
/// </summary>
public sealed class QrCodeTests
{
    [Fact]
    public void A_short_address_is_a_small_picture()
    {
        Shown.Is("""
            █████████████████████████
            ██ ▄▄▄▄▄ █▀▀█▄▀█ ▄▄▄▄▄ ██
            ██ █   █ █▀ ▀  █ █   █ ██
            ██ █▄▄▄█ █▄ █▄▀█ █▄▄▄█ ██
            ██▄▄▄▄▄▄▄█ ▀▄▀ █▄▄▄▄▄▄▄██
            """, new FirstRows(new QrCode("HELLO WORLD").Quiet(2), 5));
    }

    /// <summary>The data and repair bytes of "HELLO WORLD" as version 1-Q, as they are printed in many books.</summary>
    [Fact]
    public void Known_bytes()
    {
        var code = new Reader(new QrCode("HELLO WORLD"));
        Assert.Equal((1, 'Q'), (code.Version, code.Level));
        Assert.Equal([32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 168, 72, 22, 82, 217, 54, 156, 0, 46, 15, 180, 122, 16], code.Bytes);
        Assert.Equal("HELLO WORLD", code.Text);
    }

    public static TheoryData<int> Versions => [.. Enumerable.Range(1, 10)];

    /// <summary>A text that fills the code to the last byte, for every level.</summary>
    [Theory]
    [MemberData(nameof(Versions))]
    public void Every_version_and_level_can_be_read(int version)
    {
        foreach (QrLevel level in Enum.GetValues<QrLevel>())
        {
            int bytes = Reader.DataBytes(version, "LMQH"[(int)level]) - (version < 10 ? 2 : 3);
            string text = string.Concat(Enumerable.Range(0, bytes).Select(i => (char)('!' + (i * 31 + version * 7 + (int)level) % 94)));
            var code = new Reader(new QrCode(text).Level(level));
            Assert.Equal((version, "LMQH"[(int)level]), (code.Version, code.Level));
            Assert.Equal(text, code.Text);
        }
    }

    [Theory]
    [InlineData("0123456789012345")]
    [InlineData("7")]
    [InlineData("42")]
    [InlineData("AC-42 $%*+./:")]
    [InlineData("A")]
    [InlineData("https://example.com/a?b=1&c=%20#d")]
    [InlineData("čćžšđ 語 👩‍💻")]
    [InlineData("two\nlines")]
    [InlineData("")]
    public void Numbers_capitals_and_everything_else(string text) => Assert.Equal(text, new Reader(new QrCode(text)).Text);

    [Fact]
    public void Several_masks_are_used_and_a_better_level_is_free()
    {
        var masks = Enumerable.Range(0, 60).Select(i => new Reader(new QrCode($"https://example.com/{i * i}")).Mask).ToHashSet();
        Assert.True(masks.Count >= 5, string.Join(",", masks));
        Assert.Equal('H', new Reader(new QrCode("1").Level(QrLevel.Low)).Level);
    }

    [Fact]
    public void Every_look_shows_the_same_code()
    {
        var code = new QrCode("https://example.com");
        string half = Shown.Text(code, 80);
        // Two rows of ASCII are one row of half blocks.
        string[] ascii = Shown.Text(new QrCode("https://example.com").Style(QrStyles.Ascii), 80).Split('\n');
        string[] rows = half.Split('\n');
        for (int y = 0; y < rows.Length * 2 - 1; y++)
        {
            for (int x = 0; x < 33; x++)
            {
                char c = x < rows[y / 2].Length ? rows[y / 2][x] : ' ';
                bool lit = c == '█' || c == (y % 2 == 0 ? '▀' : '▄');
                Assert.Equal(lit, ascii[y].Length > 2 * x && ascii[y][2 * x] == '#');
            }
        }

        Shown.Presets<QrStyle>(typeof(QrStyles), style => new QrCode("https://example.com").Style(style).Width(76));
    }

    [Fact]
    public void In_a_narrow_window_the_edge_gets_smaller_and_then_it_says_what_it_needs()
    {
        var code = new QrCode("https://example.com");
        Assert.Equal((33, 17), code.Measure(80));
        Assert.Equal((29, 15), code.Measure(32));
        Assert.Equal((27, 14), code.Measure(28));
        Shown.Is("""
            This QR code needs 27
            columns.
            https://example.com
            """, code, 26);
        Assert.True(code.Measure(1).Width == 1);
        // In an area that is too low it does not show half a code.
        Assert.Contains("needs 14 rows", new Split("code").Show("code", code).Height(8).ToText(60));
    }

    [Fact]
    public void Too_long_is_a_clear_message()
    {
        var error = Assert.Throws<ArgumentException>(() => new QrCode(new string('x', 3000)).Print());
        Assert.Contains("3000 bytes", error.Message);
        Assert.Contains("QrLevel.Low", error.Message);
        Assert.Equal(185, new QrCode(new string('x', 2953)).Level(QrLevel.Low).Measure(400).Width);
    }

    /// <summary>The first rows of a component.</summary>
    private sealed class FirstRows(UiComponent inner, int rows) : UiComponent
    {
        public override (int Width, int Height) Measure(int availableWidth) => (inner.Measure(availableWidth).Width, rows);

        public override int RenderComponent(Rendering.ScreenBuffer buffer, int x, int y, int width, int height) => inner.RenderComponent(buffer, x, y, width, height);
    }

    /// <summary>Reads a code from its picture.</summary>
    private sealed class Reader
    {
        // Table 9 of ISO/IEC 18004: repair bytes of a block, then the blocks: how many and how many bytes of data.
        private static readonly Dictionary<(int, char), (int Repair, (int Count, int Data)[] Blocks)> Table = new()
        {
            [(1, 'L')] = (7, [(1, 19)]),
            [(1, 'M')] = (10, [(1, 16)]),
            [(1, 'Q')] = (13, [(1, 13)]),
            [(1, 'H')] = (17, [(1, 9)]),
            [(2, 'L')] = (10, [(1, 34)]),
            [(2, 'M')] = (16, [(1, 28)]),
            [(2, 'Q')] = (22, [(1, 22)]),
            [(2, 'H')] = (28, [(1, 16)]),
            [(3, 'L')] = (15, [(1, 55)]),
            [(3, 'M')] = (26, [(1, 44)]),
            [(3, 'Q')] = (18, [(2, 17)]),
            [(3, 'H')] = (22, [(2, 13)]),
            [(4, 'L')] = (20, [(1, 80)]),
            [(4, 'M')] = (18, [(2, 32)]),
            [(4, 'Q')] = (26, [(2, 24)]),
            [(4, 'H')] = (16, [(4, 9)]),
            [(5, 'L')] = (26, [(1, 108)]),
            [(5, 'M')] = (24, [(2, 43)]),
            [(5, 'Q')] = (18, [(2, 15), (2, 16)]),
            [(5, 'H')] = (22, [(2, 11), (2, 12)]),
            [(6, 'L')] = (18, [(2, 68)]),
            [(6, 'M')] = (16, [(4, 27)]),
            [(6, 'Q')] = (24, [(4, 19)]),
            [(6, 'H')] = (28, [(4, 15)]),
            [(7, 'L')] = (20, [(2, 78)]),
            [(7, 'M')] = (18, [(4, 31)]),
            [(7, 'Q')] = (18, [(2, 14), (4, 15)]),
            [(7, 'H')] = (26, [(4, 13), (1, 14)]),
            [(8, 'L')] = (24, [(2, 97)]),
            [(8, 'M')] = (22, [(2, 38), (2, 39)]),
            [(8, 'Q')] = (22, [(4, 18), (2, 19)]),
            [(8, 'H')] = (26, [(4, 14), (2, 15)]),
            [(9, 'L')] = (30, [(2, 116)]),
            [(9, 'M')] = (22, [(3, 36), (2, 37)]),
            [(9, 'Q')] = (20, [(4, 16), (4, 17)]),
            [(9, 'H')] = (24, [(4, 12), (4, 13)]),
            [(10, 'L')] = (18, [(2, 68), (2, 69)]),
            [(10, 'M')] = (26, [(4, 43), (1, 44)]),
            [(10, 'Q')] = (24, [(6, 19), (2, 20)]),
            [(10, 'H')] = (28, [(6, 15), (2, 16)]),
        };

        private static readonly int[][] Marks = [[], [6, 18], [6, 22], [6, 26], [6, 30], [6, 34], [6, 22, 38], [6, 24, 42], [6, 26, 46], [6, 28, 50]];

        public static int DataBytes(int version, char level) => Table[(version, level)].Blocks.Sum(b => b.Count * b.Data);

        private readonly bool[,] _dark;
        private readonly int _size;

        public int Version { get; }
        public char Level { get; }
        public int Mask { get; }
        public List<int> Bytes { get; } = [];
        public string Text { get; }

        public Reader(QrCode code)
        {
            // "##" is light, because the theme is dark.
            string[] rows = code.Quiet(0).Style(QrStyles.Ascii).ToText(400).Split('\n');
            _size = rows.Length;
            _dark = new bool[_size, _size];
            for (int y = 0; y < _size; y++)
            {
                for (int x = 0; x < _size; x++) _dark[x, y] = 2 * x >= rows[y].Length || rows[y][2 * x] != '#';
            }

            Version = (_size - 17) / 4;
            Assert.Equal(17 + 4 * Version, _size);
            CheckPatterns();
            (Level, Mask) = ReadFormat();
            List<int> all = ReadBytes();
            (int repair, (int Count, int Data)[] groups) = Table[(Version, Level)];
            int[] lengths = [.. groups.SelectMany(g => Enumerable.Repeat(g.Data, g.Count))];
            Assert.Equal(all.Count, lengths.Sum() + repair * lengths.Length);

            // The blocks are mixed: first byte of every block, second byte of every block ...
            var blocks = lengths.Select(_ => new List<int>()).ToArray();
            int at = 0;
            for (int i = 0; i < lengths.Max(); i++)
            {
                for (int b = 0; b < blocks.Length; b++) if (i < lengths[b]) blocks[b].Add(all[at++]);
            }

            for (int i = 0; i < repair; i++) foreach (List<int> block in blocks) block.Add(all[at++]);
            foreach (List<int> block in blocks) CheckRepair(block, repair);
            Bytes.AddRange(all);
            Text = Decode([.. blocks.SelectMany((b, i) => b.Take(lengths[i]))]);
        }

        private void CheckPatterns()
        {
            string[] corner = ["#######", "#     #", "# ### #", "# ### #", "# ### #", "#     #", "#######"];
            foreach ((int left, int top) in new[] { (0, 0), (_size - 7, 0), (0, _size - 7) })
            {
                for (int i = 0; i < 49; i++) Assert.Equal(corner[i / 7][i % 7] == '#', _dark[left + i % 7, top + i / 7]);
            }

            for (int i = 8; i < _size - 8; i++) Assert.True(_dark[i, 6] == (i % 2 == 0) && _dark[6, i] == (i % 2 == 0), $"timing line at {i}");
            Assert.True(_dark[8, _size - 8]);
            if (Version < 7) return;
            int one = 0, two = 0;
            for (int i = 17; i >= 0; i--)
            {
                one = one << 1 | (_dark[_size - 11 + i % 3, i / 3] ? 1 : 0);
                two = two << 1 | (_dark[i / 3, _size - 11 + i % 3] ? 1 : 0);
            }

            int[] known = [0x07C94, 0x085BC, 0x09A99, 0x0A4D3]; // versions 7 to 10
            Assert.Equal((known[Version - 7], known[Version - 7]), (one, two));
        }

        private (char, int) ReadFormat()
        {
            (int X, int Y)[] first = [(0, 8), (1, 8), (2, 8), (3, 8), (4, 8), (5, 8), (7, 8), (8, 8), (8, 7), (8, 5), (8, 4), (8, 3), (8, 2), (8, 1), (8, 0)];
            (int X, int Y)[] second = [.. Enumerable.Range(1, 7).Select(i => (8, _size - i)), .. Enumerable.Range(0, 8).Select(i => (_size - 8 + i, 8))];
            string one = string.Concat(first.Select(p => _dark[p.X, p.Y] ? '1' : '0')), two = string.Concat(second.Select(p => _dark[p.X, p.Y] ? '1' : '0'));
            Assert.Equal(one, two);
            // The bits of the standard for every level with mask 0 to 7.
            string[] known =
            [
                "111011111000100 111001011110011 111110110101010 111100010011101 110011000101111 110001100011000 110110001000001 110100101110110",
                "101010000010010 101000100100101 101111001111100 101101101001011 100010111111001 100000011001110 100111110010111 100101010100000",
                "011010101011111 011000001101000 011111100110001 011101000000110 010010010110100 010000110000011 010111011011010 010101111101101",
                "001011010001001 001001110111110 001110011100111 001100111010000 000011101100010 000001001010101 000110100001100 000100000111011",
            ];
            for (int level = 0; level < 4; level++)
            {
                int mask = Array.IndexOf(known[level].Split(' '), one);
                if (mask >= 0) return ("LMQH"[level], mask);
            }

            throw new InvalidOperationException($"unknown format {one}");
        }

        private bool IsPattern(int x, int y)
        {
            if (x == 6 || y == 6) return true;
            if ((x < 9 && y < 9) || (x >= _size - 8 && y < 9) || (x < 9 && y >= _size - 8)) return true;
            if (Version >= 7 && ((x >= _size - 11 && y < 6) || (y >= _size - 11 && x < 6))) return true;
            int[] marks = Marks[Version - 1];
            foreach (int cx in marks)
            {
                foreach (int cy in marks)
                {
                    bool corner = (cx == 6 && cy == 6) || (cx == 6 && cy == marks[^1]) || (cx == marks[^1] && cy == 6);
                    if (!corner && Math.Abs(x - cx) <= 2 && Math.Abs(y - cy) <= 2) return true;
                }
            }

            return false;
        }

        private List<int> ReadBytes()
        {
            Func<int, int, bool> masked = Mask switch // i is the row, j the column
            {
                0 => (i, j) => (i + j) % 2 == 0,
                1 => (i, j) => i % 2 == 0,
                2 => (i, j) => j % 3 == 0,
                3 => (i, j) => (i + j) % 3 == 0,
                4 => (i, j) => (i / 2 + j / 3) % 2 == 0,
                5 => (i, j) => i * j % 2 + i * j % 3 == 0,
                6 => (i, j) => (i * j % 2 + i * j % 3) % 2 == 0,
                _ => (i, j) => (i * j % 3 + (i + j) % 2) % 2 == 0,
            };
            var bits = new List<bool>();
            bool up = true;
            for (int right = _size - 1; right > 0; right -= 2, up = !up)
            {
                if (right == 6) right--;
                for (int step = 0; step < _size; step++)
                {
                    int y = up ? _size - 1 - step : step;
                    for (int x = right; x >= right - 1; x--) if (!IsPattern(x, y)) bits.Add(_dark[x, y] ^ masked(y, x));
                }
            }

            return [.. bits.Chunk(8).Where(b => b.Length == 8).Select(b => b.Aggregate(0, (sum, bit) => sum << 1 | (bit ? 1 : 0)))];
        }

        /// <summary>A block without an error is zero at every power of 2 (in the field of 256 numbers).</summary>
        private static void CheckRepair(List<int> block, int repair)
        {
            var power = new int[512];
            for (int i = 0, x = 1; i < 512; i++, x = x < 128 ? x << 1 : x << 1 ^ 285) power[i] = x;
            for (int r = 0; r < repair; r++)
            {
                int sum = 0;
                foreach (int b in block) sum = b ^ (sum == 0 ? 0 : power[Array.IndexOf(power, sum) + r]);
                Assert.Equal(0, sum);
            }
        }

        private string Decode(int[] data)
        {
            string bits = string.Concat(data.Select(b => Convert.ToString(b, 2).PadLeft(8, '0')));
            int at = 0;
            int Take(int count)
            {
                int value = Convert.ToInt32(bits.Substring(at, count), 2);
                at += count;
                return value;
            }

            int mode = Take(4), length = Take(mode switch { 1 => Version < 10 ? 10 : 12, 2 => Version < 10 ? 9 : 11, 4 => Version < 10 ? 8 : 16, _ => throw new InvalidOperationException($"mode {mode}") });
            var text = new StringBuilder();
            if (mode == 4) return Encoding.UTF8.GetString([.. Enumerable.Range(0, length).Select(_ => (byte)Take(8))]);
            const string Capitals = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ $%*+-./:";
            while (text.Length < length)
            {
                int left = length - text.Length;
                if (mode == 1) text.Append(Take(left >= 3 ? 10 : left == 2 ? 7 : 4).ToString().PadLeft(Math.Min(3, left), '0'));
                else if (left == 1) text.Append(Capitals[Take(6)]);
                else
                {
                    int two = Take(11);
                    text.Append(Capitals[two / 45]).Append(Capitals[two % 45]);
                }
            }

            return text.ToString();
        }
    }

    [Fact]
    public void A_very_long_text_gets_the_level_with_the_most_room()
    {
        // As much as the description says, without a setting.
        Assert.Equal(185, new QrCode(new string('x', 2953)).Measure(400).Width);
        Assert.Equal(new QrCode(new string('x', 2400)).Level(QrLevel.Low).ToText(400), new QrCode(new string('x', 2400)).ToText(400));
        Assert.Contains("2953", Assert.Throws<ArgumentException>(() => new QrCode(new string('x', 2954)).ToText(400)).Message);
        // A level that the program chose is never made worse.
        Assert.Contains("QrLevel.Low", Assert.Throws<ArgumentException>(() => new QrCode(new string('x', 2400)).Level(QrLevel.Medium).ToText(400)).Message);
    }
}
