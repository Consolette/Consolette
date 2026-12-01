using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Globalization;
using System.Text.Json;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// Semantic tone for a cell (mapped to theme colors at render time).
/// </summary>
public enum Tone
{
    Default,
    Muted,
    Success,
    Warning,
    Error,
    Accent,
}

/// <summary>Maps semantic tones to concrete colors/styles from a theme.</summary>
internal static class ToneResolver
{
    public static UiStyle Resolve(Tone tone, UiTheme theme) => tone switch
    {
        Tone.Muted => theme.MutedStyle,
        Tone.Success => theme.SuccessStyle,
        Tone.Warning => theme.WarningStyle,
        Tone.Error => theme.ErrorStyle,
        Tone.Accent => theme.AccentStyle,
        _ => theme.TextStyle,
    };
}

/// <summary>
/// Fluent column configuration for <see cref="Table.From{T}"/> columns.
/// </summary>
public sealed class TableColumnBuilder<T>
{
    internal Func<T, object?> ValueSelector { get; }
    internal string Header { get; private set; }
    /// <summary>Null until the caller picks one: numbers then go right, everything else left.</summary>
    internal TextAlignment? Alignment { get; private set; }
    internal string? FormatString { get; private set; }
    internal List<(Func<T, bool> When, Tone Tone)> Rules { get; } = [];
    internal Func<T, string>? DisplaySelector { get; private set; }

    internal TableColumnBuilder(string header, Func<T, object?> valueSelector)
    {
        Header = header;
        ValueSelector = valueSelector;
    }

    /// <summary>Right-aligns the column (typical for numbers and dates).</summary>
    public TableColumnBuilder<T> Right()
    {
        Alignment = TextAlignment.Right;
        return this;
    }

    /// <summary>Centers the column.</summary>
    public TableColumnBuilder<T> Center()
    {
        Alignment = TextAlignment.Center;
        return this;
    }

    /// <summary>Left-aligns the column.</summary>
    public TableColumnBuilder<T> Left()
    {
        Alignment = TextAlignment.Left;
        return this;
    }

    /// <summary>Formats numeric values with a .NET format string (e.g. "0.0", "N2", "P1").</summary>
    public TableColumnBuilder<T> Format(string format)
    {
        FormatString = format;
        return this;
    }

    /// <summary>Colors the cell with the given semantic tone when <paramref name="predicate"/> matches the row. The first matching rule wins.</summary>
    public TableColumnBuilder<T> ToneWhen(Func<T, bool> predicate, Tone tone)
    {
        Rules.Add((predicate, tone));
        return this;
    }

    /// <summary>Replaces the displayed value with a custom string produced from the row.</summary>
    public TableColumnBuilder<T> Show(Func<T, string> displaySelector)
    {
        DisplaySelector = displaySelector;
        return this;
    }
}

/// <summary>
/// Builder for data-bound tables: columns, sorting, grouping, totals, row limits.
/// </summary>
public sealed class DataTableBuilder<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T> where T : class
{
    private readonly List<Func<T, object?>> _selectors = [];
    private readonly List<string> _headers = [];
    private readonly List<TextAlignment?> _alignments = [];
    private readonly List<string?> _formats = [];
    private readonly List<Func<T, string>?> _displaySelectors = [];
    private readonly IEnumerable<T> _rows;
    private readonly IAsyncEnumerable<T>? _asyncRows;
    private readonly List<List<(Func<T, bool> When, Tone Tone)>> _rules = [];
    private string? _title;
    private TableStyle? _style;
    private int _width = 80;
    private int _maxRows;
    private Func<T, object?>? _sortKey;
    private bool _sortDescending;
    private Func<T, object?>? _groupBy;
    private bool _showTotals;

    internal DataTableBuilder(IEnumerable<T> rows)
    {
        _rows = rows;
        _asyncRows = null;
    }

    /// <summary>
    /// Default columns: one per public property, in declaration order, for the
    /// property's type (number right-aligned, DateTime formatted, bool as a mark).
    /// Used when the caller gives no .Column at all.
    /// </summary>
    private void ApplyDefaultColumns()
    {
        PropertyInfo[] props = typeof(T).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        foreach (PropertyInfo p in props)
        {
            _headers.Add(p.Name);
            _selectors.Add(row => p.GetValue(row));
            _alignments.Add(null);
            _formats.Add(null);
            _displaySelectors.Add(null);
            _rules.Add([]);
        }
    }

    internal DataTableBuilder(IAsyncEnumerable<T> rows)
    {
        _rows = [];
        _asyncRows = rows;
    }

    /// <summary>Adds a column bound to a property or expression.</summary>
    public DataTableBuilder<T> Column(string header, Func<T, object?> selector) => Column(header, selector, _ => { });

    /// <summary>Adds a column with fluent configuration (alignment, format, tone, custom display).</summary>
    public DataTableBuilder<T> Column(string header, Func<T, object?> selector, Action<TableColumnBuilder<T>> configure)
    {
        var builder = new TableColumnBuilder<T>(header, selector);
        configure(builder);
        _headers.Add(builder.Header);
        _selectors.Add(builder.ValueSelector);
        _alignments.Add(builder.Alignment);
        _formats.Add(builder.FormatString);
        _displaySelectors.Add(builder.DisplaySelector);
        _rules.Add(builder.Rules);
        return this;
    }

    /// <summary>Sets the table title.</summary>
    public DataTableBuilder<T> Title(string title)
    {
        _title = title;
        return this;
    }

    /// <summary>Sets the table style (one of <see cref="TableStyles"/> or a custom variant).</summary>
    public DataTableBuilder<T> Style(TableStyle style)
    {
        _style = style;
        return this;
    }

    /// <summary>Limits the rendered width.</summary>
    public DataTableBuilder<T> Width(int width)
    {
        _width = width;
        return this;
    }

    /// <summary>Limits the number of rows rendered; shows "and N more rows" when truncated.</summary>
    public DataTableBuilder<T> MaxRows(int maxRows)
    {
        _maxRows = maxRows;
        return this;
    }

    /// <summary>Sorts rows by the given key (ascending).</summary>
    public DataTableBuilder<T> SortBy<TKey>(Func<T, TKey> keySelector)
    {
        _sortKey = keySelector is null ? null : r => keySelector(r);
        _sortDescending = false;
        return this;
    }

    /// <summary>Sorts rows by the given key (descending).</summary>
    public DataTableBuilder<T> SortByDescending<TKey>(Func<T, TKey> keySelector)
    {
        _sortKey = keySelector is null ? null : r => keySelector(r);
        _sortDescending = true;
        return this;
    }

    /// <summary>Groups rows by the given key and renders a group header row per group.</summary>
    public DataTableBuilder<T> GroupBy<TKey>(Func<T, TKey> keySelector)
    {
        _groupBy = keySelector is null ? null : r => keySelector(r);
        return this;
    }

    /// <summary>Shows a totals row at the bottom (sums numeric columns).</summary>
    public DataTableBuilder<T> Totals()
    {
        _showTotals = true;
        return this;
    }

    /// <summary>Renders the table and returns the number of screen rows used.</summary>
    public int Print()
    {
        var table = Build();
        return UI.Table(table);
    }

    /// <summary>Builds the underlying <see cref="Table"/> (for custom rendering).</summary>
    public Table Build()
    {
        if (_selectors.Count == 0)
        {
            ApplyDefaultColumns();
        }

        var table = new Table(_headers.ToArray());

        // Materialize rows (async or sync).
        List<T> rows = _asyncRows is not null ? EnumerateAsync(_asyncRows).GetAwaiter().GetResult() : _rows.ToList();
        UiTheme theme = ThemeManager.Current;

        // Alignment: what the caller picked, else numbers to the right.
        for (int c = 0; c < _headers.Count; c++)
        {
            bool number = _displaySelectors[c] is null && IsNumber(rows.Select(_selectors[c]).FirstOrDefault(v => v is not null));
            table.SetColumnAlignment(c, _alignments[c] ?? (number ? TextAlignment.Right : TextAlignment.Left));
        }

        if (_style is { } style) table = table.WithStyle(style);
        if (_title is { } title) table = table.Title(title);
        table.MaxWidth(_width);

        // Sort.
        if (_sortKey is not null)
        {
            rows = _sortDescending
                ? rows.OrderByDescending(r => _sortKey(r)).ToList()
                : rows.OrderBy(r => _sortKey(r)).ToList();
        }

        // Row limit: applies to data rows, also inside groups.
        int hidden = _maxRows > 0 ? Math.Max(0, rows.Count - _maxRows) : 0;
        if (hidden > 0) table.Caption($"and {hidden} more {(hidden == 1 ? "row" : "rows")}");

        if (_groupBy is not null)
        {
            // Limit after grouping, so the visible rows are the first ones on the screen.
            var visible = rows.GroupBy(_groupBy).SelectMany(g => g).Take(rows.Count - hidden);
            foreach (var group in visible.GroupBy(_groupBy))
            {
                // Group header row: the name once, in the first column.
                var header = new TableContent[_headers.Count];
                Array.Fill(header, new TableContent.PlainText(string.Empty));
                header[0] = new TableContent.Styled(group.Key?.ToString() ?? "(none)", theme.AccentStyle.WithBold(true));
                table.AddRow(header);
                foreach (T row in group) table.AddRow(BuildRowCells(row, theme));
            }
        }
        else
        {
            foreach (T row in rows.Take(rows.Count - hidden)) table.AddRow(BuildRowCells(row, theme));
        }

        // Totals row.
        if (_showTotals && _selectors.Count > 0)
        {
            var totals = new string?[_headers.Count];
            for (int c = 0; c < _selectors.Count; c++)
            {
                object?[] values = rows.Select(_selectors[c]).Where(v => v is not null).ToArray();
                if (values.Length > 0 && values.All(IsNumber))
                {
                    string format = _formats[c] ?? "0.##";
                    totals[c] = values.All(v => v is not (double or float))
                        ? values.Sum(v => Convert.ToDecimal(v, CultureInfo.InvariantCulture)).ToString(format, CultureInfo.InvariantCulture)
                        : values.Sum(v => Convert.ToDouble(v, CultureInfo.InvariantCulture)).ToString(format, CultureInfo.InvariantCulture);
                }
            }
            totals[0] ??= "Total";
            table.Footer([.. totals.Select(t => t ?? "")]);
        }

        return table;
    }

    private TableContent[] BuildRowCells(T row, UiTheme theme)
    {
        var cells = new TableContent[_headers.Count];
        for (int c = 0; c < _headers.Count; c++)
        {
            object? value = _selectors[c](row);
            string text;
            if (_displaySelectors[c] is { } display)
            {
                text = display(row);
            }
            else if (value is null)
            {
                text = "–"; // muted dash for null
            }
            else if (value is DateTime dt)
            {
                text = dt.ToString(_formats[c] ?? "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            }
            else if (value is DateTimeOffset dto)
            {
                text = dto.ToString(_formats[c] ?? "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            }
            else if (value is IFormattable formattable && _formats[c] is { } format)
            {
                text = formattable.ToString(format, CultureInfo.InvariantCulture);
            }
            else if (value is bool b)
            {
                // readable defaults — a check mark / word, not "True".
                text = _formats[c] ?? (b ? "✓" : "✗");
            }
            else if (value is double or float)
            {
                // Doubles and floats always show at least one decimal place: 41.5, 12.0, 0.0.
                text = ((IFormattable)value).ToString(_formats[c] ?? "0.0", CultureInfo.InvariantCulture);
            }
            else if (value is decimal or int or long)
            {
                // Decimals, ints and longs use the user's format or a default that shows the value as-is.
                text = ((IFormattable)value).ToString(_formats[c] ?? "0.##", CultureInfo.InvariantCulture);
            }
            else
            {
                text = value.ToString() ?? string.Empty;
            }

            // Conditional tone: ToneWhen predicate decides the semantic tone for this cell.
            UiStyle style = theme.TextStyle;
            if (_rules[c].FirstOrDefault(rule => rule.When(row)) is { When: not null } match)
            {
                style = ToneResolver.Resolve(match.Tone, theme);
            }
            else if (value is null)
            {
                style = theme.MutedStyle; // null = muted dash
            }

            cells[c] = style == theme.TextStyle
                ? new TableContent.PlainText(text)
                : new TableContent.Styled(text, style);
        }
        return cells;
    }

    private static bool IsNumber(object? value) =>
        value is double or float or decimal or int or long or short or byte or uint or ulong;

    private static async Task<List<T>> EnumerateAsync(IAsyncEnumerable<T> source)
    {
        var list = new List<T>();
        await foreach (T item in source) list.Add(item);
        return list;
    }
}