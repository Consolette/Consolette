using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Draws the characters of a <see cref="UiDrawing"/>. The upper left character is (0, 0). There is no edge to take care of: what
/// is outside is left out, a text that is too long ends with "…", and the picture gets as many rows as are drawn.
/// Lines and boxes that meet get the right corners by themselves.
/// </summary>
public sealed class Pen
{
    /// <summary>A picture with more rows is a mistake in the calculation, and it must not fill the memory.</summary>
    private const int MostRows = 10_000;

    private readonly UiTheme _theme;

    /// <summary>Which lines end in a cell, two bits for each side, for the cells that are lines.</summary>
    private readonly List<byte[]?> _lines;

    /// <summary>Where the part of this pen begins in the picture.</summary>
    private readonly int _left, _top;

    internal Pen(int width, UiTheme theme) => (_theme, Width, _lines, Cells) = (theme, width, [], new ScreenBuffer(width, 0, growable: true));

    private Pen(Pen whole, int left, int top, int width) =>
        (_theme, _lines, Cells, _left, _top, Width) = (whole._theme, whole._lines, whole.Cells, whole._left + left, whole._top + top, width);

    internal ScreenBuffer Cells { get; }

    /// <summary>The columns that there are. The picture can use fewer.</summary>
    public int Width { get; }

    /// <summary>
    /// A pen for a part of the picture, for example for the inside of a box: <c>pen.Part(2, 1, pen.Width - 4)</c>. It counts from its own
    /// corner, and what it writes ends at its own edge.
    /// </summary>
    public Pen Part(int x, int y, int columns)
    {
        int left = Math.Clamp(x, 0, Width);
        return new Pen(this, left, Math.Max(0, y), Math.Clamp(columns, 0, Width - left));
    }

    // ------------------------------------------------------------------ texts

    /// <summary>Writes a text, or one with colors: <c>pen.Text(2, 0, UI.Line("Load ").Accent("72%"))</c>. "\n" goes on in the next row.</summary>
    public Pen Text(int x, int y, StyledLine text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Write(x, y, text.Row(_theme, _theme.TextStyle));
    }

    /// <summary>Writes a text in a color of the theme.</summary>
    public Pen Text(int x, int y, StyledLine text, Tone tone) => Text(x, y, text, tone.Style(_theme));

    /// <summary>Writes a text in this style. A color is a style too.</summary>
    public Pen Text(int x, int y, StyledLine text, UiStyle style)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Write(x, y, text.Row(_theme, style));
    }

    // ------------------------------------------------------------------ lines and areas

    /// <summary>Draws a line to the right. Without a color it has the color of all lines.</summary>
    public Pen Across(int x, int y, int columns, Ink? ink = null, LineKind kind = LineKind.Light)
    {
        for (int i = Math.Max(0, -x), end = Math.Min(columns, Width - x); i < end; i++)
            Line(x + i, y, default, i < columns - 1 ? kind : default, default, i > 0 ? kind : default, BoxLines.Horizontal(kind), Color(ink, i, 0, columns, 1));
        return this;
    }

    /// <summary>Draws a line down. Without a color it has the color of all lines.</summary>
    public Pen Down(int x, int y, int rows, Ink? ink = null, LineKind kind = LineKind.Light)
    {
        for (int i = Math.Max(0, -y), end = Math.Min(rows, MostRows - _top - y); i < end; i++)
            Line(x, y + i, i > 0 ? kind : default, default, i < rows - 1 ? kind : default, default, BoxLines.Vertical(kind), Color(ink, 0, i, 1, rows));
        return this;
    }

    /// <summary>Draws a frame in any look of <see cref="PaneStyles"/>. What is inside stays.</summary>
    public Pen Box(int x, int y, int columns, int rows, Ink? ink = null, PaneStyle? style = null)
    {
        style ??= PaneStyles.Rounded;
        if (columns < 1 || rows < 1) return this;
        if (style.Filled) Paint(x, y, columns, rows, _theme.Surface);
        if (ink is null && style.Gradient) ink = _theme.Gradient;
        if (ink is null && style.BorderTone is { } tone) ink = tone;
        bool top = (style.Sides & PaneSides.Top) != 0, bottom = (style.Sides & PaneSides.Bottom) != 0 && rows > 1;
        bool left = (style.Sides & PaneSides.Left) != 0, right = (style.Sides & PaneSides.Right) != 0 && columns > 1;
        for (int row = Math.Max(0, -y), end = Math.Min(rows, MostRows - _top - y); row < end; row++)
        {
            bool first = row == 0 && top, last = row == rows - 1 && bottom;
            if (left) Edge(0, row, first ? style.TopLeft : last ? style.BottomLeft : style.Vertical);
            if (right) Edge(columns - 1, row, first ? style.TopRight : last ? style.BottomRight : style.Right ?? style.Vertical);
            if (!first && !last) continue;
            char line = first ? style.Horizontal : style.Bottom ?? style.Horizontal;
            for (int i = left ? 1 : 0; i < Math.Min(columns - (right ? 1 : 0), Width - x); i++) Edge(i, row, line);
        }

        return this;

        void Edge(int column, int row, char sign)
        {
            if (sign == ' ') return;
            (int up, int to, int down, int from) = BoxLines.Arms(sign) ?? default;
            Line(x + column, y + row, Kind(up), Kind(to), Kind(down), Kind(from), sign, Color(ink, column, row, columns, rows));
        }
    }

    /// <summary>Repeats a character: a bar, a pattern, or a blank to clear something. A <see cref="Gradient"/> flows through the area.</summary>
    public Pen Fill(int x, int y, int columns, int rows, char sign = '█', Ink ink = default)
    {
        int wide = CharacterWidth.Width(sign.ToString());
        if (wide != 1) throw new ArgumentException("Fill needs a character that is one column wide.", nameof(sign));
        for (int row = Math.Max(0, -y), end = Math.Min(rows, MostRows - _top - y); row < end; row++)
        {
            for (int i = Math.Max(0, -x); i < Math.Min(columns, Width - x); i++)
                Put(x + i, y + row, new Rune(sign), sign == ' ' ? default : UiStyle.Plain.Color(Color(ink, i, row, columns, rows)), wide);
        }

        return this;
    }

    /// <summary>Colors the background of an area. What is written there afterwards keeps it.</summary>
    public Pen Paint(int x, int y, int columns, int rows, Ink ink = default)
    {
        for (int row = Math.Max(0, -y), end = Math.Min(rows, MostRows - _top - y); row < end; row++)
        {
            for (int i = Math.Max(0, -x); i < Math.Min(columns, Width - x); i++)
            {
                Cell cell = Cells.ReadCell(_left + x + i, _top + y + row);
                if (cell.Rune.Value == 0) cell.Rune = new Rune(' ');
                cell.Style = cell.Style.On(Color(ink, i, row, columns, rows));
                Grow(_top + y + row);
                Cells.Put(_left + x + i, _top + y + row, cell);
            }
        }

        return this;
    }

    /// <summary>Puts any other component at this place, in at most so many columns.</summary>
    public Pen Show(int x, int y, UiComponent component, int columns = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(component);
        columns = Math.Min(columns, Width - Math.Max(0, x));
        if (columns < 1) return this;
        List<Row> rows = component.RowsFor(columns);
        for (int i = 0; i < rows.Count; i++) Write(x, y + i, rows[i]);
        return this;
    }

    // ------------------------------------------------------------------ cells

    /// <summary>The color of one place of a shape: a line without a color has the one of all lines.</summary>
    private UiColor Color(Ink? ink, int column, int row, int columns, int rows) =>
        ink is { } own ? own.At((column + row) / (double)Math.Max(1, columns + rows - 2), _theme) : _theme.Border;

    private static LineKind Kind(int weight) => weight switch { 0 => LineKind.None, 2 => LineKind.Heavy, 3 => LineKind.Double, _ => LineKind.Light };

    private static int Bits(LineKind kind) => kind switch { LineKind.None => 0, LineKind.Heavy => 2, LineKind.Double => 3, _ => 1 };

    /// <summary>One cell of a line. When another line is there already, both get a common corner or crossing.</summary>
    private void Line(int x, int y, LineKind up, LineKind right, LineKind down, LineKind left, char sign, UiColor color)
    {
        if (!Has(x, y)) return;
        int own = Bits(up) << 6 | Bits(right) << 4 | Bits(down) << 2 | Bits(left);
        (int column, int row) = (_left + x, _top + y);
        int there = _lines.Count > row && _lines[row] is { } line ? line[column] : 0, both = there;
        for (int side = 0; side < 8; side += 2)
        {
            if ((own >> side & 3) != 0) both = both & ~(3 << side) | own & 3 << side;
        }

        if (there != 0 && both != own) sign = BoxLines.Joint(Kind(both >> 6), Kind(both >> 4 & 3), Kind(both >> 2 & 3), Kind(both & 3));
        Put(x, y, new Rune(sign), color, 1);
        while (_lines.Count <= row) _lines.Add(null);
        (_lines[row] ??= new byte[Cells.Width])[column] = (byte)both;
    }

    private Pen Write(int x, int y, Row row)
    {
        int from = x, room = Width - x;
        bool cut = !row.Exists(part => part.Text.Contains('\n')) && row.Columns() > room;
        foreach (TextSegment part in cut ? row.Cut(room) : row)
        {
            string text = RowKit.Clean(part.Text);
            for (int i = 0; i < text.Length;)
            {
                char c = text[i];
                if (c is '\n' or '\t')
                {
                    if (c == '\n') (x, y) = (from, y + 1);
                    else x += 4 - (x - from) % 4;
                    i++;
                    continue;
                }

                int length = CharacterWidth.NextCluster(text.AsSpan(i), out int columns);
                if (columns > 0 && x >= 0 && x + columns <= Width && Has(x, y))
                {
                    Rune.DecodeFromUtf16(text.AsSpan(i), out Rune rune, out int used);
                    Put(x, y, rune, part.Style, columns, length > used ? text.Substring(i, length) : null);
                }

                x += columns;
                i += length;
            }
        }

        return this;
    }

    private bool Has(int x, int y) => (uint)x < (uint)Width && y >= 0 && _top + (long)y < MostRows;

    /// <summary>Makes sure that the row exists.</summary>
    private void Grow(int y)
    {
        if (y >= Cells.Height) Cells.WriteCell(0, y, default(Rune), default);
    }

    /// <summary>Writes one character. The background stays, and half of a wide character never stays behind.</summary>
    private void Put(int x, int y, Rune rune, UiStyle style, int columns, string? cluster = null)
    {
        if (!Has(x, y)) return;
        (x, y) = (_left + x, _top + y);
        Grow(y);
        if (Cells.ReadCell(x, y) is { IsContinuation: true } half) Cells.WriteCell(x - 1, y, ' ', half.Style);
        if (Cells.ReadCell(x + columns, y) is { IsContinuation: true } other) Cells.WriteCell(x + columns, y, ' ', other.Style);
        if (style.Background.Kind == ColorKind.None) style = style.On(Cells.ReadCell(x, y).Style.Background);
        if (cluster is null) Cells.WriteCell(x, y, rune, style);
        else Cells.WriteText(x, y, cluster, style);
        if (columns == 2) Cells.WriteCell(x + 1, y, ' ', style, isContinuation: true);
        if (_lines.Count <= y || _lines[y] is not { } line) return;
        for (int i = 0; i < columns; i++) line[x + i] = 0;
    }
}
