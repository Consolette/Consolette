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

    internal ScreenBuffer(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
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

    /// <summary>Clears every cell to blank with the plain style.</summary>
    public void Clear() => Array.Clear(_cells);

    /// <summary>Reads the cell at (column, row). Out-of-range coordinates return the default value.</summary>
    public Cell ReadCell(int column, int row)
    {
        if ((uint)column >= (uint)_width || (uint)row >= (uint)_height) return default;
        return _cells[row * _width + column];
    }

    /// <summary>Writes a cell at (column, row). Out-of-range coordinates are ignored.</summary>
    public void WriteCell(int column, int row, char rune, UiStyle style, bool isContinuation = false)
        => WriteCell(column, row, new Rune(rune), style, isContinuation);

    public void WriteCell(int column, int row, Rune rune, UiStyle style, bool isContinuation = false)
    {
        if ((uint)column >= (uint)_width || (uint)row >= (uint)_height) return;
        _cells[row * _width + column] = new Cell { Rune = rune, Style = style, IsContinuation = isContinuation };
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
    /// Fills a rectangle with a single rune and style (used for lines and background).
    /// The rune 0 (NUL) fills with blank cells that keep the style as background.
    /// </summary>
    public void Fill(int column, int row, int width, int height, Rune rune, UiStyle style)
    {
        int x0 = Math.Max(0, column);
        int y0 = Math.Max(0, row);
        int x1 = Math.Min(_width, column + width);
        int y1 = Math.Min(_height, row + height);

        for (int y = y0; y < y1; y++)
        {
            int rowOffset = y * _width;
            for (int x = x0; x < x1; x++)
            {
                _cells[rowOffset + x] = rune.Value == 0
                    ? new Cell { Rune = new Rune(' '), Style = style, IsContinuation = false }
                    : new Cell { Rune = rune, Style = style, IsContinuation = false };
            }
        }
    }
}