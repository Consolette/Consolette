namespace Consolette;

/// <summary>A small picture of single characters with colors. Row 0 is the bottom one.</summary>
internal sealed class ChartCanvas(int width, int height)
{
    /// <summary>The second cell of a wide character.</summary>
    private const char Continued = '\uffff';

    private readonly char[] _glyphs = new char[width * height];
    private readonly UiStyle[] _styles = new UiStyle[width * height];
    private readonly bool[] _data = new bool[width * height];
    private Dictionary<int, string>? _long;

    public int Width => width;

    public int Height => height;

    /// <summary>Puts a character that stands behind the data.</summary>
    public void Put(int column, int row, char glyph, UiStyle style)
    {
        if ((uint)column >= (uint)width || (uint)row >= (uint)height) return;
        _glyphs[row * width + column] = glyph;
        _styles[row * width + column] = style;
    }

    /// <summary>Puts a character that belongs to the data.</summary>
    public void Draw(int column, int row, char glyph, UiStyle style)
    {
        if ((uint)column >= (uint)width || (uint)row >= (uint)height) return;
        Put(column, row, glyph, style);
        _data[row * width + column] = true;
    }

    /// <summary>True while only the axis or a quiet line is in this cell.</summary>
    public bool IsFree(int column, int row) => !_data[row * width + column];

    /// <summary>The character of a cell, or '\0' for an empty one.</summary>
    public char GlyphAt(int column, int row) => _glyphs[row * width + column];

    /// <summary>The style of a cell.</summary>
    public UiStyle StyleAt(int column, int row) => _styles[row * width + column];

    /// <summary>Writes a text of any language. It must fit.</summary>
    public void PutText(int column, int row, string text, UiStyle style)
    {
        for (int i = 0; i < text.Length;)
        {
            int length = CharacterWidth.NextCluster(text.AsSpan(i), out int columns);
            Put(column, row, text[i], style);
            if (length > 1) (_long ??= [])[row * width + column] = text.Substring(i, length);
            for (int k = 1; k < columns; k++) Put(column + k, row, Continued, style);
            column += columns;
            i += length;
        }
    }

    /// <summary>One row of the picture as styled text.</summary>
    public Row Row(int row)
    {
        var parts = new Row();
        int start = row * width, end = start + width, from = start;
        for (int i = start; i <= end; i++)
        {
            if (i < end && _glyphs[i] == '\0') _glyphs[i] = ' ';
            if (i == from || (i < end && _styles[i] == _styles[from])) continue;
            parts.Add(new TextSegment(Text(from, i), _styles[from]));
            from = i;
        }

        return parts;
    }

    private string Text(int from, int to)
    {
        ReadOnlySpan<char> part = _glyphs.AsSpan(from, to - from);
        if (_long is null && !part.Contains(Continued)) return new string(part);
        var text = new System.Text.StringBuilder();
        for (int i = from; i < to; i++)
        {
            if (_glyphs[i] == Continued) continue;
            if (_long is not null && _long.TryGetValue(i, out string? all)) text.Append(all);
            else text.Append(_glyphs[i]);
        }

        return text.ToString();
    }
}

/// <summary>
/// Fine drawing with braille characters: every cell has 2 x 4 dots, and the dots have the same distance in both
/// directions, so a circle is round. Dot (0, 0) is at the bottom left.
/// </summary>
internal sealed class DotCanvas(int width, int height)
{
    private readonly byte[] _dots = new byte[width * height];

    // The bits of the dots in a cell, from the bottom to the top, left and right.
    private static ReadOnlySpan<byte> Left => [0x40, 0x04, 0x02, 0x01];

    private static ReadOnlySpan<byte> Right => [0x80, 0x20, 0x10, 0x08];

    public int Width => width;

    public int Height => height;

    /// <summary>Sets a dot and returns true when it is inside the picture.</summary>
    public bool Set(int x, int y)
    {
        if (x < 0 || y < 0 || x >= width * 2 || y >= height * 4) return false;
        _dots[y / 4 * width + x / 2] |= (x & 1) == 0 ? Left[y & 3] : Right[y & 3];
        return true;
    }

    /// <summary>The character of a cell, or '\0' when it has no dot.</summary>
    public char Glyph(int column, int row) => _dots[row * width + column] is var dots and > 0 ? (char)(0x2800 + dots) : '\0';

    /// <summary>Dots from one place to another.</summary>
    public void Line(double x1, double y1, double x2, double y2)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(x2 - x1), Math.Abs(y2 - y1))));
        for (int i = 0; i <= steps; i++)
            Set((int)Math.Round(x1 + (x2 - x1) * i / steps), (int)Math.Round(y1 + (y2 - y1) * i / steps));
    }
}
