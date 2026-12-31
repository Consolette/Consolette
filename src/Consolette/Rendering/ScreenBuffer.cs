using System.Runtime.CompilerServices;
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
    private readonly bool _sharesLinks; // with the other rows of a recording
    private HashSet<LinkTarget>? _links; // a cell has only the number of its link, so the buffer keeps the link alive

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

    private ScreenBuffer(Cell[] row, HashSet<LinkTarget> links) => (_cells, _width, _height, _links, _sharesLinks) = (row, row.Length, 1, links, true);

    /// <summary>A buffer of one row that writes into these cells. Who has the cells also keeps their links.</summary>
    internal static ScreenBuffer Over(Cell[] row, HashSet<LinkTarget> links) => new(row, links);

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

    /// <summary>Prints the buffer content.</summary>
    public void Print()
    {
        if (_width > 0 && _height > 0) UI.Output.WriteFrame(this);
    }

    /// <summary>Clears every cell to blank with the plain style.</summary>
    public void Clear()
    {
        // Array.Clear only zeroes bytes: when the buffer contains default cells that
        // is sufficient. Style.Plain is default, so a dirty buffer needs a real reset.
        Array.Clear(_cells);
        _links?.Clear();
    }

    private void Keep(LinkTarget? link)
    {
        if (link is null) return;
        _links ??= [];
        // A buffer can be written over for weeks without a Clear. So now and then the links that stand nowhere any more go away.
        if (_links.Add(link) && _links.Count > 2 * _cells.Length + 64 && !_sharesLinks) KeepOnlyShown(link);
    }

    private void KeepOnlyShown(LinkTarget newest)
    {
        var shown = new HashSet<int> { newest.Number };
        foreach (ref readonly Cell cell in _cells.AsSpan()) shown.Add(cell.LinkNumber);
        _links!.RemoveWhere(link => !shown.Contains(link.Number));
    }

    private void Keep(HashSet<LinkTarget>? links)
    {
        if (links is { Count: > 0 }) (_links ??= []).UnionWith(links);
    }

    /// <summary>Begins with the first cells of another buffer of the same width.</summary>
    internal void Start(ScreenBuffer other)
    {
        Array.Copy(other._cells, _cells, Math.Min(Capacity, other.Capacity));
        Keep(other._links);
    }

    /// <summary>Fills one row with these cells.</summary>
    internal void SetRow(int row, ReadOnlySpan<Cell> cells, HashSet<LinkTarget> links)
    {
        cells.CopyTo(_cells.AsSpan(row * _width, _width));
        Keep(links);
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
        Cell[] cells = _cells;
        int at = row * _width + column;
        if (cells[at].IsContinuation && !isContinuation) Blank(row, column); // a second half belongs to the character before it
        if (column + 1 < _width && cells[at + 1].IsContinuation) Blank(row, column + 1);
        cells[at] = new Cell { Rune = rune, Style = style, IsContinuation = isContinuation };
        Keep(style.Target);
    }

    /// <summary>Gives a cell another style, for example a link. Its character stays.</summary>
    internal void SetStyle(int column, int row, UiStyle style)
    {
        if ((uint)column >= (uint)_width || (uint)row >= (uint)_height) return;
        _cells[row * _width + column].Style = style;
        Keep(style.Target);
    }

    /// <summary>
    /// The cells from one column to another, to be written over. A wide character that would keep only one half outside of
    /// them becomes blank.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<Cell> Range(int row, int from, int to)
    {
        int start = row * _width;
        Cell[] cells = _cells;
        if (cells[start + from].IsContinuation) Blank(row, from);
        if (to < _width && cells[start + to].IsContinuation) Blank(row, to);
        return cells.AsSpan(start + from, to - from);
    }

    /// <summary>Takes the wide character at this column away. Its background stays.</summary>
    private void Blank(int row, int column)
    {
        Span<Cell> cells = _cells.AsSpan(row * _width, _width);
        int first = column, end = column + 1;
        while (first > 0 && cells[first].IsContinuation) first--;
        while (end < cells.Length && cells[end].IsContinuation) end++;
        for (int i = first; i < end; i++) cells[i] = new Cell { Rune = new Rune(' '), Style = cells[i].Style };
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
        if (x0 >= x1) return;
        Range(row, x0, x1).Fill(new Cell { Rune = rune, Style = style });
        Keep(style.Target);
    }

    /// <summary>Makes cells of a row empty again.</summary>
    internal void Erase(int column, int row, int width) => FillRun(column, row, width, default, default);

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
        Keep(style.Target);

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
            Span<Cell> cells = Range(row, column + start, column + limit);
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
                if (growable) GrowIfNeeded(next, row + 1);
                FillRun(col, row, next - col, new Rune(' '), style);
                col = next;
                i++;
                continue;
            }

            if (c == '\x1b')
            {
                // Raw codes inside user data never corrupt the grid.
                i += EscapeCodes.Length(text.AsSpan(i), out _);
                continue;
            }

            int length = CharacterWidth.NextCluster(text.AsSpan(i), out int width);
            if (width > 0)
            {
                if (growable) GrowIfNeeded(col + width, row + 1);
                else if (col + width > _width) break; // half of a wide character is never drawn
                WriteCluster(col, row, text.AsSpan(i, length), width, style);
                col += width;
            }

            i += length;
        }
    }

    /// <summary>Writes one character with all its marks. The cells behind the first one belong to it.</summary>
    private void WriteCluster(int column, int row, ReadOnlySpan<char> text, int width, UiStyle style)
    {
        if (column < 0) FillRun(column, row, width, new Rune(' '), style); // only a part of it can be seen
        if (column < 0 || column >= _width || (uint)row >= (uint)_height) return;
        Rune.DecodeFromUtf16(text, out Rune first, out int used);
        Span<Cell> cells = Range(row, column, column + width);
        cells[0] = new Cell { Rune = first, Style = style, Cluster = text.Length > used ? Clusters.Number(text[used..]) : 0 };
        for (int i = 1; i < cells.Length; i++) cells[i] = new Cell { Rune = new Rune(' '), Style = style, IsContinuation = true };
    }

    /// <summary>Copies a cell as it is, with all its code points. Both halves of a wide character have to be copied.</summary>
    internal void Put(int column, int row, in Cell cell)
    {
        if ((uint)column >= (uint)_width || (uint)row >= (uint)_height) return;
        ref Cell place = ref _cells[row * _width + column];
        place = cell;
        if (cell.LinkNumber == 0) return;
        if (LinkTarget.Of(cell.LinkNumber) is { } link) Keep(link);
        else place.Unlink();
    }

    /// <summary>
    /// Copies rows of another buffer to this place. Empty cells leave what is below them. With
    /// <paramref name="firstRow"/> and <paramref name="rows"/> a long content can be scrolled.
    /// </summary>
    public void Copy(ScreenBuffer source, int column, int row, int firstRow = 0, int rows = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(source);
        Copy(source, column, row, firstRow, rows, source.Width);
    }

    /// <summary>The same with only the first columns of the rows. Half of a wide character at an edge is left out.</summary>
    internal void Copy(ScreenBuffer source, int column, int row, int firstRow, int rows, int columns)
    {
        firstRow = Math.Max(0, firstRow);
        rows = Math.Min(rows, Math.Min(source.Height - firstRow, _height - row));
        Keep(source._links);
        int start = Math.Max(0, -column), limit = Math.Min(Math.Min(columns, source.Width), _width - column);
        for (int y = Math.Max(0, -row); y < rows; y++)
        {
            ReadOnlySpan<Cell> cells = source._cells.AsSpan((firstRow + y) * source._width, source._width);
            int x = start, end = limit;
            while (x < end && cells[x].IsContinuation) x++;
            while (end > x && end < cells.Length && cells[end].IsContinuation) end--;
            while (x < end)
            {
                int from = x;
                while (x < end && !cells[x].IsEmpty) x++;
                if (x > from) cells[from..x].CopyTo(Range(row + y, column + from, column + x));
                else x++;
            }
        }
    }

    /// <summary>
    /// Fills a rectangle with a single rune and style (used for lines and background).
    /// The rune 0 (NUL) fills with blank cells that keep the style as background.
    /// </summary>
    public void Fill(int column, int row, int width, int height, Rune rune, UiStyle style)
    {
        int x0 = Math.Max(0, column), x1 = Math.Min(_width, column + width);
        int y1 = Math.Min(_height, row + height);
        if (x0 >= x1) return;
        var cell = new Cell { Rune = rune.Value == 0 ? new Rune(' ') : rune, Style = style };
        for (int y = Math.Max(0, row); y < y1; y++) Range(y, x0, x1).Fill(cell);
        Keep(style.Target);
    }
}
