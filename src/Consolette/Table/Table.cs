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
        return this;
    }

    /// <summary>Adds a data row. Cell values are written literally; they can never inject markup.</summary>
    public Table AddRow(params TableContent[] cells)
    {
        _rows.Add(new TableRow(cells));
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
            AddRow(row);
        }

        return this;
    }

    /// <summary>Shows a footer row after the last data row.</summary>
    public Table Footer(params string[] cells)
    {
        _showFooter = true;
        _footer = [.. cells];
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

        var layout = ComputeLayout(available);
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
        for (int i = 1; i < width - 1; i++)
        {
            buffer.WriteCell(column + i, row, new Rune(glyphs.Horizontal[0]), style);
            buffer.WriteCell(column + i, row + height - 1, new Rune(glyphs.Horizontal[0]), style);
        }

        for (int i = 1; i < height - 1; i++)
        {
            buffer.WriteCell(column, row + i, new Rune(glyphs.Vertical[0]), style);
            buffer.WriteCell(column + width - 1, row + i, new Rune(glyphs.Vertical[0]), style);
        }
    }

    private void RenderRule(ScreenBuffer buffer, int column, int row, int totalWidth, UiStyle style)
    {
        ThemeGlyphs glyphs = _ascii ? ThemeGlyphs.Ascii : ThemeManager.Current.Glyphs;
        buffer.Fill(column, row, Math.Min(totalWidth, buffer.Width - column), 1, new Rune(glyphs.Horizontal[0]), style);
    }

    private TableLayout ComputeLayout(int available)
    {
        int n = _columns.Count;
        var widths = new int[n];
        var flex = new List<int>();

        // Pass 1: fixed and natural widths.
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
                int natural = NaturalWidth(i);
                widths[i] = Math.Max(MinColumnWidth, natural);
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
        return new TableLayout(widths, total + Gap * (n - 1), Gap);
    }

    private int NaturalWidth(int columnIndex)
    {
        int max = 0;
        foreach (TableRow row in _rows)
        {
            if (columnIndex < row.Cells.Count)
            {
                TableContent content = row.Cells[columnIndex];
                int width = content switch
                {
                    TableContent.PlainText plain => CharacterWidth.Width(plain.Value),
                    TableContent.Styled styled => CharacterWidth.Width(styled.Text),
                    TableContent.Wrapped wrapped => Math.Min(CharacterWidth.Width(wrapped.Text), MaxColumnWidth),
                    _ => 0,
                };
                max = Math.Max(max, width);
            }
        }

        if (_columns[columnIndex].Header.Length > 0)
        {
            max = Math.Max(max, CharacterWidth.Width(_columns[columnIndex].Header));
        }

        // Include footer width if footer is shown
        if (_showFooter && _footer is not null && columnIndex < _footer.Length)
        {
            max = Math.Max(max, CharacterWidth.Width(_footer[columnIndex]));
        }

        return Math.Min(max, MaxColumnWidth);
    }

    private static void ShrinkToFit(int[] widths, int available, int n)
    {
        int budget = available - Gap * (n - 1);
        if (budget < n) budget = n; // each column keeps 1 column; overflow will be cut

        // Reduce the columns with the largest width first, down to MinColumnWidth.
        while (true)
        {
            int total = 0;
            for (int i = 0; i < n; i++) total += widths[i];
            if (total <= budget) break;

            int widest = -1;
            for (int i = 0; i < n; i++)
            {
                if (widths[i] > MinColumnWidth && (widest < 0 || widths[i] > widths[widest])) widest = i;
            }

            if (widest < 0) break;
            widths[widest]--;
        }
    }

}

/// <summary>Computed column layout shared by rendering and row measurement.</summary>
internal readonly struct TableLayout
{
    public int[] Widths { get; }
    public int TotalWidth { get; }
    public int Gap { get; }

    public TableLayout(int[] widths, int totalWidth, int gap)
    {
        Widths = widths;
        TotalWidth = totalWidth;
        Gap = gap;
    }
}

/// <summary>One row of a <see cref="Table"/>.</summary>
public sealed class TableRow
{
    internal IReadOnlyList<TableContent> Cells { get; }

    internal TableRow(params TableContent[] cells) => Cells = cells;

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