using System.Text;

namespace Consolette;

/// <summary>What a cell of a banner belongs to.</summary>
internal enum BannerInk : byte
{
    None,
    Letter,

    /// <summary>The shadow or the dark side of a letter.</summary>
    Shadow,

    /// <summary>A line behind a letter.</summary>
    Edge,

    /// <summary>A character that the font does not have. It is shown in its normal size, so nothing gets lost.</summary>
    Plain,
}

/// <summary>
/// One character of a drawn banner, and what is behind it: a half block has a letter above and its shadow below. A wide character has an empty
/// text in its second column.
/// </summary>
internal readonly record struct BannerCell(string Text, BannerInk Ink, BannerInk Behind = BannerInk.None);

/// <summary>Draws one line of big text.</summary>
internal abstract class BannerPress
{
    /// <summary>The columns that the line needs.</summary>
    public abstract int Width(string line);

    /// <summary>The rows of the line, all of the same length.</summary>
    public abstract BannerCell[][] Draw(string line);

    /// <summary>True when lines need an empty row between them.</summary>
    public virtual bool Gap => true;

    protected static BannerCell[][] Empty(int rows, int columns)
    {
        var cells = new BannerCell[rows][];
        for (int y = 0; y < rows; y++)
        {
            cells[y] = new BannerCell[columns];
            Array.Fill(cells[y], new BannerCell(" ", BannerInk.None));
        }

        return cells;
    }

    /// <summary>Calls <paramref name="visit"/> for every visible character of the line.</summary>
    protected static void Each(string line, Action<string, int> visit)
    {
        for (int i = 0; i < line.Length;)
        {
            int length = CharacterWidth.NextCluster(line.AsSpan(i), out int columns);
            if (columns > 0) visit(line.Substring(i, length), columns);
            i += length;
        }
    }
}

/// <summary>A letter made of dots. Bit x of row y is the dot in column x.</summary>
internal sealed record BannerGlyph(uint[] Dots, int Width)
{
    /// <summary>The dots at the sides of every row that are empty, for letters that move closer.</summary>
    public (int Left, int Right) Edge(int row)
    {
        uint dots = Dots[row];
        return dots == 0 ? (Width, Width) : (System.Numerics.BitOperations.TrailingZeroCount(dots), Width - 32 + System.Numerics.BitOperations.LeadingZeroCount(dots));
    }
}

/// <summary>A built-in font: letters made of dots.</summary>
internal sealed class DotFont
{
    private static readonly Lazy<DotFont> LazyBig = new(() => new DotFont(Read(BannerLetters.Big, true), Read(BannerLetters.BigMarks, true), smallCapitals: true, height: 10, above: 2, below: 2, space: 4));
    private static readonly Lazy<DotFont> LazySmall = new(() => new DotFont(Read(BannerLetters.Small, false), Read(BannerLetters.SmallMarks, false), smallCapitals: false, height: 5, above: 3, below: 0, space: 2));

    // What the strong letters do not have is taken from the small ones, twice as wide.
    private static readonly Lazy<DotFont> LazyBold = new(() => new DotFont(Twice(Read(BannerLetters.Small, false)).Concat(Read(BannerLetters.Bold, false)),
        Twice(Read(BannerLetters.SmallMarks, false)), smallCapitals: false, height: 5, above: 3, below: 0, space: 3));

    private readonly Dictionary<string, BannerGlyph> _glyphs = [];
    private readonly bool _smallCapitals;

    private DotFont(IEnumerable<(string Name, uint[] Dots, int Width)> letters, IEnumerable<(string Name, uint[] Dots, int Width)> marks, bool smallCapitals, int height, int above, int below, int space)
    {
        (Height, Above, Rows) = (height, above, above + height + below);
        _smallCapitals = smallCapitals;
        foreach (var (name, dots, width) in letters) Add(name, Place(dots, above), width);
        _glyphs[" "] = new BannerGlyph(new uint[Rows], space);

        var hats = marks.ToDictionary(m => m.Name[0]);
        string marked = BannerLetters.Marked;
        for (int i = 0; i < marked.Length; i += 3) AddMarked(marked[i], _glyphs[marked[i + 1].ToString()], hats[marked[i + 2]]);
        if (_smallCapitals)
        {
            foreach (var (name, glyph) in _glyphs.ToArray())
            {
                string small = name.ToLowerInvariant();
                if (small != name && !_glyphs.ContainsKey(small)) _glyphs[small] = new BannerGlyph(Shrink(glyph.Dots, 2), glyph.Width);
            }

            // The big ß belongs to the capitals, the normal one is a small letter.
            BannerGlyph sharp = _glyphs["ß"];
            _glyphs["ẞ"] = sharp;
            _glyphs["ß"] = new BannerGlyph(Shrink(sharp.Dots, 2), sharp.Width);
            for (int i = 0; i < marked.Length; i += 3)
            {
                char small = char.ToLowerInvariant(marked[i]);
                AddMarked(small, _glyphs[marked[i + 1].ToString().ToLowerInvariant()], hats[marked[i + 2]]);
            }
        }

        string same = BannerLetters.Same;
        for (int i = 0; i < same.Length; i += 2)
        {
            _glyphs.TryAdd(same[i].ToString(), _glyphs[same[i + 1].ToString()]);
            if (char.IsLetter(same[i]) && Find(char.ToLowerInvariant(same[i + 1]).ToString()) is { } small) _glyphs.TryAdd(char.ToLowerInvariant(same[i]).ToString(), small);
        }
    }

    public static DotFont Big => LazyBig.Value;
    public static DotFont Small => LazySmall.Value;

    /// <summary>As high as the small letters, with stems of two dots.</summary>
    public static DotFont Bold => LazyBold.Value;

    /// <summary>The dots of a capital letter from top to bottom.</summary>
    public int Height { get; }

    /// <summary>The rows above the capital letters, for marks.</summary>
    public int Above { get; }

    /// <summary>All rows.</summary>
    public int Rows { get; }

    /// <summary>The letter, or null when the font does not have it.</summary>
    public BannerGlyph? Find(string character)
    {
        if (_glyphs.TryGetValue(character, out BannerGlyph? glyph)) return glyph;
        return character.Length == 1 && _glyphs.TryGetValue(character.ToUpperInvariant(), out glyph) ? glyph : null;
    }

    private void Add(string name, uint[] dots, int width) => _glyphs[name] = new BannerGlyph(dots, width);

    private uint[] Place(uint[] dots, int above)
    {
        var rows = new uint[Rows];
        for (int y = 0; y < dots.Length && y + above < Rows; y++) rows[y + above] = dots[y];
        return rows;
    }

    /// <summary>The letter without one or two rows of its stems. It keeps standing on the line.</summary>
    private uint[] Shrink(uint[] dots, int rows)
    {
        var small = (uint[])dots.Clone();
        if (rows > 1) Remove(Above + 6);
        Remove(Above + 2);
        return small;

        void Remove(int row)
        {
            for (int y = row; y > 0; y--) small[y] = small[y - 1];
        }
    }

    private void AddMarked(char name, BannerGlyph letter, (string Name, uint[] Dots, int Width) mark)
    {
        // A capital letter gives one row to its mark, so the line grows by one row and not by two.
        uint[] rows = _smallCapitals && char.IsUpper(name) ? Shrink(letter.Dots, 1) : (uint[])letter.Dots.Clone();
        int top = Array.FindIndex(rows, r => r != 0) - 1 - mark.Dots.Length;
        int width = Math.Max(letter.Width, mark.Width), letterAt = (width - letter.Width) / 2, markAt = (width - mark.Width + 1) / 2;
        for (int y = 0; y < rows.Length; y++) rows[y] <<= letterAt;
        for (int y = 0; y < mark.Dots.Length; y++) rows[Math.Max(0, top + y)] |= mark.Dots[y] << markAt;
        _glyphs[name.ToString()] = new BannerGlyph(rows, width);
    }

    /// <summary>The same letters, with every dot twice as wide.</summary>
    private static IEnumerable<(string Name, uint[] Dots, int Width)> Twice(IEnumerable<(string Name, uint[] Dots, int Width)> letters)
    {
        foreach (var (name, dots, width) in letters)
        {
            var wide = new uint[dots.Length];
            for (int y = 0; y < dots.Length; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if ((dots[y] >> x & 1) != 0) wide[y] |= 3u << x * 2;
                }
            }

            yield return (name, wide, width * 2);
        }
    }

    /// <summary>Reads the pictures: a row with names, then rows with "¦" between the letters, then an empty row.</summary>
    private static IEnumerable<(string Name, uint[] Dots, int Width)> Read(string pictures, bool halves)
    {
        foreach (string block in pictures.ReplaceLineEndings("\n").Split("\n\n"))
        {
            string[] rows = block.Split('\n');
            string[] names = rows[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string[][] parts = [.. rows.Skip(1).Select(r => r.Split('¦'))];
            for (int i = 0; i < names.Length; i++)
            {
                string[] art = [.. parts.Select(p => i < p.Length ? p[i].TrimEnd() : string.Empty)];
                int left = art.Where(a => a.Length > 0).Min(a => a.Length - a.TrimStart().Length), width = art.Max(a => a.Length) - left;
                var dots = new uint[halves ? art.Length * 2 : art.Length];
                for (int y = 0; y < art.Length; y++)
                {
                    for (int x = left; x < art[y].Length; x++)
                    {
                        uint dot = 1u << (x - left);
                        char c = art[y][x];
                        if (!halves && c == '█') dots[y] |= dot;
                        if (halves && c is '█' or '▀') dots[y * 2] |= dot;
                        if (halves && c is '█' or '▄') dots[y * 2 + 1] |= dot;
                    }
                }

                yield return (names[i], dots, width);
            }
        }
    }
}

/// <summary>Turns letters made of dots into characters.</summary>
internal sealed partial class DotPress(DotFont font, BannerShape shape, BannerSpacing spacing) : BannerPress
{
    /// <summary>The dots of a cell across and down.</summary>
    private (int Across, int Down) Dots => shape switch { BannerShape.Halves or BannerShape.Shadow or BannerShape.Slant => (1, 2), BannerShape.Braille => (2, 4), _ => (1, 1) };

    /// <summary>The columns of one dot, for the shapes that draw a dot with one or two characters.</summary>
    private int Scale => shape is BannerShape.Halves or BannerShape.Shadow or BannerShape.Slant or BannerShape.Braille or BannerShape.Depth || Narrow ? 1 : 2;

    /// <summary>One column for every dot instead of two.</summary>
    public bool Narrow { get; init; }

    public override bool Gap => shape != BannerShape.Depth && (font != DotFont.Small || Dots.Down == 1);

    private sealed record Placed(string Character, BannerGlyph? Glyph, int X, int Columns);

    private List<Placed> Place(string line, out int width)
    {
        var placed = new List<Placed>();
        int end = 0;
        int gap = Math.Max(0, 1 + (shape == BannerShape.Shadow ? Math.Min(1, Math.Abs(ShadowRight)) : 0) + spacing switch { BannerSpacing.Wide => 2, BannerSpacing.Merged => -1, _ => 0 });
        BannerGlyph? before = null;
        Each(line, (character, columns) =>
        {
            BannerGlyph? glyph = font.Find(character);
            int size = glyph?.Width ?? Math.Max(1, (columns * Dots.Across + Scale - 1) / Scale);
            int x = placed.Count == 0 ? 0 : end + gap;
            if (glyph is not null && before is not null && spacing is BannerSpacing.Close or BannerSpacing.Merged) x -= Free(before!, glyph!);
            placed.Add(new Placed(character, glyph, x, columns));
            end = x + size;
            before = character == " " ? null : glyph;
        });
        width = end;
        return placed;
    }

    /// <summary>How much closer two letters can stand until their nearest dots are as far apart as straight letters are.</summary>
    private int Free(BannerGlyph left, BannerGlyph right)
    {
        int free = Math.Min(left.Width, right.Width) - 1;
        for (int y = 0; y < font.Rows; y++)
        {
            int open = left.Edge(y).Right;
            for (int near = Math.Max(0, y - 1); near <= Math.Min(font.Rows - 1, y + 1); near++) free = Math.Min(free, open + right.Edge(near).Left);
        }

        return Math.Max(0, free);
    }

    public override int Width(string line)
    {
        List<Placed> placed = Place(line, out int dots);
        return Columns(dots, shape == BannerShape.Slant ? Extent(placed).Height : 0);
    }

    private int Columns(int dots, int height) => dots == 0 ? 0 : shape switch
    {
        BannerShape.Slant => dots + height / 2,
        BannerShape.Depth => dots + 1,
        BannerShape.Braille => (dots + 1) / 2,
        BannerShape.Outline => dots * Scale + 1,
        BannerShape.Shadow => dots + Math.Abs(ShadowRight),
        _ => dots * Scale,
    };

    /// <summary>
    /// The rows of dots that are drawn. Without marks and commas the empty rows above and below go away. A line always reaches down to its base.
    /// </summary>
    private (int Top, int Height) Extent(List<Placed> placed)
    {
        int first = font.Rows, last = -1, bottom = font.Above + font.Height;
        foreach (Placed letter in placed)
        {
            if (letter.Glyph is not { } glyph) continue;
            for (int y = 0; y < font.Rows; y++)
            {
                if (glyph.Dots[y] != 0) (first, last) = (Math.Min(first, y), Math.Max(last, y));
            }
        }

        last = Math.Max(last + 1, bottom);
        first = Math.Min(first, bottom - 1);
        if (Dots.Down > 1)
        {
            // Two dots share a character. A small letter begins with its bar in the upper half: that looks clean, and the free half below keeps
            // the lines apart. With a mark it moves down by one dot, so that the line needs only one more row.
            if (font == DotFont.Small && first >= font.Above) first = font.Above;
            else first -= first % 2;
        }

        return (first, last - first);
    }

    public override BannerCell[][] Draw(string line)
    {
        List<Placed> placed = Place(line, out int width);
        (int first, int height) = Extent(placed);
        // Which letter every dot belongs to, counted from 1.
        var dots = new int[font.Rows, Math.Max(1, width)];
        for (int i = 0; i < placed.Count; i++)
        {
            if (placed[i].Glyph is not { } glyph) continue;
            for (int y = 0; y < font.Rows; y++)
            {
                uint row = glyph.Dots[y];
                for (int x = 0; row != 0 && x < glyph.Width; x++)
                {
                    if ((row >> x & 1) != 0) dots[y, placed[i].X + x] = i + 1;
                }
            }
        }

        var picture = new Picture(dots, first, height, width);
        BannerCell[][] cells = Shape(picture, line, placed);

        int foot = Math.Clamp((font.Above + font.Height - first - 1) / Dots.Down + (shape == BannerShape.Shadow ? RowsAbove : 0), 0, cells.Length - 1);
        foreach (Placed letter in placed)
        {
            if (letter.Glyph is not null) continue;
            int column = letter.X * Scale / Dots.Across + (shape == BannerShape.Shadow ? Math.Max(0, -ShadowRight) : 0);
            if (column + letter.Columns > cells[foot].Length) continue;
            cells[foot][column] = new BannerCell(letter.Character, BannerInk.Plain);
            for (int i = 1; i < letter.Columns; i++) cells[foot][column + i] = new BannerCell(string.Empty, BannerInk.Plain);
        }

        return cells;
    }

    private readonly record struct Picture(int[,] Dots, int Top, int Height, int Width)
    {
        public int At(int x, int y) => x < 0 || y < 0 || x >= Width || y >= Height ? 0 : Dots[Top + y, x];
        public bool Has(int x, int y) => At(x, y) != 0;
    }

    private BannerCell[][] Shape(Picture dots, string line, List<Placed> placed)
    {
        int columns = Math.Max(1, Columns(dots.Width, dots.Height)), rows = (dots.Height + Dots.Down - 1) / Dots.Down;
        switch (shape)
        {
            case BannerShape.Slant: return Slant(dots, Empty(rows, columns));
            case BannerShape.Depth: return Depth(dots, Empty(rows + 1, columns));
            case BannerShape.Shadow: return Shadow(dots, Empty(rows + Math.Abs(ShadowRows), columns));
            case BannerShape.Outline: rows = dots.Height + 1; break;
        }

        BannerCell[][] cells = Empty(rows, columns);
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < columns; x++)
            {
                string? text = shape switch
                {
                    BannerShape.Halves => (dots.Has(x, y * 2), dots.Has(x, y * 2 + 1)) switch { (true, true) => "█", (true, false) => "▀", (false, true) => "▄", _ => null },
                    BannerShape.Braille => Braille(dots, x * 2, y * 4),
                    BannerShape.Outline => Outline(dots, placed, x, y),
                    _ when !dots.Has(x / Scale, y) => null,
                    BannerShape.Shades => "██▓▒░".AsSpan(Math.Clamp(dots.Top + y - font.Above, 0, 4), 1).ToString(),
                    BannerShape.Letters => placed[dots.At(x / Scale, y) - 1].Character,
                    BannerShape.Ascii => "#",
                    _ => "█",
                };
                if (text is not null) cells[y][x] = new BannerCell(text, BannerInk.Letter);
            }
        }

        return cells;
    }

    private static string? Braille(Picture dots, int x, int y)
    {
        int code = 0;
        ReadOnlySpan<int> bits = [0x01, 0x08, 0x02, 0x10, 0x04, 0x20, 0x40, 0x80];
        for (int i = 0; i < 8; i++)
        {
            if (dots.Has(x + i % 2, y + i / 2)) code |= bits[i];
        }

        return code == 0 ? null : ((char)(0x2800 + code)).ToString();
    }

    /// <summary>The line around the letters. The characters stand on the corners of the dots.</summary>
    private string? Outline(Picture dots, List<Placed> placed, int column, int row)
    {
        int x = column / Scale;
        if (column % Scale != 0) return dots.Has(x, row - 1) != dots.Has(x, row) ? "─" : null;
        bool a = dots.Has(x - 1, row - 1), b = dots.Has(x, row - 1), c = dots.Has(x - 1, row), d = dots.Has(x, row);
        (bool up, bool right, bool down, bool left) = (a != b, b != d, c != d, a != c);
        if (up && right && down && left)
        {
            // Two dots touch only with their corners. A crossing would be hard to read, so the line goes around the
            // empty dot that is further away from the middle of the letter.
            Placed letter = placed[dots.At(a ? x - 1 : x, row - 1) - 1];
            double across = x - letter.X - letter.Glyph!.Width / 2.0, rows = dots.Top + row - font.Above - font.Height / 2.0;
            bool upper = a ? rows - across < 0 : rows + across < 0;
            (up, down) = (upper, !upper);
            (right, left) = a ? (upper, !upper) : (!upper, upper);
        }

        static LineKind Line(bool yes) => yes ? LineKind.Light : LineKind.None;
        char joint = BoxLines.Joint(Line(up), Line(right), Line(down), Line(left), round: true);
        return joint == ' ' ? null : joint.ToString();
    }
}

/// <summary>Big text from a FIGlet font file.</summary>
internal sealed class FigletPress(FigletFont font, BannerSpacing spacing) : BannerPress
{
    public override bool Gap => false;

    public override int Width(string line) => Compose(line, out _)[0].Length;

    public override BannerCell[][] Draw(string line)
    {
        StringBuilder[] rows = Compose(line, out List<(int Row, int Column, string Character)> plain);
        BannerCell[][] cells = Empty(rows.Length, Math.Max(1, rows[0].Length));
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[y].Length; x++)
            {
                char c = rows[y][x];
                if (c != ' ' && c != font.HardBlank) cells[y][x] = new BannerCell(c.ToString(), BannerInk.Letter);
            }
        }

        foreach (var (row, column, character) in plain)
        {
            cells[row][column] = new BannerCell(character, BannerInk.Plain);
            for (int i = 1; i < CharacterWidth.Width(character); i++) cells[row][column + i] = new BannerCell(string.Empty, BannerInk.Plain);
        }

        return cells;
    }

    private StringBuilder[] Compose(string line, out List<(int Row, int Column, string Character)> plain)
    {
        StringBuilder[] rows = [.. Enumerable.Range(0, font.Height).Select(_ => new StringBuilder())];
        var missing = new List<(int, int, string)>();
        int before = 0;
        Each(line, (character, columns) =>
        {
            Rune.DecodeFromUtf16(character, out Rune rune, out int used);
            string[]? glyph = used == character.Length ? font.Find(rune.Value) : null;
            if (glyph is null)
            {
                missing.Add((font.Baseline - 1, rows[0].Length, character));
                foreach (StringBuilder row in rows) row.Append(font.HardBlank, columns);
                before = 0;
                return;
            }

            int width = glyph[0].Length;
            FigletFont.Join join = font.JoinFor(spacing);
            int over = before == 0 ? 0 : Overlap(rows, glyph, join, before, width);
            for (int y = 0; y < rows.Length; y++)
            {
                int start = rows[y].Length - over;
                for (int i = 0; i < over; i++)
                {
                    char left = rows[y][start + i], right = glyph[y][i];
                    rows[y][start + i] = left == ' ' ? right : right == ' ' ? left : font.Merge(left, right, join) ?? right;
                }

                rows[y].Append(glyph[y], over, width - over);
            }

            before = width;
        });
        plain = missing;
        return rows;
    }

    /// <summary>How many columns the next letter can move into the text before it.</summary>
    private int Overlap(StringBuilder[] rows, string[] glyph, FigletFont.Join join, int before, int width)
    {
        if (join.Kind == FigletFont.JoinKind.Full) return 0;
        int least = Math.Min(before, width);
        for (int y = 0; y < rows.Length; y++)
        {
            int end = rows[y].Length, right = 0;
            while (end > 0 && rows[y][end - 1] == ' ') end--;
            while (right < width && glyph[y][right] == ' ') right++;
            int free = rows[y].Length - end + right;
            if (end > 0 && right < width && join.Kind == FigletFont.JoinKind.Merged && before > 1 && width > 1
                && font.Merge(rows[y][end - 1], glyph[y][right], join) is not null) free++;
            least = Math.Min(least, free);
        }

        return least;
    }
}
