using System.Diagnostics.CodeAnalysis;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A table. A cell can hold any value and any component, also another table. The columns find their width by
/// themselves; in a narrow window long texts wrap, and when even that is not enough every row turns into a
/// short list "name: value".
/// <code>
/// new Table("Service", "CPU", "Status")
///     .Row("api-1", 41.5, new Badge("ok"))
///     .Row("api-2", 93.2, new Badge("hot", Tone.Error))
///     .Style(TableStyles.Rounded)
///     .Print();
/// </code>
/// </summary>
public sealed partial class Table : UiComponent
{
    private const int WidestColumn = 80; // one huge cell must not take the whole terminal

    private enum RowKind { Data, Section, Line }

    private sealed class Entry
    {
        public RowKind Kind;
        public TableCell[] Cells = [];
        public Tone Tone;
    }

    private readonly List<ColumnSpec> _columns = [];
    private readonly List<Entry> _rows = [];
    private TableCell[]? _footer;
    private StyledLine? _title, _caption;
    private TextAlignment _titleAlignment = TextAlignment.Left;
    private TableStyle _style = TableStyles.Airy;
    private int _maxWidth = int.MaxValue, _maxRows = int.MaxValue;
    private bool _expand, _header = true, _numbered, _keepColumns;
    private int[]? _natural; // the widest cell of every column; null after a change
    private int _naturalLimit;

    /// <summary>A table with these columns.</summary>
    public Table(params string[] headers) => Columns(headers);

    /// <summary>The number of rows.</summary>
    public int Count => _rows.Count(row => row.Kind == RowKind.Data);

    /// <summary>
    /// A table from a list: one row for every item. Without <c>.Column(...)</c> it has a column for every
    /// public property.
    /// </summary>
    public static DataTable<T> From<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new DataTable<T>(() => items);
    }

    /// <summary>A table from items that arrive one after another. It is drawn when all of them are here.</summary>
    public static DataTable<T> From<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(IAsyncEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        List<T>? list = null;
        return new DataTable<T>(() => list ??= Task.Run(async () =>
        {
            var all = new List<T>();
            await foreach (T item in items) all.Add(item);
            return all;
        }).GetAwaiter().GetResult());
    }

    // ------------------------------------------------------------------ columns

    /// <summary>Adds columns.</summary>
    public Table Columns(params string[] headers)
    {
        ArgumentNullException.ThrowIfNull(headers);
        foreach (string header in headers) _columns.Add(new ColumnSpec { Header = header });
        return Changed();
    }

    /// <summary>Adds a column.</summary>
    public Table Column(string header) => Columns(header);

    /// <summary>
    /// Sets how a column looks: <c>.Column("CPU", c => c.Right().Width(10))</c>. A column that does not exist yet is added.
    /// </summary>
    public Table Column(string header, Action<TableColumn> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        ColumnSpec? column = _columns.Find(c => c.Header.PlainText == header);
        if (column is null) _columns.Add(column = new ColumnSpec { Header = header });
        configure(new TableColumn(column));
        return Changed();
    }

    internal void AddColumn(ColumnSpec column)
    {
        _columns.Add(column);
        Changed();
    }

    // ------------------------------------------------------------------ rows

    /// <summary>
    /// Adds a row. Every value works: texts, numbers, dates, yes/no, components. A text is shown as it is,
    /// never as tags; for tags use <c>UI.Markup("...")</c>. Values without a header get a column without a name.
    /// </summary>
    public Table Row(params object?[] cells)
    {
        _rows.Add(new Entry { Cells = Cells(cells) });
        return Changed();
    }

    /// <summary>Adds many rows at once.</summary>
    public Table Rows(IEnumerable<object?[]> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        foreach (object?[] row in rows) _rows.Add(new Entry { Cells = Cells(row) });
        return Changed();
    }

    /// <summary>Adds a heading over the whole width, for the rows that follow.</summary>
    public Table Section(StyledLine title)
    {
        _rows.Add(new Entry { Kind = RowKind.Section, Cells = [new TableCell(title)] });
        return Changed();
    }

    /// <summary>Adds a line between the last row and the next one.</summary>
    public Table Line()
    {
        _rows.Add(new Entry { Kind = RowKind.Line });
        return this;
    }

    /// <summary>Colors the last row by its meaning. Cells with a color of their own keep it.</summary>
    public Table Highlight(Tone tone)
    {
        if (_rows.Count > 0) _rows[^1].Tone = tone;
        return this;
    }

    /// <summary>Replaces one cell, for tables that change while they are shown.</summary>
    public Table Set(int row, int column, object? value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        Entry entry = Data(row);
        if (column >= entry.Cells.Length)
        {
            int before = entry.Cells.Length;
            Array.Resize(ref entry.Cells, column + 1);
            for (int i = before; i < column; i++) entry.Cells[i] = new TableCell(string.Empty);
        }

        entry.Cells[column] = TableCell.From(value);
        return Changed();
    }

    /// <summary>Removes a row.</summary>
    public Table Remove(int row)
    {
        _rows.Remove(Data(row));
        return Changed();
    }

    /// <summary>Removes all rows. The columns stay.</summary>
    public Table Clear()
    {
        _rows.Clear();
        return Changed();
    }

    /// <summary>Adds a last row for sums.</summary>
    public Table Footer(params object?[] cells)
    {
        _footer = Cells(cells);
        return Changed();
    }

    private Entry Data(int row)
    {
        int left = row;
        foreach (Entry entry in _rows)
            if (entry.Kind == RowKind.Data && left-- == 0) return entry;
        int count = Count;
        throw new ArgumentOutOfRangeException(nameof(row), row, count switch
        {
            0 => "The table has no rows.",
            1 => "The table has 1 row, its number is 0.",
            _ => $"The table has {count} rows, their numbers are 0 to {count - 1}.",
        });
    }

    private static TableCell[] Cells(object?[]? values) =>
        values is null ? [new TableCell(null)] : Array.ConvertAll(values, value => TableCell.From(value));

    // ------------------------------------------------------------------ look

    /// <summary>Applies a look from <see cref="TableStyles"/>.</summary>
    public Table Style(TableStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets the title.</summary>
    public Table Title(StyledLine title)
    {
        _title = title;
        return this;
    }

    /// <summary>Puts the title on the left, in the middle or on the right.</summary>
    public Table TitleAt(TextAlignment alignment)
    {
        _titleAlignment = alignment;
        return this;
    }

    /// <summary>Sets a note under the table. It never changes the width of the columns.</summary>
    public Table Caption(StyledLine caption)
    {
        _caption = caption;
        return this;
    }

    /// <summary>Sets the largest width. Without it the table uses what it needs, at most the window.</summary>
    public Table Width(int columns)
    {
        _maxWidth = Math.Max(1, columns);
        return this;
    }

    /// <summary>Uses the whole width.</summary>
    public Table Expand(bool expand = true)
    {
        _expand = expand;
        return this;
    }

    /// <summary>Shows or hides the header.</summary>
    public Table ShowHeader(bool show)
    {
        _header = show;
        return Changed();
    }

    /// <summary>Puts a number in front of every row.</summary>
    public Table Numbered(bool numbered = true)
    {
        _numbered = numbered;
        return Changed();
    }

    /// <summary>Shows only the first rows and a note how many more there are.</summary>
    public Table MaxRows(int rows)
    {
        _maxRows = Math.Max(0, rows);
        return Changed();
    }

    /// <summary>Stays a table in the narrowest window. Without it a very narrow table turns into a list.</summary>
    public Table KeepColumns(bool keep = true)
    {
        _keepColumns = keep;
        return this;
    }

    private Table Changed()
    {
        _natural = null;
        _settled = false;
        return this;
    }

    // ------------------------------------------------------------------ drawing

    /// <summary>Measures the size the table wants at the given maximum width.</summary>
    public override (int Width, int Height) Measure(int availableWidth)
    {
        Plan plan = Arrange(Math.Max(1, availableWidth));
        return (plan.Width, plan.Height);
    }

    /// <summary>Draws the table into the rectangle and returns the rows used.</summary>
    public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Region.Draw(buffer, x, y, width, height, part =>
        {
            Plan plan = Arrange(part.Width);
            plan.Paint(part, 0, 0);
            return plan.Height;
        });
    }

    internal override ScreenBuffer Draw(int width)
    {
        Plan plan = Arrange(Math.Max(1, width));
        var buffer = ScreenBuffer.Create(Math.Max(1, plan.Width), plan.Height);
        plan.Paint(buffer, 0, 0);
        return buffer;
    }

    /// <summary>
    /// Draws the table into a buffer at (column, row) and returns the rows it needs, also when the buffer is too small.
    /// </summary>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        using var scope = ThemeManager.Use(theme ?? ThemeManager.Current);
        if (column >= buffer.Width) return 0;
        Plan plan = Arrange(buffer.Width - column);
        plan.Paint(buffer, column, row);
        return plan.Height;
    }

    // The columns and rows that are really shown: with numbers, without the rows over the limit.
    private (List<ColumnSpec> Columns, List<Entry> Rows, TableCell[]? Footer, int Hidden) View()
    {
        List<ColumnSpec> columns = AllColumns();
        List<Entry> rows = _rows;
        TableCell[]? footer = _footer;
        int hidden = 0;
        if (_maxRows < int.MaxValue && Count > _maxRows)
        {
            hidden = Count - _maxRows;
            int left = _maxRows;
            rows = [.. _rows.TakeWhile(row => row.Kind != RowKind.Data ? left > 0 : left-- > 0)];
        }

        if (_numbered && columns.Count > 0)
        {
            int number = 0;
            columns = [new ColumnSpec { Header = "#", Alignment = TextAlignment.Right, Tone = Tone.Muted }, .. columns];
            rows = [.. rows.Select(row => row.Kind != RowKind.Data ? row
                : new Entry { Cells = [new TableCell(++number), .. row.Cells], Tone = row.Tone })];
            if (footer is not null) footer = [new TableCell(string.Empty), .. footer];
        }

        if (_style.Markdown && !UI.Plain)
        {
            rows = [.. rows.Select(Escaped)];
            if (footer is not null) footer = Escaped(new Entry { Cells = footer }).Cells;
        }

        return (columns, rows, footer, hidden);
    }
}
