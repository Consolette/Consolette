using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A table that is made from a list. It reads the list every time it is drawn, so in a live picture it always
/// shows the current data.
/// <code>
/// Table.From(servers)
///     .Column("Service", s => s.Name)
///     .Column("CPU", s => s.Cpu, c => c.Format("0.0").ToneWhen(s => s.Cpu > 90, Tone.Error))
///     .SortByDescending(s => s.Cpu)
///     .Style(TableStyles.Rounded)
///     .Print();
/// </code>
/// </summary>
public sealed partial class DataTable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T> : UiComponent
{
    private readonly Func<IEnumerable<T>> _items;
    private readonly List<TableColumn<T>> _columns = [];
    private readonly List<Action<Table>> _settings = [];
    private readonly List<(Func<T, bool> When, Tone Tone)> _rowTones = [];
    private Func<IEnumerable<T>, IEnumerable<T>>? _sort;
    private Func<T, object?>? _group;
    private Func<T, bool>? _filter;
    private int _maxRows = int.MaxValue;
    private bool _totals;

    internal DataTable(Func<IEnumerable<T>> items) => _items = items;

    /// <summary>The table of a grid: the same columns and the same colors.</summary>
    internal DataTable(Func<IEnumerable<T>> items, List<TableColumn<T>> columns, List<(Func<T, bool> When, Tone Tone)> rowTones)
        : this(items) => (_columns, _rowTones) = (columns, rowTones);

    /// <summary>Adds a column.</summary>
    public DataTable<T> Column(StyledLine header, Func<T, object?> value) => Column(header, value, _ => { });

    /// <summary>Adds a column with a text: <c>.Column("File", f => $"{f.Name} ({f.Length:bytes})")</c>.</summary>
    public DataTable<T> Column(StyledLine header, Func<T, StyledLine?> text) => Column(header, text, _ => { });

    /// <summary>Adds a column with a text and sets how it looks.</summary>
    public DataTable<T> Column(StyledLine header, Func<T, StyledLine?> text, Action<TableColumn<T>> configure)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Column(header, (Func<T, object?>)(item => text(item)?.AsValue), configure);
    }

    /// <summary>Adds a column and sets how it looks: <c>c => c.Right().Format("0.0").ToneWhen(...)</c>.</summary>
    public DataTable<T> Column(StyledLine header, Func<T, object?> value, Action<TableColumn<T>> configure)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(configure);
        var column = new TableColumn<T>(header, value);
        configure(column);
        _columns.Add(column);
        return this;
    }

    /// <summary>Shows only the items for which this is true. With several conditions an item must fit all of them.</summary>
    public DataTable<T> Where(Func<T, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        _filter = _filter is { } before ? item => before(item) && condition(item) : condition;
        return this;
    }

    /// <summary>Sorts the rows, smallest first.</summary>
    public DataTable<T> SortBy<TKey>(Func<T, TKey> key)
    {
        _sort = items => items.OrderBy(key);
        return this;
    }

    /// <summary>Sorts the rows, largest first.</summary>
    public DataTable<T> SortByDescending<TKey>(Func<T, TKey> key)
    {
        _sort = items => items.OrderByDescending(key);
        return this;
    }

    /// <summary>Puts rows with the same value together, under a heading.</summary>
    public DataTable<T> GroupBy<TKey>(Func<T, TKey> key)
    {
        _group = item => key(item);
        return this;
    }

    /// <summary>Colors a whole row when the condition is true. The first rule that fits wins.</summary>
    public DataTable<T> RowTone(Func<T, bool> condition, Tone tone)
    {
        _rowTones.Add((condition, tone));
        return this;
    }

    /// <summary>
    /// Adds a last row with the sum of every column of numbers or durations. Columns with a name like "Id" have none; take out
    /// others with <c>c => c.NoTotal()</c>.
    /// </summary>
    public DataTable<T> Totals(bool show = true)
    {
        _totals = show;
        return this;
    }

    /// <summary>Shows only the first rows and a note how many more there are.</summary>
    public DataTable<T> MaxRows(int rows)
    {
        _maxRows = Math.Max(0, rows);
        return this;
    }

    /// <summary>Applies a look from <see cref="TableStyles"/>.</summary>
    public DataTable<T> Style(TableStyle style) => Set(t => t.Style(style));

    /// <summary>Sets the title.</summary>
    public DataTable<T> Title(StyledLine title) => Set(t => t.Title(title));

    /// <summary>Puts the title on the left, in the middle or on the right.</summary>
    public DataTable<T> TitleAt(TextAlignment alignment) => Set(t => t.TitleAt(alignment));

    /// <summary>Sets a note under the table.</summary>
    public DataTable<T> Caption(StyledLine caption) => Set(t => t.Caption(caption));

    /// <summary>Sets the largest width. Without it the table uses what it needs, at most the window.</summary>
    public DataTable<T> Width(int columns) => Set(t => t.Width(columns));

    /// <summary>Uses the whole width.</summary>
    public DataTable<T> Expand(bool expand = true) => Set(t => t.Expand(expand));

    /// <summary>Puts a number in front of every row.</summary>
    public DataTable<T> Numbered(bool numbered = true) => Set(t => t.Numbered(numbered));

    /// <summary>Shows or hides the header.</summary>
    public DataTable<T> ShowHeader(bool show) => Set(t => t.ShowHeader(show));

    /// <summary>Stays a table in the narrowest window. Without it a very narrow table turns into a list.</summary>
    public DataTable<T> KeepColumns(bool keep = true) => Set(t => t.KeepColumns(keep));

    private DataTable<T> Set(Action<Table> setting)
    {
        _settings.Add(setting);
        return this;
    }

    /// <summary>Makes the table from the data as it is now.</summary>
    public Table Build() => Build(_items());

    /// <summary>The table of the picture that is drawn now. The data is read once for all of it.</summary>
    private Table Current()
    {
        long picture = DrawPass.Number;
        if (picture == 0) return Build();
        if (_built is { } ready && ready.Picture == picture) return ready.Table;
        Table table = Build();
        _built = new Built(picture, table);
        return table;
    }

    private sealed record Built(long Picture, Table Table);

    private Built? _built;

    /// <summary>The items in their order, and the columns.</summary>
    private (List<T> Items, List<TableColumn<T>> Columns) Read(IEnumerable<T> source)
    {
        List<T> items = _filter is null ? [.. source] : [.. source.Where(_filter)];
        List<TableColumn<T>> columns = _columns.Count > 0 ? _columns : TableDefaults.Columns(items);
        return (_sort is null ? items : [.. _sort(items)], columns);
    }

    private Table Build(IEnumerable<T> source)
    {
        (List<T> items, List<TableColumn<T>> columns) = Read(source);
        var table = new Table();
        foreach (TableColumn<T> column in columns) table.AddColumn(column.Spec);
        if (_columns.Count == 0 && columns.TrueForAll(column => column.Spec.Header.PlainText.Length == 0)) table.ShowHeader(false);

        List<T> all = items;
        if (_group is not null) items = [.. items.GroupBy(_group).SelectMany(group => group)]; // the limit counts what stands on the screen
        if (items.Count > _maxRows)
        {
            table.Hide(items.Count - _maxRows);
            items = items[.._maxRows];
        }

        void Add(T item)
        {
            var cells = new object?[columns.Count];
            for (int c = 0; c < cells.Length; c++) cells[c] = Cell(columns[c], item);
            table.Row(cells);
            foreach ((Func<T, bool> when, Tone tone) in _rowTones)
            {
                if (!when(item)) continue;
                table.Highlight(tone);
                break;
            }
        }

        if (_group is null) items.ForEach(Add);
        else
        {
            foreach (IGrouping<object?, T> group in items.GroupBy(_group))
            {
                table.Section(group.Key switch { null => Said("(none)"), bool yes => yes.ToString(), object key => RowKit.Text(key) });
                foreach (T item in group) Add(item);
            }
        }

        if (_totals) table.Footer(Sums(columns, all));
        foreach (Action<Table> setting in _settings) setting(table);
        return table;
    }

    internal static TableCell Cell(TableColumn<T> column, T item)
    {
        TableCell cell = TableCell.From(column.Shown is null ? column.Value(item) : column.Shown(item), column.Spec.Format);
        foreach ((Func<T, bool> when, Tone tone) in column.Rules)
            if (when(item)) return cell.Tone(tone);
        return cell;
    }

    private static object?[] Sums(List<TableColumn<T>> columns, List<T> items)
    {
        var sums = new object?[columns.Count];
        for (int c = 0; c < sums.Length; c++)
        {
            sums[c] = string.Empty;
            if (columns[c].HasTotal && TableSum.Of(items.ConvertAll(item => columns[c].Value(item))) is { } sum) sums[c] = new TableCell(sum, columns[c].Spec.Format);
        }

        if (sums.Length > 0 && sums[0] is string) sums[0] = Said("Total");
        return sums;
    }

    /// <summary>Measures the size the table wants at the given maximum width.</summary>
    public override (int Width, int Height) Measure(int availableWidth) => Current().Measure(availableWidth);

    /// <summary>Draws the table into the rectangle and returns the rows used.</summary>
    public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height) =>
        Current().RenderComponent(buffer, x, y, width, height);

    internal override ScreenBuffer Draw(int width) => Current().Draw(width);

    internal override List<Row> RowsFor(int width) => Current().RowsFor(width);

    // The settings say it, so the data is not read for that.
    internal override bool IsWide => Build([]).IsWide;

    internal override int HeadRows(int width) => Current().HeadRows(width);
}

public sealed partial class Table
{
    /// <summary>
    /// A table from CSV text. The first line has the names of the columns. The separator (comma, semicolon,
    /// tab or "|") is found by itself. Columns with only numbers stand right. For a file:
    /// <c>Table.FromCsv(File.ReadAllText("sales.csv"))</c>.
    /// </summary>
    public static Table FromCsv(string text, char? separator = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        NoFileName(text, "FromCsv", ".csv", ".tsv", ".txt");
        List<string[]> records = ReadCsv(text.TrimStart('\ufeff'), separator);
        if (records.Count == 0) return new Table();
        Table table = Named(records[0]);
        table._columns.ForEach(column => column.IsRead = true);
        for (int i = 1; i < records.Count; i++) table.Row(records[i]);
        for (int c = 0; c < records[0].Length; c++)
        {
            string[] cells = [.. records.Skip(1).Where(r => r.Length > c && r[c].Length > 0).Select(r => r[c])];
            if (cells.Length > 0 && cells.All(cell => double.TryParse(cell, NumberStyles.Float, CultureInfo.InvariantCulture, out _)))
                table._columns[c].Alignment = TextAlignment.Right;
        }

        return table;
    }

    /// <summary>A table with the names that the data has.</summary>
    private static Table Named(IEnumerable<string> names)
    {
        var table = new Table();
        table._columns.AddRange(names.Select(name => new ColumnSpec { Header = name, Name = name }));
        return table;
    }

    /// <summary>The name of a file is no data. Without this check the table would show the name.</summary>
    private static void NoFileName(string text, string method, params ReadOnlySpan<string> endings)
    {
        ReadOnlySpan<char> name = text.AsSpan().Trim();
        if (name.ContainsAny('\n', '\r') || name.ContainsAny(Separators)) return;
        foreach (string ending in endings)
        {
            if (name.Length > ending.Length && name.EndsWith(ending, StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"\"{name}\" is the name of a file. Use Table.{method}(File.ReadAllText(path)).");
        }
    }

    private static readonly char[] Separators = [',', ';', '\t', '|'];

    /// <summary>The separator that stands most often in the names of the columns, outside of quotes.</summary>
    private static char MostUsed(string text)
    {
        var counts = new int[Separators.Length];
        bool quoted = false;
        foreach (char c in text)
        {
            if (c == '"') quoted = !quoted;
            else if (c == '\n' && !quoted) break;
            else if (!quoted && Array.IndexOf(Separators, c) is >= 0 and int at) counts[at]++;
        }

        return Separators[Array.IndexOf(counts, counts.Max())];
    }

    /// <summary>Reads CSV: fields in quotes can hold separators, quotes and new lines.</summary>
    internal static List<string[]> ReadCsv(string text, char? separator)
    {
        char split = separator ?? MostUsed(text);
        var records = new List<string[]>();
        var record = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;

        void EndField()
        {
            record.Add(field.ToString());
            field.Clear();
        }

        void EndRecord()
        {
            EndField();
            if (record.Count > 1 || record[0].Length > 0) records.Add([.. record]);
            record.Clear();
        }

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted && c == '"' && i + 1 < text.Length && text[i + 1] == '"') field.Append(text[++i]);
            else if (c == '"' && (quoted || field.Length == 0)) quoted = !quoted;
            else if (quoted) field.Append(c);
            else if (c == split) EndField();
            else if (c == '\n') EndRecord();
            else if (c != '\r') field.Append(c);
        }

        if (field.Length > 0 || record.Count > 0) EndRecord();
        return records;
    }

    /// <summary>
    /// A table from JSON: a list of objects (one row for each) or one object (name and value). Lines with one
    /// object each work too. For a file: <c>Table.FromJson(File.ReadAllText("sales.json"))</c>.
    /// </summary>
    public static Table FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        NoFileName(json, "FromJson", ".json", ".jsonl");
        var items = new List<JsonElement>();
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json), new JsonReaderOptions
        {
            AllowMultipleValues = true,
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });
        try
        {
            while (reader.Read()) items.Add(JsonElement.ParseValue(ref reader));
        }
        catch (JsonException problem)
        {
            // JsonView shows broken JSON with a mark at the place.
            throw new FormatException($"This is not JSON: line {problem.LineNumber + 1}, column {problem.BytePositionInLine + 1}. UI.Json(text) shows the place.", problem);
        }

        if (items is [{ ValueKind: JsonValueKind.Array } list]) items = [.. list.EnumerateArray()];
        else if (items is [{ ValueKind: JsonValueKind.Object } one])
        {
            var facts = new Table("Name", "Value");
            foreach (JsonProperty property in one.EnumerateObject()) facts.Row(property.Name, JsonValue(property.Value));
            return facts;
        }

        var names = new List<string>();
        foreach (JsonElement item in items.Where(item => item.ValueKind == JsonValueKind.Object))
            foreach (JsonProperty property in item.EnumerateObject())
                if (!names.Contains(property.Name)) names.Add(property.Name);

        Table table = names.Count == 0 ? new Table("Value") : Named(names);
        foreach (JsonElement item in items)
        {
            table.Row(item.ValueKind == JsonValueKind.Object
                ? [.. names.Select(name => item.TryGetProperty(name, out JsonElement value) ? JsonValue(value) : null)]
                : [JsonValue(item)]);
        }

        return table;
    }

    /// <summary>A value of JSON as a value for a cell. A number looks exactly as it was written.</summary>
    internal static object? JsonValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => new TableCell(value.GetDouble()).WithText(value.GetRawText()),
        _ => new TableCell(value.GetRawText()).WithValue(value.Clone()),
    };
}
