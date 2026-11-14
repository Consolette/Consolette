using System.Text;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// A data table: header, rows, footer, per-column alignment and width policy.
/// Renders into a <see cref="ScreenBuffer"/> with the library's airy visual
/// language: a bold accent header over a dim rule, no vertical bars, generous
/// column gaps. Long content wraps inside its column; fixed-width columns cut.
/// </summary>
public sealed class Table
{
    private const int MinColumnWidth = 1;
    private const int MaxColumnWidth = 80; // safety cap so one huge cell cannot eat the terminal

    private readonly List<TableColumn> _columns = [];
    private readonly List<TableRow> _rows = [];

    private const int Gap = 2;

    private bool _showFooter;
    private string? _title;
    private bool _ascii;
    private int _maxWidth;
    private string[]? _footer;

    // Layout cache: column widths depend only on content and the available width,
    // so repeated renders of an unchanged table (live screens in particular) skip
    // the O(columns x rows) measurement pass. Invalidated by every mutation.
    private TableLayout? _cachedLayout;

    private void InvalidateLayout()
    {
        _cachedLayout = null;
    }

    public Table()
    {
    }

    public Table(params string[] headers)
    {
        foreach (string header in headers)
        {
            _columns.Add(new TableColumn { Header = header });
        }
    }

    /// <summary>Defines a column: header text, alignment and width policy.</summary>
    public Table AddColumn(string header = "", TextAlignment alignment = TextAlignment.Left,
        TableColumnWidth widthMode = TableColumnWidth.Auto, int width = 0)
    {
        _columns.Add(new TableColumn { Header = header, Alignment = alignment, WidthMode = widthMode, Width = width });
        InvalidateLayout();
        return this;
    }

    /// <summary>Adds a data row. Cell values are written literally; they can never inject markup.</summary>
    public Table AddRow(params TableContent[] cells)
    {
        _rows.Add(new TableRow(cells));
        InvalidateLayout();
        return this;
    }

    /// <summary>Adds a data row from mixed content types (object overload for params ambiguity).</summary>
    public Table AddRow(object[] cells)
    {
        var contents = new TableContent[cells.Length];
        for (int i = 0; i < cells.Length; i++)
        {
            contents[i] = cells[i] switch
            {
                TableContent tc => tc,
                string s => new TableContent.PlainText(s),
                _ => throw new ArgumentException($"Cell {i} is neither string nor TableContent", nameof(cells)),
            };
        }

        return AddRow(contents);
    }

    /// <summary>Adds a data row whose cells wrap inside their columns when too wide.</summary>
    public Table AddWrappedRow(params string[] cells)
    {
        var contents = new TableContent[cells.Length];
        for (int i = 0; i < cells.Length; i++) contents[i] = new TableContent.Wrapped(cells[i]);
        return AddRow(contents);
    }

    /// <summary>Adds a data row from plain strings.</summary>
    public Table AddRow(params string[] cells)
    {
        var contents = new TableContent[cells.Length];
        for (int i = 0; i < cells.Length; i++) contents[i] = new TableContent.PlainText(cells[i]);
        return AddRow(contents);
    }

    /// <summary>Adds several rows at once (bulk path: no per-row allocation beyond the rows themselves).</summary>
    public Table AddRows(IEnumerable<string[]> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        foreach (string[] row in rows)
        {
            var contents = new TableContent[row.Length];
            for (int i = 0; i < row.Length; i++) contents[i] = new TableContent.PlainText(row[i]);
            _rows.Add(new TableRow(contents));
        }

        InvalidateLayout();
        return this;
    }

    /// <summary>Shows a footer row after the last data row.</summary>
    public Table Footer(params string[] cells)
    {
        _showFooter = true;
        _footer = [.. cells];
        InvalidateLayout();
        return this;
    }

    /// <summary>Renders the table inside a frame (box) with optional title.</summary>
    public Table WithFrame(bool framed = true)
    {
        _framed = framed;
        return this;
    }

    private bool _framed;

    /// <summary>Sets a title rendered above the header (or embedded in the frame).</summary>
    public Table Title(string title)
    {
        _title = title;
        return this;
    }

    /// <summary>Uses the ASCII glyph set (plain fallback) instead of the theme's Unicode glyphs.</summary>
    public Table WithAscii()
    {
        _ascii = true;
        return this;
    }

    /// <summary>Maximum total table width in terminal columns (default: terminal width).</summary>
    public Table MaxWidth(int maxWidth)
    {
        _maxWidth = maxWidth;
        InvalidateLayout();
        return this;
    }

    /// <summary>Renders the table into <paramref name="buffer"/> at (column, row). Returns rows used.</summary>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        theme ??= ThemeManager.Current;
        if (_columns.Count == 0) return 0;

        int available = _maxWidth > 0 ? Math.Min(_maxWidth, buffer.Width - column) : buffer.Width - column;
        if (available <= 0) return 0;

        TableLayout layout;
        if (_cachedLayout is { } cached && cached.Available == available)
        {
            layout = cached;
        }
        else
        {
            layout = ComputeLayout(available);
            _cachedLayout = layout;
        }

        if (layout.Widths.Length == 0) return 0;

        int inset = _framed ? 1 : 0;
        int contentX = column + inset;

        int rows = 0;
        if (_framed)
        {
            // Compute total height first, then draw the frame.
            int frameHeight = 2; // top/bottom borders
            if (_title is not null) frameHeight += 2;
            frameHeight += 1; // header
            frameHeight += 1; // rule
            foreach (TableRow rowCells in _rows) frameHeight += Math.Max(1, rowCells.LineCount(layout));
            if (_showFooter && _footer is not null) frameHeight += 2;

            RenderFrame(buffer, column, row, layout.TotalWidth + 2, frameHeight, theme);
            rows++;
            if (_title is not null)
            {
                buffer.WriteText(contentX + 1, row + rows, _title, theme.HeadingStyle);
                rows += 2;
            }
        }
        else if (_title is not null)
        {
            buffer.WriteText(contentX, row + rows, _title, theme.HeadingStyle);
            rows++;
            rows++;
        }

        // Header: accent + bold, one row, then a dim rule.
        RenderHeaderRow(buffer, contentX, row + rows, layout, theme);
        rows++;
        RenderRule(buffer, contentX, row + rows, layout.TotalWidth, theme.MutedStyle);
        rows++;

        foreach (TableRow rowCells in _rows)
        {
            RenderDataRow(buffer, contentX, row + rows, layout, rowCells, theme);
            rows += Math.Max(1, rowCells.LineCount(layout));
        }

        if (_showFooter && _footer is not null)
        {
            RenderRule(buffer, contentX, row + rows, layout.TotalWidth, theme.MutedStyle);
            rows++;
            RenderFooterRow(buffer, contentX, row + rows, layout, theme);
            rows++;
        }

        return rows;
    }

    private void RenderHeaderRow(ScreenBuffer buffer, int column, int row, TableLayout layout, UiTheme theme)
    {
        int x = column;
        for (int i = 0; i < _columns.Count; i++)
        {
            TableColumn col = _columns[i];
            int w = layout.Widths[i];
            StyledText.WritePadded(buffer, x, row, col.Header, theme.HeadingStyle, w, col.Alignment);
            x += w + layout.Gap;
        }
    }

    private void RenderFooterRow(ScreenBuffer buffer, int column, int row, TableLayout layout, UiTheme theme)
    {
        int x = column;
        for (int i = 0; i < _footer!.Length && i < _columns.Count; i++)
        {
            StyledText.WritePadded(buffer, x, row, _footer[i], theme.MutedStyle, layout.Widths[i], _columns[i].Alignment);
            x += layout.Widths[i] + layout.Gap;
        }
    }

    private void RenderDataRow(ScreenBuffer buffer, int column, int row, TableLayout layout, TableRow rowCells, UiTheme theme)
    {
        int x = column;
        for (int i = 0; i < _columns.Count; i++)
        {
            TableColumn col = _columns[i];
            int w = layout.Widths[i];
            TableContent content = i < rowCells.Cells.Count ? rowCells.Cells[i] : new TableContent.PlainText(string.Empty);

            // Wrapped content renders multiple lines inside the column;
            // plain content aligns within the column width.
            if (content is TableContent.Wrapped)
            {
                content.Render(buffer, x, row, w, theme);
            }
            else
            {
                RenderAligned(buffer, x, row, w, content, col.Alignment, theme);
            }

            x += w + layout.Gap;
        }
    }

    private static void RenderAligned(ScreenBuffer buffer, int x, int y, int w, TableContent content, TextAlignment alignment, UiTheme theme)
    {
        if (alignment == TextAlignment.Left)
        {
            content.Render(buffer, x, y, w, theme);
            return;
        }

        // Measure the content's natural width, then offset for center/right alignment.
        int natural = content switch
        {
            TableContent.PlainText plain => CharacterWidth.Width(plain.Value),
            TableContent.Styled styled => CharacterWidth.Width(styled.Text),
            _ => w,
        };

        int pad = alignment == TextAlignment.Center ? Math.Max(0, (w - natural) / 2) : Math.Max(0, w - natural);
        if (pad >= w)
        {
            buffer.Fill(x, y, w, 1, new Rune(' '), theme.TextStyle);
            return;
        }

        buffer.Fill(x, y, pad, 1, new Rune(' '), theme.TextStyle);
        content.Render(buffer, x + pad, y, w - pad, theme);
    }

    private void RenderFrame(ScreenBuffer buffer, int column, int row, int width, int height, UiTheme theme)
    {
        ThemeGlyphs glyphs = _ascii ? ThemeGlyphs.Ascii : theme.Glyphs;
        UiStyle style = theme.MutedStyle;
        // Corners
        buffer.WriteCell(column, row, new Rune(glyphs.TopLeft[0]), style);
        buffer.WriteCell(column + width - 1, row, new Rune(glyphs.TopRight[0]), style);
        buffer.WriteCell(column, row + height - 1, new Rune(glyphs.BottomLeft[0]), style);
        buffer.WriteCell(column + width - 1, row + height - 1, new Rune(glyphs.BottomRight[0]), style);
        // Sides
        buffer.FillRun(column + 1, row, width - 2, new Rune(glyphs.Horizontal[0]), style);
        buffer.FillRun(column + 1, row + height - 1, width - 2, new Rune(glyphs.Horizontal[0]), style);
        // Vertical sides: one cell per row.
        for (int i = row + 1; i < row + height - 1; i++)
        {
            buffer.WriteCell(column, i, new Rune(glyphs.Vertical[0]), style);
            buffer.WriteCell(column + width - 1, i, new Rune(glyphs.Vertical[0]), style);
        }
    }

    private void RenderRule(ScreenBuffer buffer, int column, int row, int totalWidth, UiStyle style)
    {
        ThemeGlyphs glyphs = _ascii ? ThemeGlyphs.Ascii : ThemeManager.Current.Glyphs;
        buffer.FillRun(column, row, Math.Min(totalWidth, buffer.Width - column), new Rune(glyphs.Horizontal[0]), style);
    }

    private TableLayout ComputeLayout(int available)
    {
        int n = _columns.Count;
        var widths = new int[n];
        var flex = new List<int>();

        // Pass 1: fixed and natural widths. Natural widths are measured in one
        // single pass over all rows (not one pass per column) so a wide table
        // does not re-measure its rows for every column.
        MeasureNaturalWidths(widths);
        int naturalTotal = 0;
        for (int i = 0; i < n; i++)
        {
            TableColumn col = _columns[i];
            if (col.WidthMode == TableColumnWidth.Fixed && col.Width > 0)
            {
                widths[i] = Math.Min(col.Width, MaxColumnWidth);
            }
            else
            {
                widths[i] = Math.Max(MinColumnWidth, widths[i]);
                if (col.WidthMode == TableColumnWidth.Flexible) flex.Add(i);
            }

            naturalTotal += widths[i];
        }

        // Pass 2: shrink to fit by reducing the widest columns first.
        int totalWithGaps = naturalTotal + Gap * (n - 1);
        if (totalWithGaps > available)
        {
            ShrinkToFit(widths, available, n);
        }
        else if (flex.Count > 0 && totalWithGaps < available)
        {
            // Pass 3: grow flexible columns to use the leftover space.
            int leftover = available - totalWithGaps;
            int per = leftover / flex.Count;
            int remainder = leftover % flex.Count;
            for (int f = 0; f < flex.Count; f++)
            {
                widths[flex[f]] = Math.Min(MaxColumnWidth, widths[flex[f]] + per + (f == 0 ? remainder : 0));
            }
        }

        int total = 0;
        for (int i = 0; i < n; i++) total += widths[i];
        return new TableLayout(widths, total + Gap * (n - 1), Gap, available);
    }

    private int[]? _widthScratch;

    /// <summary>
    /// Measures every row once and writes the maximum cell width per column into
    /// <paramref name="dest"/> (headers and footer included, capped at MaxColumnWidth).
    /// </summary>
    private void MeasureNaturalWidths(int[] dest)
    {
        Array.Clear(dest);
        int n = _columns.Count;
        _widthScratch ??= new int[n];
        int[] scratch = _widthScratch;

        foreach (TableRow row in _rows)
        {
            row.MeasureWidths(scratch);
            for (int i = 0; i < n && i < scratch.Length; i++)
            {
                if (scratch[i] > dest[i]) dest[i] = scratch[i];
            }
        }

        for (int i = 0; i < n; i++)
        {
            if (_columns[i].Header.Length > 0)
            {
                int headerWidth = CharacterWidth.Width(_columns[i].Header);
                if (headerWidth > dest[i]) dest[i] = headerWidth;
            }

            if (_showFooter && _footer is not null && i < _footer.Length)
            {
                int footerWidth = CharacterWidth.Width(_footer[i]);
                if (footerWidth > dest[i]) dest[i] = footerWidth;
            }

            dest[i] = Math.Min(dest[i], MaxColumnWidth);
        }
    }

    private static void ShrinkToFit(int[] widths, int available, int n)
    {
        int budget = available - Gap * (n - 1);
        if (budget < n) budget = n; // each column keeps 1 column; overflow will be cut

        int total = 0;
        for (int i = 0; i < n; i++) total += widths[i];
        if (total <= budget) return;

        // Reduce the widest columns first, down to MinColumnWidth, using a
        // water-filling algorithm: shrink the currently widest group together to
        // the next distinct width level. Sorting (width, columnIndex) pairs keeps
        // every column's identity, so the result can be written back in order.
        // Decrementing one column at a time instead cost O(totalWidth) iterations
        // with an O(n) scan each, which dominated wide-table renders.
        int excess = total - budget;
        if (excess <= 0) return;

        var pairs = new (int Width, int Index)[n];
        for (int i = 0; i < n; i++) pairs[i] = (widths[i], i);
        Array.Sort(pairs, static (a, b) => a.Width.CompareTo(b.Width));

        int idx = n - 1;
        while (excess > 0 && idx > 0)
        {
            int current = pairs[idx].Width;
            if (current <= MinColumnWidth) break;

            // Find the first pair at this width level.
            int firstAtLevel = idx;
            while (firstAtLevel > 0 && pairs[firstAtLevel - 1].Width == current) firstAtLevel--;
            int groupSize = idx - firstAtLevel + 1;

            // Shrink the group as a whole as far as the excess allows.
            int newLevel = Math.Max(MinColumnWidth, current - (excess + groupSize - 1) / groupSize);
            if (newLevel == current) newLevel = Math.Max(MinColumnWidth, current - 1);

            for (int i = firstAtLevel; i <= idx; i++) widths[pairs[i].Index] = newLevel;
            excess -= (current - newLevel) * groupSize;

            idx = firstAtLevel - 1;
        }

        // If everything hit MinColumnWidth and excess remains, accept the overflow
        // (the table renderer cuts content beyond the available width).
    }

}

/// <summary>Computed column layout shared by rendering and row measurement.</summary>
internal readonly struct TableLayout
{
    public int[] Widths { get; }
    public int TotalWidth { get; }
    public int Gap { get; }

    /// <summary>The available width this layout was computed for (cache key).</summary>
    public int Available { get; }

    public TableLayout(int[] widths, int totalWidth, int gap, int available)
    {
        Widths = widths;
        TotalWidth = totalWidth;
        Gap = gap;
        Available = available;
    }
}

/// <summary>One row of a <see cref="Table"/>.</summary>
public sealed class TableRow
{
    internal IReadOnlyList<TableContent> Cells { get; }

    internal TableRow(params TableContent[] cells) => Cells = cells;

    private const int MaxColumnWidth = 80; // matches Table.MaxColumnWidth

    /// <summary>Writes the display width of each cell into <paramref name="dest"/> at the same index.</summary>
    internal void MeasureWidths(Span<int> dest)
    {
        for (int i = 0; i < Cells.Count && i < dest.Length; i++)
        {
            dest[i] = Cells[i] switch
            {
                TableContent.PlainText plain => CharacterWidth.Width(plain.Value),
                TableContent.Styled styled => CharacterWidth.Width(styled.Text),
                TableContent.Wrapped wrapped => Math.Min(CharacterWidth.Width(wrapped.Text), MaxColumnWidth),
                _ => 0,
            };
        }
    }

    /// <summary>Number of screen lines this row occupies at the given column widths.</summary>
    internal int LineCount(TableLayout layout)
    {
        int lines = 1;
        for (int i = 0; i < Cells.Count && i < layout.Widths.Length; i++)
        {
            if (Cells[i] is TableContent.Wrapped wrapped)
            {
                lines = Math.Max(lines, wrapped.Lines(layout.Widths[i]).Count);
            }
        }

        return lines;
    }
}