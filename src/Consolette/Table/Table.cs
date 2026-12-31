using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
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
    private TableStyle _style = TableStyle.Standard;
    private int _maxWidth = int.MaxValue, _maxRows = int.MaxValue;
    private bool _expand, _header = true, _numbered, _keepColumns;
    private int _hidden; // rows that a list has, but not this table
    private int[]? _natural; // the widest cell of every column; null after a change
    private int _naturalLimit, _changes;
    private readonly Lock _gate = new(); // a table can be changed by several threads while it is shown; an entry itself never changes

    /// <summary>A table with these columns.</summary>
    [OverloadResolutionPriority(1)]
    public Table(params StyledLine[] headers) => Columns(headers);

    /// <summary>A table with the columns of a list.</summary>
    public Table(IEnumerable<string> headers) => Columns(headers);

    /// <summary>The number of rows.</summary>
    public int Count
    {
        get
        {
            lock (_gate) return CountRows();
        }
    }

    private int CountRows() => _rows.Count(row => row.Kind == RowKind.Data);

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
    [OverloadResolutionPriority(1)]
    public Table Columns(params StyledLine[] headers)
    {
        ArgumentNullException.ThrowIfNull(headers);
        return Change(() => _columns.AddRange(Array.ConvertAll(headers, header => new ColumnSpec { Header = header })));
    }

    /// <summary>Adds a column for every header of a list.</summary>
    public Table Columns(IEnumerable<string> headers)
    {
        ArgumentNullException.ThrowIfNull(headers);
        return Columns([.. headers]);
    }

    /// <summary>Adds a column.</summary>
    public Table Column(StyledLine header) => Change(() => _columns.Add(new ColumnSpec { Header = header }));

    /// <summary>
    /// Sets how a column looks: <c>.Column("CPU", c => c.Right().Width(10))</c>. A column that does not exist yet is added.
    /// </summary>
    public Table Column(StyledLine header, Action<TableColumn> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        return Change(() =>
        {
            ColumnSpec? column = _columns.Find(c => c.Header.PlainText == header.PlainText);
            if (column is null) _columns.Add(column = new ColumnSpec { Header = header });
            configure(new TableColumn(column));
        });
    }

    internal void AddColumn(ColumnSpec column) => Change(() => _columns.Add(column));

    // ------------------------------------------------------------------ rows

    /// <summary>
    /// Adds a row. Every value works: texts, numbers, dates, yes/no, components. A text is shown as it is,
    /// never as tags; for tags use <c>UI.Markup("...")</c>. Values without a header get a column without a name.
    /// </summary>
    public Table Row(params object?[] cells) => Add(new Entry { Cells = Cells(cells) });

    /// <summary>Adds a row. A text can have formats and tags: <c>.Row("api-1", 41.5, $"&lt;b&gt;{size:bytes}&lt;/&gt;")</c>.</summary>
    [OverloadResolutionPriority(1)]
    public Table Row(params TableCell?[] cells) => Add(new Entry { Cells = Cells(cells) });

    private Table Add(Entry entry)
    {
        lock (_gate)
        {
            _rows.Add(entry);
            return Changed();
        }
    }

    /// <summary>Adds many rows at once.</summary>
    public Table Rows(IEnumerable<object?[]> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        List<Entry> all = [.. rows.Select(row => new Entry { Cells = Cells(row) })];
        return Change(() => _rows.AddRange(all));
    }

    /// <summary>Adds many rows at once. A text can have formats and tags: <c>.Rows([["api-1", $"{size:bytes}"], ["web-1", 0]])</c>.</summary>
    [OverloadResolutionPriority(1)]
    public Table Rows(IEnumerable<TableCell?[]> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return Rows(rows.Select(row => (object?[])row));
    }

    /// <summary>Adds a heading over the whole width, for the rows that follow.</summary>
    public Table Section(StyledLine title) => Add(new Entry { Kind = RowKind.Section, Cells = [new TableCell(title)] });

    /// <summary>Adds a line between the last row and the next one.</summary>
    public Table Line() => Add(new Entry { Kind = RowKind.Line });

    /// <summary>Colors the last row by its meaning. Cells with a color of their own keep it.</summary>
    public Table Highlight(Tone tone) => Change(() =>
    {
        if (_rows.Count > 0) _rows[^1] = new Entry { Kind = _rows[^1].Kind, Cells = _rows[^1].Cells, Tone = tone };
    });

    /// <summary>Replaces one cell, for tables that change while they are shown.</summary>
    public Table Set(int row, int column, object? value) => Change(() =>
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        int place = Place(row);
        Entry entry = _rows[place];
        var cells = new TableCell[Math.Max(entry.Cells.Length, column + 1)];
        entry.Cells.CopyTo(cells, 0);
        for (int i = entry.Cells.Length; i < column; i++) cells[i] = new TableCell(string.Empty);
        cells[column] = TableCell.From(value);
        _rows[place] = new Entry { Cells = cells, Tone = entry.Tone };
    });

    /// <summary>Replaces one cell with a text: <c>table.Set(0, 2, $"{size:bytes}")</c>.</summary>
    public Table Set(int row, int column, StyledLine? text) => Set(row, column, text?.AsValue);

    /// <summary>Adds a row in front of another one: 0 is the first row, and the number of rows is the end.</summary>
    public Table Insert(int row, params object?[] cells) => InsertRow(row, Cells(cells));

    /// <summary>Adds a row in front of another one. A text can have formats and tags: <c>table.Insert(0, "api-3", $"{size:bytes}")</c>.</summary>
    [OverloadResolutionPriority(1)]
    public Table Insert(int row, params TableCell?[] cells) => InsertRow(row, Cells(cells));

    private Table InsertRow(int row, TableCell[] cells) => Change(() =>
        _rows.Insert(row == _rows.Count(entry => entry.Kind == RowKind.Data) ? _rows.Count : Place(row), new Entry { Cells = cells }));

    /// <summary>Removes a row.</summary>
    public Table Remove(int row) => Change(() => _rows.RemoveAt(Place(row)));

    /// <summary>Removes all rows. The columns stay.</summary>
    public Table Clear() => Change(() =>
    {
        _rows.Clear();
        _hidden = 0;
    });

    /// <summary>Adds a last row for sums.</summary>
    public Table Footer(params object?[] cells)
    {
        _footer = Cells(cells);
        return Changed();
    }

    /// <summary>Adds a last row for sums. A text can have formats and tags.</summary>
    [OverloadResolutionPriority(1)]
    public Table Footer(params TableCell?[] cells)
    {
        _footer = Cells(cells);
        return Changed();
    }

    /// <summary>Where the row with this number stands. Headings and lines between the rows do not count.</summary>
    private int Place(int row)
    {
        for (int i = 0, left = row; i < _rows.Count; i++)
        {
            if (_rows[i].Kind == RowKind.Data && left-- == 0) return i;
        }

        int count = CountRows();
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
        return Changed(); // a cell over several columns needs another width when there are other lines between them
    }

    /// <summary>Sets the title.</summary>
    public Table Title(StyledLine title)
    {
        _title = title;
        return Changed();
    }

    /// <summary>Puts the title on the left, in the middle or on the right.</summary>
    public Table TitleAt(TextAlignment alignment)
    {
        _titleAlignment = alignment;
        return Changed();
    }

    /// <summary>Sets a note under the table. It never changes the width of the columns.</summary>
    public Table Caption(StyledLine caption)
    {
        _caption = caption;
        return Changed();
    }

    /// <summary>Sets the largest width. Without it the table uses what it needs, at most the window.</summary>
    public Table Width(int columns)
    {
        _maxWidth = Math.Max(1, columns);
        return Changed();
    }

    /// <summary>Uses the whole width.</summary>
    public Table Expand(bool expand = true)
    {
        _expand = expand;
        return Changed();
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

    /// <summary>Tells how many rows were left out before.</summary>
    internal void Hide(int rows) => _hidden = rows;

    /// <summary>Stays a table in the narrowest window. Without it a very narrow table turns into a list.</summary>
    public Table KeepColumns(bool keep = true)
    {
        _keepColumns = keep;
        return Changed();
    }

    private Table Changed()
    {
        lock (_gate) (_natural, _settled, _changes) = (null, false, _changes + 1);
        Wake();
        return this;
    }

    private Table Change(Action change)
    {
        lock (_gate)
        {
            change();
            return Changed();
        }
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

    // A whole picture for a file, a pipe or a text. There a table in Markdown is as wide as it needs to be: a row of it
    // must stay one line, or it is no table in the document.
    internal override ScreenBuffer Draw(int width) => Paint(new Plan(this, Math.Max(1, width), IsMarkdown && (PlainText.IsActive || !UI.Output.IsInteractive)));

    // Inside of another component it never leaves its place.
    internal override List<Row> RowsFor(int width) => RowKit.FromBuffer(Paint(Arrange(Math.Max(1, width))));

    private static ScreenBuffer Paint(Plan plan)
    {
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
        using IDisposable? scope = theme is null ? null : ThemeManager.Use(theme);
        if (column >= buffer.Width) return 0;
        Plan plan = Arrange(buffer.Width - column);
        plan.Paint(buffer, column, row);
        return plan.Height;
    }

    // The columns and rows that are really shown: with numbers, without the rows over the limit.
    private (List<ColumnSpec> Columns, List<Entry> Rows, TableCell[]? Footer, int Hidden, int[]? Natural, int Changes) View(int widest)
    {
        List<ColumnSpec> columns;
        List<Entry> rows;
        TableCell[]? footer;
        int[]? natural;
        int hidden, changes;
        Appears();
        lock (_gate)
        {
            (columns, rows, footer, hidden, changes) = (new List<ColumnSpec>(AllColumns()), [.. _rows], _footer, _hidden, _changes);
            natural = _numbered || _naturalLimit != widest || UI.Plain ? null : _natural;
        }

        int all = 0;
        if (_maxRows < int.MaxValue) rows.ForEach(row => all += row.Kind == RowKind.Data ? 1 : 0);
        if (all > _maxRows)
        {
            hidden += all - _maxRows;
            int left = _maxRows;
            int end = rows.FindIndex(row => row.Kind != RowKind.Data ? left <= 0 : left-- <= 0);
            if (end >= 0) rows = rows.GetRange(0, end);
        }

        if (_numbered && columns.Count > 0)
        {
            int number = 0;
            columns = [new ColumnSpec { Header = "#", Alignment = TextAlignment.Right, Tone = Tone.Muted }, .. columns];
            rows = rows.ConvertAll(row => row.Kind != RowKind.Data ? row
                : new Entry { Cells = [new TableCell(++number), .. row.Cells], Tone = row.Tone });
            if (footer is not null) footer = [new TableCell(string.Empty), .. footer];
        }

        if (IsMarkdown)
        {
            if (HasHeader && columns.Exists(column => TableCell.BreaksMarkdown(column.Header.PlainText)))
                columns = columns.ConvertAll(column => column.With(column.Header.Change(TableCell.Escape)));
            rows = rows.ConvertAll(Escaped);
            if (footer is not null) footer = Escaped(new Entry { Cells = footer }).Cells;
        }

        if (UI.Plain)
        {
            // A word is longer than its sign, so it has to be there before the columns get their widths.
            rows = rows.ConvertAll(row => new Entry { Kind = row.Kind, Cells = Array.ConvertAll(row.Cells, cell => cell.InWords()), Tone = row.Tone });
            if (footer is not null) footer = Array.ConvertAll(footer, cell => cell.InWords());
        }
        else if (columns.Exists(column => column.Overflow != Overflow.Wrap)) rows = rows.ConvertAll(row => InOneRow(row, columns));

        return (columns, rows, footer, hidden, natural, changes);
    }

    /// <summary>A column that shortens or cuts its texts has one line in every row.</summary>
    private static Entry InOneRow(Entry row, List<ColumnSpec> columns)
    {
        TableCell[] cells = row.Cells;
        for (int i = 0, c = 0; row.Kind == RowKind.Data && c < cells.Length && i < columns.Count; i += cells[c++].Columns)
        {
            TableCell one = columns[i].Overflow == Overflow.Wrap ? cells[c] : cells[c].InOneRow();
            if (ReferenceEquals(one, cells[c])) continue;
            if (ReferenceEquals(cells, row.Cells)) cells = [.. cells];
            cells[c] = one;
        }

        return ReferenceEquals(cells, row.Cells) ? row : new Entry { Kind = row.Kind, Cells = cells, Tone = row.Tone };
    }

    /// <summary>Keeps the widest cells of a picture for the next one, when nothing has changed since.</summary>
    private void Keep(int[] natural, int widest, int changes)
    {
        lock (_gate)
        {
            if (changes == _changes) (_natural, _naturalLimit) = (natural, widest);
        }
    }
}
