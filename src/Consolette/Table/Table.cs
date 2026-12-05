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
public sealed class Table : IUiComponent
{
    private const int MinColumnWidth = 1;
    private const int MaxColumnWidth = 80; // safety cap so one huge cell cannot eat the terminal

    private readonly List<TableColumn> _columns = [];
    private readonly List<TableRow> _rows = [];

    private const int Gap = 2;

    private bool _showFooter;
    private string? _title;
    private string? _caption;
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

    /// <summary>Sets the alignment of an existing column (used by the data builder).</summary>
    internal void SetColumnAlignment(int index, TextAlignment alignment)
    {
        if ((uint)index < (uint)_columns.Count)
        {
            _columns[index].Alignment = alignment;
            InvalidateLayout();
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
    private TableStyle? _style;

    /// <summary>The active style. When null, the airy default is used.</summary>
    public TableStyle Style => _style ?? TableStyles.Airy;

    /// <summary>Applies a predefined look. Old methods (WithFrame, WithAscii) still work on top.</summary>
    public Table WithStyle(TableStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        _framed = TableStyleHelper.HasSideBorders(style) || style.Cards;
        return this;
    }

    /// <summary>Maximum total table width (builder alias for MaxWidth).</summary>
    public Table Width(int maxWidth) => MaxWidth(maxWidth);

    /// <summary>
    /// Renders the table to stdout through the same path as <see cref="UI.Table(Table)"/>
    /// (probe-loop sizing so tall tables are never clipped, relative output), then
    /// leaves the cursor on a fresh line below it. Returns rows printed.
    /// </summary>
    public int Print() => UI.Table(this);

    /// <summary>Sets a muted note under the table, such as "and 12 more rows". It never changes the column widths.</summary>
    public Table Caption(string caption)
    {
        _caption = caption;
        return this;
    }

    /// <summary>Sets a title rendered above the header (or embedded in the frame).</summary>
    public Table Title(string title)
    {
        _title = title;
        return this;
    }

    /// <summary>Starts a data-bound table from a sequence of rows.</summary>
    public static DataTableBuilder<T> From<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> rows) where T : class
    {
        ArgumentNullException.ThrowIfNull(rows);
        return new DataTableBuilder<T>(rows);
    }

    /// <summary>Starts a data-bound table from an async sequence of rows.</summary>
    public static DataTableBuilder<T> From<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicProperties)] T>(IAsyncEnumerable<T> rows) where T : class
    {
        ArgumentNullException.ThrowIfNull(rows);
        return new DataTableBuilder<T>(rows);
    }

    /// <summary>Uses the ASCII glyph set (plain fallback) instead of the theme's Unicode glyphs.</summary>
    public Table WithAscii()
    {
        TableStyle baseStyle = _style ?? (_framed ? TableStyles.Rounded : TableStyles.Airy);
        _style = baseStyle with { Ascii = true, Frame = TableFrame.Ascii };
        return this;
    }

    /// <summary>Maximum total table width in terminal columns (default: terminal width).</summary>
    public Table MaxWidth(int maxWidth)
    {
        _maxWidth = maxWidth;
        InvalidateLayout();
        return this;
    }

    /// <summary>Measures the size the table wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        // A table has a header row, a separator, and one row per data row, plus borders and caption.
        int estimatedRows = 1 + _rows.Count + (_caption is not null ? 2 : 0) + 2; // +2 for borders
        
        // Measure the width by rendering into a properly-sized buffer.
        var buffer = ScreenBuffer.Create(Math.Max(1, availableWidth), Math.Max(10, estimatedRows));
        int rows = Render(buffer, 0, 0, ThemeManager.Current);
        
        int width = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < buffer.Width; col++)
            {
                var cell = buffer.ReadCell(col, row);
                // An empty cell has Rune value 0, not a space.
                if (cell.Rune.Value != 0)
                    width = Math.Max(width, col + 1);
            }
        }
        return (Math.Min(width, availableWidth), rows);
    }

    /// <summary>Renders the component into the buffer at (x, y), using at most (width, height).</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Region.Draw(buffer, x, y, width, height, part => Render(part, 0, 0, ThemeManager.Current));
    }

    /// <summary>Renders the table into <paramref name="buffer"/> at (column, row). Returns rows used.</summary>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        theme ??= ThemeManager.Current;
        int rows = RenderCore(buffer, column, row, theme);
        if (_caption is not null && rows > 0)
        {
            if (row + rows < buffer.Height) buffer.WriteText(column + 1, row + rows, _caption, theme.MutedStyle);
            rows++; // counted even when it did not fit, so callers can grow the buffer
        }

        if (Style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii) Region.ToAscii(buffer, column, row, rows);
        return rows;
    }

    private int RenderCore(ScreenBuffer buffer, int column, int row, UiTheme? theme)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        theme ??= ThemeManager.Current;
        if (_columns.Count == 0) return 0;

        TableStyle style = Style;
        bool markdown = style.Markdown && !style.Cards;
        bool compact = style.Compact;
        bool spacious = style.Spacious && !compact;
        bool zebra = style.Zebra;
        bool rowLines = style.RowLines;
        bool headerBand = style.HeaderBand;
        bool accentBar = style.AccentBar;
        bool cards = style.Cards;
        bool reportTotals = style.ReportTotals;
        FrameGlyphs glyphs = TableStyleHelper.GlyphsFor(style, theme);
        bool boxed = TableStyleHelper.HasSideBorders(style) && !style.Cards;
        bool columnLines = style.ColumnLines && boxed && !style.Ascii && !style.Markdown && !style.Cards;

        int available = _maxWidth > 0 ? Math.Min(_maxWidth, buffer.Width - column) : buffer.Width - column;
        if (boxed) available -= _columns.Count + 3; // a framed column needs 3 extra cells, an open one only Gap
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
        if (boxed) return RenderBoxed(buffer, column, row, layout, style, glyphs, theme);

        // Row decoration adds one cell on the left of each row.
        int contentX = column + (accentBar ? 1 : 0);
        int inset = 0; // boxed early-returns above: this path is borderless

        // Rows are single lines. Spacious adds a blank line between rows;
        // Compact keeps the minimum .
        int rowPad = style.Spacious && !compact ? 2 : 1;

        // Cards: each row gets its own box; total height accounts for card borders.
        int rows = 0;
        if (boxed)
        {
            // Compute total height first, then draw the frame.
            int frameHeight = 2; // top/bottom borders
            if (_title is not null) frameHeight += 2; // title row + blank row
            frameHeight += 1; // header
            frameHeight += 1; // rule
            foreach (TableRow rowCells in _rows) frameHeight += Math.Max(1, rowCells.LineCount(layout)) * rowPad;
            if (rowLines) frameHeight += Math.Max(0, _rows.Count - 1);
            if (_showFooter && _footer is not null) frameHeight += 2;

            RenderFrame(buffer, column, row, layout.TotalWidth + inset + (accentBar ? 1 : 0) + 2, frameHeight, glyphs, style.FrameColor ?? theme.Muted, theme, columnLines ? layout : null);
            rows++;
            if (_title is not null)
            {
                buffer.WriteText(contentX + 1, row + rows, _title, theme.HeadingStyle);
                rows += 2; // title row + blank row below it 
            }
        }
        else if (_title is not null)
        {
            buffer.WriteText(contentX, row + rows, _title, theme.HeadingStyle);
            rows++;
            rows++;
        }

        // Header: accent + bold (or a filled band), then a rule (unless markdown puts its own separator there).
        UiColor headerColor = style.HeaderColor ?? theme.Accent;
        UiStyle headerStyle = headerBand
            ? UiStyle.Plain.WithForeground(headerColor).WithBackground(theme.IsLight ? UiColor.Rgb(226, 232, 240) : UiColor.Rgb(38, 42, 52)).WithBold()
            : UiStyle.Plain.WithForeground(headerColor).WithBold();
        if (headerBand)
        {
            // Fill the whole header row with the band background first.
            buffer.Fill(contentX, row + rows, layout.TotalWidth + inset + (accentBar ? 1 : 0), 1, new Rune(' '), headerStyle);
            RenderHeaderRow(buffer, contentX, row + rows, layout, headerStyle, markdown, columnLines, glyphs);
        }
        else
        {
            RenderHeaderRow(buffer, contentX, row + rows, layout, headerStyle, markdown, columnLines, glyphs);
        }
        rows++;
        if (!markdown && !style.HeaderRule)
        {
            // Borderless: no line under the header.
        }
        else if (!markdown)
        {
            if (columnLines)
            {
                RenderRuleWithJoints(buffer, contentX, row + rows, layout, glyphs, style.FrameColor ?? theme.Muted, glyphs.TopTee);
            }
            else
            {
                RenderRule(buffer, contentX, row + rows, layout.TotalWidth + inset + (accentBar ? 1 : 0) + (boxed ? 1 : 0), glyphs.Horizontal, style.FrameColor ?? theme.Muted);
            }
            rows++;
        }
        else
        {
            // Markdown separator row: |---|---| (one dash per column width).
            int x = contentX;
            buffer.WriteCell(x, row + rows, new Rune('|'), theme.MutedStyle);
            x++;
            for (int i = 0; i < _columns.Count; i++)
            {
                int w = layout.Widths[i];
                x++; // leading space
                buffer.FillRun(x, row + rows, w, new Rune('-'), theme.MutedStyle);
                x += w;
                buffer.WriteCell(x, row + rows, new Rune(' '), theme.TextStyle);
                x++;
                buffer.WriteCell(x, row + rows, new Rune('|'), theme.MutedStyle);
                x++;
            }
            rows++;
        }

        // Data rows.
        UiColor zebraBg = TableStyleHelper.ZebraBackground(style, theme);
        UiColor accentColor = style.AccentColor ?? theme.Accent;
        for (int rowIndex = 0; rowIndex < _rows.Count; rowIndex++)
        {
            TableRow rowCells = _rows[rowIndex];
            int lineCount = Math.Max(1, rowCells.LineCount(layout));

            UiStyle rowBg = (zebra && rowIndex % 2 == 1)
                ? UiStyle.Plain.WithBackground(zebraBg)
                : UiStyle.Plain;

            if (cards)
            {
                // Card: one box per row. Frame at contentX; the data row renders
                // at row+rows+1 (inside the frame, one space padding on each
                // side). The frame owns all cardHeight rows. With Zebra, the
                // card interior is tinted so CardsZebra is distinct from Cards
                // .
                int cardHeight = lineCount + 2;
                int cardWidth = layout.TotalWidth + inset + (accentBar ? 1 : 0) + 3;
                RenderFrame(buffer, contentX, row + rows, cardWidth, cardHeight, glyphs, style.FrameColor ?? theme.Muted, theme);
                if (zebra && rowIndex % 2 == 1)
                {
                    buffer.Fill(contentX + 1, row + rows + 1, cardWidth - 2, lineCount, new Rune(' '), UiStyle.Plain.WithBackground(zebraBg));
                }
            }
            else if (zebra && rowIndex % 2 == 1)
            {
                // Zebra: fill the row background first.
                int rowWidth = layout.TotalWidth + inset + (accentBar ? 1 : 0);
                UiStyle zebraStyle = UiStyle.Plain.WithBackground(zebraBg);
                for (int i = 0; i < lineCount * rowPad; i++)
                {
                    buffer.Fill(column + (boxed ? 1 : 0), row + rows + i, rowWidth, 1, new Rune(' '), zebraStyle);
                }
            }

            if (accentBar && !cards)
            {
                for (int i = 0; i < lineCount * rowPad; i++)
                {
                    buffer.WriteCell(contentX - 1, row + rows + i, new Rune(glyphs.Vertical), UiStyle.Plain.WithForeground(accentColor).WithBold());
                }
            }

            int dataX = cards ? contentX + 1 : contentX;
            int dataY = cards ? row + rows + 1 : row + rows;
            RenderDataRow(buffer, dataX, dataY, layout, rowCells, theme, rowPad, markdown, glyphs, rowBg, columnLines);
            rows += cards ? lineCount + 2 : lineCount * rowPad;

            if (rowLines && rowIndex < _rows.Count - 1)
            {
                if (columnLines)
                {
                    RenderRuleWithJoints(buffer, contentX, row + rows, layout, glyphs, style.FrameColor ?? theme.Muted, glyphs.LeftTee);
                }
                else
                {
                    RenderRule(buffer, contentX, row + rows, layout.TotalWidth + inset + (accentBar ? 1 : 0) + (boxed ? 1 : 0), glyphs.Horizontal, style.FrameColor ?? theme.Muted);
                }
                rows++;
            }
        }

        if (_showFooter && _footer is not null)
        {
            if (reportTotals)
            {
                // Strong rule: heavy horizontal.
                RenderRule(buffer, contentX, row + rows, layout.TotalWidth + inset + (accentBar ? 1 : 0), glyphs.Horizontal, style.FrameColor ?? theme.Accent);
                rows++;
            }
            else
            {
                RenderRule(buffer, contentX, row + rows, layout.TotalWidth + inset + (accentBar ? 1 : 0) + (boxed ? 1 : 0), glyphs.Horizontal, style.FrameColor ?? theme.Muted);
                rows++;
            }
            RenderFooterRow(buffer, contentX, row + rows, layout, theme, reportTotals);
            rows++;
        }

        if (boxed)
        {
            rows++; // frame bottom border 
        }

        return rows;
    }

    /// <summary>
    /// Draws a framed table. All horizontal positions come from one array:
    /// edges[i] is the vertical line left of column i, edges[n] is the right border.
    /// Every column owns one space, its width, and one space.
    /// </summary>
    private int RenderBoxed(ScreenBuffer buffer, int column, int row, TableLayout layout, TableStyle style, FrameGlyphs g, UiTheme theme)
    {
        int n = _columns.Count;
        var edges = new int[n + 1];
        edges[0] = column;
        for (int i = 0; i < n; i++) edges[i + 1] = edges[i] + layout.Widths[i] + 3;
        int innerWidth = edges[n] - column - 1;
        UiStyle line = theme.MutedStyle.WithForeground(style.FrameColor ?? theme.Muted);
        UiStyle leftLine = style.AccentBar ? UiStyle.Plain.WithForeground(style.AccentColor ?? theme.Accent).WithBold() : line;
        bool inner = style.ColumnLines;
        int y = row;

        void Rule(char left, char joint, char right)
        {
            buffer.FillRun(column + 1, y, innerWidth, new Rune(g.Horizontal), line);
            buffer.WriteCell(column, y, new Rune(left), line);
            if (inner)
                for (int i = 1; i < n; i++) buffer.WriteCell(edges[i], y, new Rune(joint), line);
            buffer.WriteCell(edges[n], y, new Rune(right), line);
            y++;
        }

        // Background and vertical lines of a row that is `lines` high; the cells are written afterwards.
        void RowBase(int lines, UiStyle background)
        {
            for (int k = 0; k < lines; k++)
            {
                if (background.Background != UiColor.None)
                    buffer.Fill(column + 1, y + k, innerWidth, 1, new Rune(' '), background);
                buffer.WriteCell(column, y + k, new Rune(g.Vertical), leftLine);
                if (inner)
                    for (int i = 1; i < n; i++) buffer.WriteCell(edges[i], y + k, new Rune(g.Vertical), line.WithBackground(background.Background));
                buffer.WriteCell(edges[n], y + k, new Rune(g.Vertical), line);
            }
        }

        Rule(g.TopLeft, g.TopTee, g.TopRight);
        if (_title is not null) buffer.WriteText(column + 2, row, $" {_title} ", theme.HeadingStyle);

        UiStyle headerStyle = UiStyle.Plain.WithForeground(style.HeaderColor ?? theme.Accent).WithBold();
        if (style.HeaderBand)
            headerStyle = headerStyle.WithBackground(theme.IsLight ? UiColor.Rgb(226, 232, 240) : UiColor.Rgb(38, 42, 52));
        RowBase(1, headerStyle);
        for (int i = 0; i < n; i++)
            StyledText.WritePadded(buffer, edges[i] + 2, y, _columns[i].Header, headerStyle, layout.Widths[i], _columns[i].Alignment);
        y++;
        Rule(g.LeftTee, g.Cross, g.RightTee);

        UiStyle zebra = UiStyle.Plain.WithBackground(TableStyleHelper.ZebraBackground(style, theme));
        for (int r = 0; r < _rows.Count; r++)
        {
            TableRow cells = _rows[r];
            int lines = Math.Max(1, cells.LineCount(layout));
            UiStyle background = style.Zebra && r % 2 == 1 ? zebra : UiStyle.Plain;
            RowBase(lines, background);
            for (int i = 0; i < n && i < cells.Cells.Count; i++)
            {
                TableContent content = cells.Cells[i];
                if (content is TableContent.Wrapped) content.Render(buffer, edges[i] + 2, y, layout.Widths[i], theme, background);
                else RenderAligned(buffer, edges[i] + 2, y, layout.Widths[i], content, _columns[i].Alignment, theme, background);
            }
            y += lines;
            if (style.RowLines && r < _rows.Count - 1) Rule(g.LeftTee, g.Cross, g.RightTee);
        }

        if (_showFooter && _footer is not null)
        {
            Rule(g.LeftTee, g.Cross, g.RightTee);
            UiStyle footerStyle = style.ReportTotals ? theme.AccentStyle.WithBold() : theme.MutedStyle;
            RowBase(1, UiStyle.Plain);
            for (int i = 0; i < n && i < _footer.Length; i++)
                StyledText.WritePadded(buffer, edges[i] + 2, y, _footer[i], footerStyle, layout.Widths[i], _columns[i].Alignment);
            y++;
        }

        Rule(g.BottomLeft, g.BottomTee, g.BottomRight);
        return y - row;
    }

    private void RenderHeaderRow(ScreenBuffer buffer, int column, int row, TableLayout layout, UiStyle headerStyle, bool markdown, bool columnLines = false, FrameGlyphs? glyphs = null)
    {
        UiTheme theme = ThemeManager.Current;
        int x = column;
        if (markdown)
        {
            buffer.WriteCell(x, row, new Rune('|'), theme.MutedStyle);
            x++;
        }
        for (int i = 0; i < _columns.Count; i++)
        {
            TableColumn col = _columns[i];
            int w = layout.Widths[i];
            if (markdown)
            {
                x++;
            }
            StyledText.WritePadded(buffer, x, row, col.Header, headerStyle, w, col.Alignment);
            x += w;
            if (markdown)
            {
                buffer.WriteCell(x, row, new Rune(' '), theme.TextStyle);
                x++;
                buffer.WriteCell(x, row, new Rune('|'), theme.MutedStyle);
                x++;
            }
            else
            {
                if (columnLines && glyphs.HasValue && i < _columns.Count - 1)
                {
                    // Vertical in the LAST gap cell .
                    buffer.WriteCell(x + layout.Gap - 1, row, new Rune(glyphs.Value.Vertical), theme.MutedStyle);
                }
                x += layout.Gap;
            }
        }
    }

    private void RenderFooterRow(ScreenBuffer buffer, int column, int row, TableLayout layout, UiTheme theme, bool reportTotals)
    {
        int x = column;
        for (int i = 0; i < _footer!.Length && i < _columns.Count; i++)
        {
            UiStyle style = reportTotals ? theme.AccentStyle : theme.MutedStyle;
            StyledText.WritePadded(buffer, x, row, _footer[i], style, layout.Widths[i], _columns[i].Alignment);
            x += layout.Widths[i] + layout.Gap;
        }
    }

    private void RenderDataRow(ScreenBuffer buffer, int column, int row, TableLayout layout, TableRow rowCells, UiTheme theme, int rowPad, bool markdown, FrameGlyphs glyphs, UiStyle rowBg, bool columnLines = false)
    {
        int x = column;

        // Markdown needs the full `| a | b |` shape — outer pipes and
        // spaces around every cell.
        if (markdown)
        {
            buffer.WriteCell(x, row, new Rune('|'), theme.MutedStyle);
            x++;
        }

        for (int i = 0; i < _columns.Count; i++)
        {
            TableColumn col = _columns[i];
            int w = layout.Widths[i];
            TableContent content = i < rowCells.Cells.Count ? rowCells.Cells[i] : new TableContent.PlainText(string.Empty);

            if (markdown)
            {
                // One space padding inside the pipes.
                x++;
            }

            // Wrapped content renders multiple lines inside the column;
            // plain content aligns within the column width.
            if (content is TableContent.Wrapped)
            {
                content.Render(buffer, x, row, w, theme, rowBg);
            }
            else
            {
                RenderAligned(buffer, x, row, w, content, col.Alignment, theme, rowBg);
            }

            x += w;

            if (markdown)
            {
                // One space before the closing pipe of every cell.
                buffer.WriteCell(x, row, new Rune(' '), theme.TextStyle);
                x++;
                buffer.WriteCell(x, row, new Rune('|'), theme.MutedStyle);
                x++;
            }
            else
            {
                // Gap: 2 cells. With column lines, the vertical sits in the LAST
                // gap cell so the next column starts exactly at x + w + Gap.
                if (columnLines && i < _columns.Count - 1)
                {
                    buffer.WriteCell(x + layout.Gap - 1, row, new Rune(glyphs.Vertical), theme.MutedStyle);
                }
                x += layout.Gap;
            }
        }
    }

    private static void RenderAligned(ScreenBuffer buffer, int x, int y, int w, TableContent content, TextAlignment alignment, UiTheme theme, UiStyle rowBg)
    {
        if (alignment == TextAlignment.Left)
        {
            content.Render(buffer, x, y, w, theme, rowBg);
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
            buffer.Fill(x, y, w, 1, new Rune(' '), rowBg.Background == UiColor.None ? theme.TextStyle : rowBg);
            return;
        }

        buffer.Fill(x, y, pad, 1, new Rune(' '), rowBg.Background == UiColor.None ? theme.TextStyle : rowBg);
        content.Render(buffer, x + pad, y, w - pad, theme, rowBg);
    }

    private void RenderFrame(ScreenBuffer buffer, int column, int row, int width, int height, FrameGlyphs glyphs, UiColor color, UiTheme theme, TableLayout? columnLayout = null)
    {
        UiStyle style = theme.MutedStyle.WithForeground(color);
        // Corners
        buffer.WriteCell(column, row, new Rune(glyphs.TopLeft), style);
        buffer.WriteCell(column + width - 1, row, new Rune(glyphs.TopRight), style);
        buffer.WriteCell(column, row + height - 1, new Rune(glyphs.BottomLeft), style);
        buffer.WriteCell(column + width - 1, row + height - 1, new Rune(glyphs.BottomRight), style);
        // Sides
        buffer.FillRun(column + 1, row, width - 2, new Rune(glyphs.Horizontal), style);
        buffer.FillRun(column + 1, row + height - 1, width - 2, new Rune(glyphs.Horizontal), style);
        // Bottom border joints where column lines meet the bottom .
        // Same x math as RenderDataRow: vertical at (x after column width), then Gap - 1.
        if (columnLayout is { } colLayout && colLayout.Widths.Length > 1)
        {
            int x = column + 1; // start at the left border
            for (int i = 0; i < colLayout.Widths.Length - 1; i++)
            {
                x += colLayout.Widths[i] + colLayout.Gap; // boundary cell: left border + pad + widths + gaps
                buffer.WriteCell(x, row + height - 1, new Rune(glyphs.BottomTee), style);
            }
        }
        // Vertical sides: one cell per row.
        for (int i = row + 1; i < row + height - 1; i++)
        {
            buffer.WriteCell(column, i, new Rune(glyphs.Vertical), style);
            buffer.WriteCell(column + width - 1, i, new Rune(glyphs.Vertical), style);
        }
    }

    private void RenderRule(ScreenBuffer buffer, int column, int row, int totalWidth, char horizontal, UiColor color)
    {
        UiStyle style = ThemeManager.Current.MutedStyle.WithForeground(color);
        buffer.FillRun(column, row, Math.Min(totalWidth, buffer.Width - column), new Rune(horizontal), style);
    }

    /// <summary>
    /// A rule that spans the table interior and puts column joints on it:
    /// the top rule gets <c>TopTee</c> at each column boundary plus a <c>Cross</c>
    /// where the boundary meets a vertical line; the bottom rule gets <c>BottomTee</c>.
    /// framed tables need vertical lines between columns with correct joints.
    /// </summary>
    private void RenderRuleWithJoints(ScreenBuffer buffer, int column, int row, TableLayout layout, FrameGlyphs glyphs, UiColor color, char tee)
    {
        UiStyle style = ThemeManager.Current.MutedStyle.WithForeground(color);
        // Fill the rule span (interior plus the left border cell; the right
        // border cell is left for the frame), then overwrite the joint cells.
        int span = layout.TotalWidth + 1;
        buffer.FillRun(column, row, Math.Min(span, buffer.Width - column), new Rune(glyphs.Horizontal), style);
        int x = column;
        for (int i = 0; i < _columns.Count - 1; i++)
        {
            x += layout.Widths[i] + layout.Gap - 1; // last gap cell
            buffer.WriteCell(x, row, new Rune(tee), style);
            x++;
        }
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