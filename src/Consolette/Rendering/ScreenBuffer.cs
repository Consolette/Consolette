using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// An in-memory grid of terminal cells. The library renders everything into a
/// <see cref="ScreenBuffer"/> first, then diffs it against the previous frame and
/// writes only the changes to the terminal (or to an in-memory test terminal).
/// </summary>
public sealed class ScreenBuffer
{
    private Cell[] _cells;
    private int _width;
    private int _height;
    private readonly bool _growable;

    internal ScreenBuffer(int width, int height, bool growable = false)
    {
        if (width < 0 || height < 0)
        {
            throw new ArgumentOutOfRangeException(width < 0 ? nameof(width) : nameof(height));
        }

        _growable = growable;
        _width = width;
        _height = height;
        _cells = new Cell[width * height];
    }

    /// <summary>Width in terminal columns.</summary>
    public int Width => _width;

    /// <summary>Height in terminal rows.</summary>
    public int Height => _height;

    /// <summary>Total number of cells (Width * Height).</summary>
    public int Capacity => _width * _height;

    internal Cell[] Cells => _cells;

    /// <summary>Creates a new empty buffer.</summary>
    public static ScreenBuffer Create(int width, int height) => new(width, height);

    /// <summary>Creates a growable buffer that starts at 0x0 and grows as content is written.</summary>
    public static ScreenBuffer Create() => new(0, 0, growable: true);

    /// <summary>Prints the buffer content and returns the rows used.</summary>
    public int Print()
    {
        if (_width == 0 || _height == 0) return 0;
        UI.Output.WriteFrame(this);
        return Height;
    }

    /// <summary>Clears every cell to blank with the plain style.</summary>
    public void Clear()
    {
        // Array.Clear only zeroes bytes: when the buffer contains default cells that
        // is sufficient. Style.Plain is default, so a dirty buffer needs a real reset.
        Array.Clear(_cells);
    }

    /// <summary>Reads the cell at (column, row). Out-of-range coordinates return the default value.</summary>
    public Cell ReadCell(int column, int row)
    {
        if ((uint)column >= (uint)_width || (uint)row >= (uint)_height) return default;
        return _cells[row * _width + column];
    }

    /// <summary>Writes a cell at (column, row). Grows the buffer if needed.</summary>
    public void WriteCell(int column, int row, char rune, UiStyle style, bool isContinuation = false)
        => WriteCell(column, row, new Rune(rune), style, isContinuation);

    /// <summary>Writes one character. A place outside of the buffer is ignored.</summary>
    public void WriteCell(int column, int row, Rune rune, UiStyle style, bool isContinuation = false)
    {
        if (column < 0 || row < 0) return;
        // Only grow for growable buffers (created with Create() without sizes).
        if (_growable)
        {
            GrowIfNeeded(column + 1, row + 1);
        }

        if ((uint)column >= (uint)_width || (uint)row >= (uint)_height) return;
        _cells[row * _width + column] = new Cell { Rune = rune, Style = style, IsContinuation = isContinuation };
    }

    /// <summary>
    /// Makes room for (minWidth, minHeight). A row always takes exactly <see cref="Width"/> cells, so every
    /// reader of the array can use row * Width + column. Only the array itself has a reserve for more rows.
    /// </summary>
    private void GrowIfNeeded(int minWidth, int minHeight)
    {
        int width = Math.Max(_width, minWidth);
        int height = Math.Max(_height, minHeight);
        if (width == _width && height == _height) return;

        int needed = checked(width * height);
        if (width != _width || needed > _cells.Length)
        {
            int length = width == _width ? Math.Max(needed, _cells.Length * 2) : Math.Max(needed, _cells.Length);
            var cells = new Cell[length];
            for (int row = 0; row < _height; row++)
            {
                Array.Copy(_cells, row * _width, cells, row * width, _width);
            }

            _cells = cells;
        }

        _width = width;
        _height = height;
    }

    /// <summary>
    /// Writes the same rune into a horizontal run of cells, clipping at the edges.
    /// Used by table rendering where a single character (a border, a rule) repeats
    /// across a span; avoids the per-cell bounds logic of <c>WriteCell</c>.
    /// </summary>
    public void FillRun(int column, int row, int width, Rune rune, UiStyle style)
    {
        if (width <= 0 || (uint)row >= (uint)_height) return;
        int x0 = Math.Max(0, column);
        int x1 = Math.Min(_width, column + width);
        int rowOffset = row * _width;
        Cell cell = new() { Rune = rune, Style = style, IsContinuation = false };
        for (int x = x0; x < x1; x++)
        {
            _cells[rowOffset + x] = cell;
        }
    }

    /// <summary>
    /// Writes text at (column, row), clipping at the right edge.
    /// Wide characters take two columns; a wide character at the last column is dropped.
    /// Text containing control characters other than tab is written with tabs expanded and
    /// other controls skipped, so user data can never corrupt the grid.
    /// </summary>
    public void WriteText(int column, int row, string text, UiStyle style)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0) return;

        // Growable buffers grow on every write that would go out of bounds.
        // Fixed-size buffers (Create(w, h)) clip at their edges as before.
        bool growable = _growable;
        if (growable)
        {
            // Use CharacterWidth.Width, not text.Length: wide characters take 2 columns.
            int endCol = column + CharacterWidth.Width(text);
            int endRow = row + 1;
            GrowIfNeeded(endCol, endRow);
        }

        // Fast path: when every character takes one column (letters, lines, blocks: nearly
        // everything), clip once and write straight into the cell array.
        if (CharacterWidth.IsSimple(text))
        {
            if ((uint)row >= (uint)_height) return; // clipped rows are ignored
            int start = Math.Max(0, -column);
            int limit = Math.Min(text.Length, _width - column);
            if (limit <= start) return;
            Span<Cell> cells = _cells.AsSpan(row * _width + column + start, limit - start);
            var cell = new Cell { Style = style };
            for (int i = 0; i < cells.Length; i++)
            {
                cell.Rune = new Rune(text[start + i]);
                cells[i] = cell;
            }

            return;
        }

        int col = column;
        for (int i = 0; i < text.Length;)
        {
            char c = text[i];
            if (c == '\t')
            {
                int next = (col / 8 + 1) * 8;
                while (col < next) WriteCell(col++, row, new Rune(' '), style);
                i++;
                continue;
            }

            if (c == '\x1b' && i + 1 < text.Length && text[i + 1] == '[')
            {
                // Skip a CSI sequence (ESC [ parameters final-byte) so that raw escape
                // codes inside user data never corrupt the grid.
                i += 2;
                while (i < text.Length && text[i] is < '\x40' or > '\x7e') i++;
                i++;
                continue;
            }

            int length = CharacterWidth.NextCluster(text.AsSpan(i), out int width);
            if (width > 0)
            {
                if (width == 2 && col + 1 >= _width) break; // no room for a wide character: drop it
                Rune.DecodeFromUtf16(text.AsSpan(i), out Rune first, out int used);
                WriteCell(col, row, first, style);
                if (length > used && (uint)col < (uint)_width && (uint)row < (uint)_height)
                    _cells[row * _width + col].Cluster = Clusters.Number(text.Substring(i, length));
                col++;
                if (width == 2) WriteCell(col++, row, new Rune(' '), style, isContinuation: true);
            }

            i += length;
        }
    }

    /// <summary>Copies a cell as it is, with all its code points.</summary>
    internal void Put(int column, int row, in Cell cell)
    {
        if ((uint)column < (uint)_width && (uint)row < (uint)_height) _cells[row * _width + column] = cell;
    }

    /// <summary>
    /// Copies rows of another buffer to this place. Empty cells leave what is below them. With
    /// <paramref name="firstRow"/> and <paramref name="rows"/> a long content can be scrolled.
    /// </summary>
    public void Copy(ScreenBuffer source, int column, int row, int firstRow = 0, int rows = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(source);
        firstRow = Math.Max(0, firstRow);
        rows = Math.Min(rows, source.Height - firstRow);
        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < source.Width; x++)
            {
                Cell cell = source.ReadCell(x, firstRow + y);
                if (!cell.IsEmpty) Put(column + x, row + y, cell);
            }
        }
    }

    /// <summary>
    /// Fills a rectangle with a single rune and style (used for lines and background).
    /// The rune 0 (NUL) fills with blank cells that keep the style as background.
    /// </summary>
    public void Fill(int column, int row, int width, int height, Rune rune, UiStyle style)
    {
        // Fast path for blank fills (backgrounds, padding, rules of spaces):
        // clip once, then write cells straight into the array.
        if (rune.Value == 0)
        {
            int fx0 = Math.Max(0, column);
            int fy0 = Math.Max(0, row);
            int fx1 = Math.Min(_width, column + width);
            int fy1 = Math.Min(_height, row + height);
            Cell blank = new() { Rune = new Rune(' '), Style = style, IsContinuation = false };
            for (int y = fy0; y < fy1; y++)
            {
                int rowOffset = y * _width;
                for (int x = fx0; x < fx1; x++)
                {
                    _cells[rowOffset + x] = blank;
                }
            }

            return;
        }

        int x0 = Math.Max(0, column);
        int y0 = Math.Max(0, row);
        int x1 = Math.Min(_width, column + width);
        int y1 = Math.Min(_height, row + height);

        Cell fillCell = rune.Value == 0
            ? new Cell { Rune = new Rune(' '), Style = style, IsContinuation = false }
            : new Cell { Rune = rune, Style = style, IsContinuation = false };
        for (int y = y0; y < y1; y++)
        {
            int rowOffset = y * _width;
            for (int x = x0; x < x1; x++)
            {
                _cells[rowOffset + x] = fillCell;
            }
        }
    }
}
