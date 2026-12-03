using System.Text;
using Consolette.Style;
using Consolette.Text;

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
        return UI.PrintBuffer(this);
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
    /// across a span; avoids the per-cell bounds logic of <see cref="WriteCell"/>.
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

        // Fast path: printable ASCII (the overwhelmingly common case in tables and
        // UI labels) needs no rune enumeration, no scratch buffers and no bounds
        // check per cell: clip once, then write straight into the cell array.
        if (IsPlainText(text))
        {
            if ((uint)row >= (uint)_height) return; // clipped rows are ignored
            int start = Math.Max(0, -column);
            int limit = Math.Min(text.Length, _width - column - start);
            int idx = row * _width + column + start;
            for (int i = start; i < limit; i++)
            {
                _cells[idx++] = new Cell { Rune = new Rune(text[i]), Style = style, IsContinuation = false };
            }

            return;
        }

        List<Rune> runes = [.. text.EnumerateRunes()];
        int col = column;
        for (int idx = 0; idx < runes.Count; idx++)
        {
            var element = runes[idx];
            if (element == new Rune('\t'))
            {
                int next = (col / 8 + 1) * 8;
                while (col < next) { WriteCell(col, row, new Rune(' '), style); col++; }
                continue;
            }

            if (element.Value == 0x1B)
            {
                // Skip a CSI sequence (ESC [ parameters final-byte) so that raw escape
                // codes inside user data never corrupt the grid.
                if (idx + 1 < runes.Count && runes[idx + 1].Value == '[')
                {
                    int j = idx + 2;
                    while (j < runes.Count && (runes[j].Value is < 0x40 or > 0x7E)) j++;
                    idx = Math.Min(j, runes.Count - 1);
                }

                continue;
            }

            if (element.Value is < 32 or 0x7F) continue; // other controls: skipped

            int w = CharacterWidth.Width(element);
            if (w == 0) continue; // combining marks on their own: attach to previous cell

            if (w == 2 && col + 1 >= _width) break; // no room for a wide char: drop it

            WriteCell(col, row, element, style);
            col++;
            if (w == 2)
            {
                WriteCell(col, row, new Rune(' '), style, isContinuation: true);
                col++;
            }
        }
    }

    /// <summary>
    /// True when every character is printable ASCII, so the string can be written
    /// cell-by-cell without enumerating runes. Everything else — tabs, control
    /// characters, ESC, and any non-ASCII code point — needs the rune-based writer.
    /// </summary>
    private static bool IsPlainText(string text)
    {
        foreach (char c in text)
        {
            if (c < 0x20 || c > 0x7E) return false;
        }

        return true;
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