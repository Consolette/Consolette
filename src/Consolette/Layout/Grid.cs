namespace Consolette;

/// <summary>
/// Components in rows and columns that stand exactly below each other: <c>new Grid().Row(a, b).Row(c, d)</c>.
/// A column is as wide as it needs, or as <see cref="Columns(GridColumn[])"/> says. When a row has fewer cells than
/// there are columns, its last cell goes over the rest. In a narrow window everything stands in one column.
/// </summary>
public sealed partial class Grid : UiBlock<Grid>
{
    private const int Readable = 10; // a column that is narrower than this and than its content is hard to read
    private const int ReadableShare = 15; // these mostly hold cards, whose titles must be readable

    private readonly List<UiComponent[]> _rows = [];
    private GridColumn[] _columns = [];
    private GridStyle _style { get => UI.Plain ? GridStyles.Plain : field; set; } = GridStyles.Plain;
    private int? _gap, _rowGap;

    /// <summary>Adds a row. A text, a table, a chart or another grid: every cell takes any component.</summary>
    public Grid Row(params UiComponent[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        foreach (UiComponent cell in cells) ArgumentNullException.ThrowIfNull(cell);
        _rows.Add(cells);
        return this;
    }

    /// <summary>Puts a list into the grid, from left to right, with this many cells in a row.</summary>
    public Grid Cells(int perRow, params IEnumerable<UiComponent> cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        perRow = Math.Max(1, perRow); // a number that is counted from a narrow window can be 0
        foreach (UiComponent[] row in cells.Chunk(perRow))
        {
            // The last row can be short. Its last cell must not grow over the empty places.
            Row(row.Length == perRow || _rows.Count == 0 ? row : [.. row, .. Enumerable.Repeat<UiComponent>("", perRow - row.Length)]);
        }

        return this;
    }

    /// <summary>
    /// Says how wide the columns are: <c>"auto"</c> as wide as needed, a number for a fixed width, <c>"*"</c> and
    /// <c>"2*"</c> for shares of the rest. Columns you do not name are "auto".
    /// </summary>
    public Grid Columns(params GridColumn[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        _columns = [.. columns];
        return this;
    }

    /// <summary>Applies a preset from <see cref="GridStyles"/>.</summary>
    public Grid Style(GridStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets the empty columns between the cells and the empty rows between the rows.</summary>
    public Grid Gap(int columns, int rows = 0)
    {
        (_gap, _rowGap) = (Math.Max(0, columns), Math.Max(0, rows));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    internal override bool WantsHeight => _rows.Any(row => row.Any(cell => cell.WantsHeight));

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        if (_flow is { Count: > 0 } flow) return InRows(flow, width).Layout(width, height, theme);
        if (_rows.Count == 0) return [];
        int count = Math.Max(_columns.Length, _rows.Max(row => row.Sum(Wide)));
        int inside = 2 * _style.Inside, gap = Between(_gap ?? _style.Gap);
        int[]? widths = Widths(count, width, gap, inside);
        return widths is null ? OneColumn(width, theme) : Draw(widths, gap, inside, WantsHeight ? height : 0, theme);
    }

    private static int Wide(UiComponent cell) => cell is Place place ? place.Columns : 1;

    /// <summary>The columns between two cells, with the line in their middle.</summary>
    private int Between(int gap) => _style.Lines != LineKind.None && _style.Sides ? 2 * gap + 1 : gap;

    private GridColumn Column(int index) => index < _columns.Length ? _columns[index] : GridColumn.Auto;

    /// <summary>The cells of a row with the columns they stand in. The last cell of a short row takes the rest.</summary>
    private static List<(UiComponent Cell, int First, int Count)> Cells(UiComponent[] row, int count)
    {
        var cells = new List<(UiComponent, int, int)>(row.Length);
        int column = 0;
        for (int i = 0; i < row.Length && column < count; i++)
        {
            int wide = i == row.Length - 1 ? count - column : Math.Min(Wide(row[i]), count - column);
            cells.Add((row[i], column, wide));
            column += wide;
        }

        return cells;
    }

    /// <summary>The width of every column with the space inside, or null when they cannot stand side by side.</summary>
    private int[]? Widths(int count, int width, int gap, int inside)
    {
        int space = width - gap * (count - 1);
        if (space < count * (1 + inside)) return count == 1 ? [width] : null;
        var wanted = new int[count];
        foreach (UiComponent[] row in _rows)
        {
            foreach ((UiComponent cell, int first, int wide) in Cells(row, count))
            {
                if (wide == 1 && Column(first).Fixed == 0) wanted[first] = Math.Max(wanted[first], cell.Measure(Math.Max(1, width - inside)).Width);
            }
        }

        int fixedAndLeast = 0;
        for (int i = 0; i < count; i++)
        {
            GridColumn column = Column(i);
            wanted[i] = column.Fixed > 0 ? column.Fixed : Math.Max(wanted[i], column.Least) + inside;
            fixedAndLeast += column.Fixed > 0 ? column.Fixed : Math.Min(wanted[i], Math.Max(column.Weight > 0 ? ReadableShare : Readable, column.Least) + inside);
        }

        if (count > 1 && fixedAndLeast > space) return null;
        bool shares = Enumerable.Range(0, count).Any(i => Column(i).Weight > 0);

        // A cell over several columns can need more than they have: the last of them grows.
        foreach (UiComponent[] row in _rows)
        {
            foreach ((UiComponent cell, int first, int wide) in Cells(row, count))
            {
                if (wide < 2 || shares) continue;
                int have = wanted[first..(first + wide)].Sum() + gap * (wide - 1), need = cell.Measure(Math.Max(1, width - inside)).Width + inside;
                int room = space - wanted.Sum(), grow = Enumerable.Range(first, wide).LastOrDefault(i => Column(i).Fixed == 0, -1);
                if (need > have && room > 0 && grow >= 0) wanted[grow] += Math.Min(need - have, room);
            }
        }

        // Fixed columns first, then the ones that need little. A share gets what is left, by its weight.
        var widths = new int[count];
        int free = space;
        for (int i = 0; i < count; i++)
        {
            if (Column(i).Fixed > 0) free -= widths[i] = wanted[i];
        }

        int[] shared = [.. Enumerable.Range(0, count).Where(i => Column(i).Weight > 0)];
        int kept = shared.Sum(i => Math.Min(wanted[i], Math.Max(Readable, Column(i).Least) + inside));
        int[] auto = [.. Enumerable.Range(0, count).Where(i => Column(i) is { Fixed: 0, Weight: 0 }).OrderBy(i => wanted[i])];
        for (int k = 0; k < auto.Length; k++)
        {
            widths[auto[k]] = Math.Max(1 + inside, Math.Min(wanted[auto[k]], (free - kept) / (auto.Length - k)));
            free -= widths[auto[k]];
        }

        int[] parts = Areas.Divide([.. shared.Select(i => new Areas.Want(0, Column(i).Weight, Math.Max(Column(i).Least, 1) + inside))], free);
        for (int k = 0; k < shared.Length; k++) widths[shared[k]] = Math.Max(1, parts[k]);
        return widths;
    }

    private List<Row> Draw(int[] widths, int gap, int inside, int height, UiTheme theme)
    {
        int rowGap = _rowGap ?? _style.RowGap;
        bool across = _style.Lines != LineKind.None && _style.Between;
        int between = across ? 2 * rowGap + 1 : rowGap;
        int[] starts = new int[widths.Length];
        for (int i = 1; i < widths.Length; i++) starts[i] = starts[i - 1] + widths[i - 1] + gap;
        int total = starts[^1] + widths[^1];

        // First the natural height of every row, then every cell again in the height of its row.
        int Width(int first, int wide) => starts[first + wide - 1] + widths[first + wide - 1] - starts[first] - inside;
        var table = _rows.Select(row => Cells(row, widths.Length)).ToList();
        var parts = table.Select(row => row.Select(c => c.Cell.RowsFor(Math.Max(1, Width(c.First, c.Count)))).ToArray()).ToList();
        int[] heights = [.. parts.Select(row => row.Length == 0 ? 0 : row.Max(cell => cell.Count))];
        int free = height - heights.Sum() - between * (heights.Length - 1) - 2 * _style.InsideRows * heights.Length;
        int growing = table.Count(row => row.Any(c => c.Cell.WantsHeight));
        for (int r = 0; r < heights.Length && height > 0 && free > 0; r++)
        {
            if (!table[r].Any(c => c.Cell.WantsHeight)) continue;
            int more = free / growing--;
            heights[r] += more;
            free -= more;
        }

        var rows = new List<Row>();
        for (int r = 0; r < table.Count; r++)
        {
            if (r > 0)
            {
                for (int i = 0; i < rowGap; i++) rows.Add(Sides(table[r - 1], starts, gap, theme));
                if (across) rows.Add(Line(table[r - 1], table[r], starts, gap, total, theme));
                for (int i = 0; across && i < rowGap; i++) rows.Add(Sides(table[r], starts, gap, theme));
            }

            UiColor fill = _style.Filled && (!_style.EveryOther || r % 2 == 1) ? theme.Surface : UiColor.None;
            var cells = new List<Row>[table[r].Count];
            for (int c = 0; c < cells.Length; c++)
            {
                (UiComponent cell, int first, int wide) = table[r][c];
                int columns = Math.Max(1, Width(first, wide));
                GridColumn column = Column(first);
                List<Row> own = parts[r][c].Count == heights[r] && cell is not Pane ? parts[r][c] : cell.Fill(columns, Math.Max(1, heights[r]));
                own = Areas.Down(Areas.Across(own, columns, column.Across), heights[r], column.Down);
                cells[c] = own;
            }

            for (int i = 0; i < _style.InsideRows; i++) rows.Add(Band(table[r], starts, widths, gap, total, fill));
            for (int y = 0; y < heights[r]; y++) rows.Add(OneRow(table[r], cells, y, starts, widths, gap, inside, total, fill, theme));
            for (int i = 0; i < _style.InsideRows; i++) rows.Add(Band(table[r], starts, widths, gap, total, fill));
        }

        return rows;
    }

    private Row OneRow(List<(UiComponent Cell, int First, int Count)> cells, List<Row>[] parts, int y, int[] starts, int[] widths,
        int gap, int inside, int total, UiColor fill, UiTheme theme)
    {
        var row = new Row();
        for (int c = 0; c < cells.Count; c++)
        {
            (_, int first, int wide) = cells[c];
            if (c > 0) row.Put(Gap(gap, _style.Sides ? BoxLines.Vertical(_style.Lines) : ' ', fill, theme));
            int columns = starts[first + wide - 1] + widths[first + wide - 1] - starts[first];
            Row own = new Row().Put(RowKit.Space(inside / 2), default);
            if (y < parts[c].Count) own.Put(parts[c][y].Cut(columns - inside));
            bool last = c == cells.Count - 1 && fill.Kind == ColorKind.None;
            if (!last) own.Pad(columns);
            row.Put(fill.Kind == ColorKind.None ? own : own.On(fill));
        }

        return row;
    }

    /// <summary>The space between two cells of a row.</summary>
    private Row Gap(int gap, char line, UiColor fill, UiTheme theme)
    {
        // A filled row goes on between the cells, separate cards do not.
        UiStyle style = _style.EveryOther ? UiStyle.Plain.On(fill) : default;
        if (_style.Lines == LineKind.None || !_style.Sides) return RowKit.Of(RowKit.Space(gap), style);
        return new Row().Put(RowKit.Space(gap / 2), style).Put(line.ToString(), LineColor(theme)).Put(RowKit.Space(gap / 2), style);
    }

    private UiStyle LineColor(UiTheme theme) => _style.Tone is { } tone ? tone.Style(theme).WithBold(false) : theme.BorderStyle;

    /// <summary>An empty row that keeps the lines at the sides.</summary>
    private Row Sides(List<(UiComponent Cell, int First, int Count)> cells, int[] starts, int gap, UiTheme theme)
    {
        var row = new Row();
        if (_style.Lines == LineKind.None || !_style.Sides) return row;
        foreach ((_, int first, _) in cells.Skip(1))
            row.Pad(starts[first] - gap + gap / 2).Put(BoxLines.Vertical(_style.Lines).ToString(), LineColor(theme));
        return row;
    }

    /// <summary>An empty row in the color of the cards.</summary>
    private Row Band(List<(UiComponent Cell, int First, int Count)> cells, int[] starts, int[] widths, int gap, int total, UiColor fill)
    {
        var row = new Row();
        if (fill.Kind == ColorKind.None) return row;
        if (_style.EveryOther) return row.Pad(total, UiStyle.Plain.On(fill));
        foreach ((_, int first, int wide) in cells)
            row.Pad(starts[first]).Put(RowKit.Space(starts[first + wide - 1] + widths[first + wide - 1] - starts[first]), UiStyle.Plain.On(fill));
        return row;
    }

    /// <summary>The line between two rows, with the right character where a line from above or below ends.</summary>
    private Row Line(List<(UiComponent Cell, int First, int Count)> above, List<(UiComponent Cell, int First, int Count)> below,
        int[] starts, int gap, int total, UiTheme theme)
    {
        char[] line = [.. Enumerable.Repeat(BoxLines.Horizontal(_style.Lines), total)];
        for (int i = 1; _style.Sides && i < starts.Length; i++)
        {
            LineKind up = above.Skip(1).Any(c => c.First == i) ? _style.Lines : LineKind.None;
            LineKind down = below.Skip(1).Any(c => c.First == i) ? _style.Lines : LineKind.None;
            if (up != LineKind.None || down != LineKind.None)
                line[starts[i] - gap + gap / 2] = BoxLines.Joint(up, _style.Lines, down, _style.Lines);
        }

        return RowKit.Of(new string(line), LineColor(theme));
    }

    /// <summary>Everything below each other, for a window that is too narrow for the columns.</summary>
    private List<Row> OneColumn(int width, UiTheme theme)
    {
        var rows = new List<Row>();
        bool apart = _rowGap > 0 || _style.RowGap > 0 || _style.Between || _rows.Any(row => row.Length > 1);
        for (int r = 0; r < _rows.Count; r++)
        {
            if (r > 0 && _style.Between && _style.Lines != LineKind.None)
                rows.Add(RowKit.Of(RowKit.Repeat(BoxLines.Horizontal(_style.Lines), width), LineColor(theme)));
            else if (r > 0 && apart) rows.Add([]);
            UiColor fill = _style.Filled && (!_style.EveryOther || r % 2 == 1) ? theme.Surface : UiColor.None;
            int inside = width > 8 ? _style.Inside : 0;
            foreach (UiComponent cell in _rows[r])
            {
                List<Row> all = cell.RowsFor(Math.Max(1, width - 2 * inside));
                if (_columns.Any(c => c.Weight > 0)) all = cell.Fill(Math.Max(1, width - 2 * inside), Math.Max(1, all.Count)); // frames stay as wide as the window
                foreach (Row own in all)
                {
                    Row row = new Row().Put(RowKit.Space(inside), default).Put(own);
                    rows.Add(fill.Kind == ColorKind.None ? row : row.Cut(width).Pad(width).On(fill));
                }
            }
        }

        return rows;
    }
}

/// <summary>
/// How wide a column of a <see cref="Grid"/> is and where its content stands. A text or a number is enough:
/// <c>.Columns("auto", 12, "2*")</c>.
/// </summary>
public sealed record GridColumn
{
    internal int Fixed { get; init; }
    internal double Weight { get; init; }
    internal int Least { get; init; }
    internal TextAlignment Across { get; init; } = TextAlignment.Left;
    internal TextAlignment Down { get; init; } = TextAlignment.Left;

    private GridColumn()
    {
    }

    /// <summary>As wide as the content needs.</summary>
    public static GridColumn Auto { get; } = new();

    /// <summary>A share of the width that is left. A column with 2 is twice as wide as one with 1.</summary>
    public static GridColumn Share(double weight = 1) => new() { Weight = Math.Max(0.01, weight) };

    /// <summary>Always this many characters wide.</summary>
    public static GridColumn Size(int columns) => new() { Fixed = Math.Max(1, columns) };

    /// <summary>A number is a fixed width.</summary>
    public static implicit operator GridColumn(int columns) => Size(columns);

    /// <summary>"auto", "*", "2*" or "12".</summary>
    public static implicit operator GridColumn(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        string size = text.Trim();
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        if (size.Length == 0 || size.Equals("auto", StringComparison.OrdinalIgnoreCase)) return Auto;
        if (size == "*") return Share();
        if (size[^1] == '*' && double.TryParse(size[..^1], System.Globalization.NumberStyles.Float, culture, out double weight) && weight > 0) return Share(weight);
        if (int.TryParse(size, System.Globalization.NumberStyles.None, culture, out int columns) && columns > 0) return Size(columns);
        throw new FormatException($"'{text}' is not a column width. Use \"auto\", a number such as \"12\", or a share such as \"*\" or \"2*\".");
    }

    /// <summary>The content stands on the right.</summary>
    public GridColumn Right() => this with { Across = TextAlignment.Right };

    /// <summary>The content stands in the middle.</summary>
    public GridColumn Center() => this with { Across = TextAlignment.Center };

    /// <summary>The content stands in the middle of the height of its row.</summary>
    public GridColumn Middle() => this with { Down = TextAlignment.Center };

    /// <summary>The content stands at the lower end of its row.</summary>
    public GridColumn Bottom() => this with { Down = TextAlignment.Right };

    /// <summary>Never narrower than this many characters, as long as the window is wide enough.</summary>
    public GridColumn Min(int columns) => this with { Least = Math.Max(0, columns) };
}

/// <summary>The look of a <see cref="Grid"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record GridStyle
{
    /// <summary>Empty columns between two cells; with a line, on each side of it.</summary>
    public int Gap { get; init; } = 2;

    /// <summary>Empty rows between two rows; with a line, above and below it.</summary>
    public int RowGap { get; init; }

    /// <summary>The kind of the lines, or none.</summary>
    public LineKind Lines { get; init; } = LineKind.None;

    /// <summary>Lines between the columns.</summary>
    public bool Sides { get; init; }

    /// <summary>Lines between the rows.</summary>
    public bool Between { get; init; }

    /// <summary>The color of the lines. Null: the line color of the theme.</summary>
    public Tone? Tone { get; init; }

    /// <summary>The cells have the card color of the theme.</summary>
    public bool Filled { get; init; }

    /// <summary>Only every second row is filled, over the whole width.</summary>
    public bool EveryOther { get; init; }

    /// <summary>Empty columns inside a cell, on both sides.</summary>
    public int Inside { get; init; }

    /// <summary>Empty rows inside a cell, above and below.</summary>
    public int InsideRows { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Grid"/>.</summary>
public static class GridStyles
{
    /// <summary>Two spaces between the columns. The default.</summary>
    public static GridStyle Plain { get; } = new();

    /// <summary>One space between the columns.</summary>
    public static GridStyle Tight { get; } = new() { Gap = 1 };

    /// <summary>A lot of space, also between the rows.</summary>
    public static GridStyle Airy { get; } = new() { Gap = 5, RowGap = 1 };

    /// <summary>A thin line between the columns.</summary>
    public static GridStyle Divided { get; } = new() { Gap = 1, Lines = LineKind.Light, Sides = true };

    /// <summary>A thin line between the rows.</summary>
    public static GridStyle Ruled { get; } = new() { Lines = LineKind.Light, Between = true };

    /// <summary>Thin lines in both directions.</summary>
    public static GridStyle Crossed { get; } = new() { Gap = 1, Lines = LineKind.Light, Sides = true, Between = true };

    /// <summary>Dotted lines in both directions.</summary>
    public static GridStyle Dotted { get; } = new() { Gap = 1, Lines = LineKind.Dotted, Sides = true, Between = true };

    /// <summary>Thick lines in the main color of the theme.</summary>
    public static GridStyle Bold { get; } = new() { Gap = 1, Lines = LineKind.Heavy, Sides = true, Between = true, Tone = Tone.Accent };

    /// <summary>Every cell is a card.</summary>
    public static GridStyle Cards { get; } = new() { Gap = 2, RowGap = 1, Filled = true, Inside = 2, InsideRows = 1 };

    /// <summary>Every second row is filled.</summary>
    public static GridStyle Bands { get; } = new() { Gap = 2, Filled = true, EveryOther = true, Inside = 1 };

    /// <summary>ASCII characters only.</summary>
    public static GridStyle Ascii { get; } = new() { Gap = 1, Lines = LineKind.Light, Sides = true, Between = true, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<GridStyle> All { get; } = [Plain, Tight, Airy, Divided, Ruled, Crossed, Dotted, Bold, Cards, Bands, Ascii];
}
