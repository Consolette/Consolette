using System.Diagnostics.CodeAnalysis;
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
    internal TextAlignment Alignment { get; private set; }
    internal string? FormatString { get; private set; }
    internal Func<T, bool>? TonePredicate { get; private set; }
    internal Tone Tone { get; private set; } = Tone.Default;
    internal Func<T, string>? DisplaySelector { get; private set; }

    internal TableColumnBuilder(string header, Func<T, object?> valueSelector)
    {
        Header = header;
        ValueSelector = valueSelector;
        Alignment = TextAlignment.Left;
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

    /// <summary>Colors the cell with the given semantic tone when <paramref name="predicate"/> matches the row.</summary>
    public TableColumnBuilder<T> ToneWhen(Func<T, bool> predicate, Tone tone)
    {
        TonePredicate = predicate;
        Tone = tone;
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
    private readonly List<TextAlignment> _alignments = [];
    private readonly List<string?> _formats = [];
    private readonly List<Func<T, string>?> _displaySelectors = [];
    private readonly List<Tone?> _tones = [];
    private readonly List<Func<T, bool>?> _tonePredicates = [];
    private readonly IEnumerable<T> _rows;
    private readonly IAsyncEnumerable<T>? _asyncRows;
    private string? _title;
    private TableStyle? _style;
    private int _width = 80;
    private int _maxRows;
    private Func<T, object?>? _sortKey;
    private bool _sortDescending;
    private Func<T, object?>? _groupBy;
    private bool _showTotals;
    private List<T>? _rowsSourceForAlignment;

    internal DataTableBuilder(IEnumerable<T> rows)
    {
        _rows = rows;
        _asyncRows = null;
    }

    internal DataTableBuilder(IAsyncEnumerable<T> rows)
    {
        _rows = [];
        _asyncRows = rows;
    }

    /// <summary>Adds a column bound to a property or expression.</summary>
    public DataTableBuilder<T> Column(string header, Func<T, object?> selector)
    {
        _headers.Add(header);
        _selectors.Add(selector);
        _alignments.Add(TextAlignment.Left);
        _formats.Add(null);
        _displaySelectors.Add(null);
        _tones.Add(null);
        _tonePredicates.Add(null);
        return this;
    }

    /// <summary>Adds a column with fluent configuration (alignment, format, tone, custom display).</summary>
    public DataTableBuilder<T> Column(string header, Func<T, object?> selector, Action<TableColumnBuilder<T>> configure)
    {
        var builder = new TableColumnBuilder<T>(header, selector);
        configure(builder);
        return Column(builder.Header, builder.ValueSelector, builder.Alignment, builder.FormatString, builder.DisplaySelector, builder.Tone, builder.TonePredicate);
    }

    private DataTableBuilder<T> Column(string header, Func<T, object?> selector, TextAlignment alignment, string? format, Func<T, string>? displaySelector, Tone tone, Func<T, bool>? tonePredicate)
    {
        _headers.Add(header);
        _selectors.Add(selector);
        _alignments.Add(alignment);
        _formats.Add(format);
        _displaySelectors.Add(displaySelector);
        _tones.Add(tone == Tone.Default ? null : tone);
        _tonePredicates.Add(tonePredicate);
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
        var table = new Table(_headers.ToArray());

        // Column alignment (right-aligned numbers/dates by explicit .Right()).
        for (int c = 0; c < _alignments.Count; c++)
        {
            if (_alignments[c] != TextAlignment.Left)
            {
                table.SetColumnAlignment(c, _alignments[c]);
            }
        }

        // readable defaults — auto right-align numeric and bool columns
        // when the user did not pick an alignment explicitly.
        if (_rowsSourceForAlignment is { Count: > 0 } sampleRows)
        {
            for (int c = 0; c < _alignments.Count; c++)
            {
                if (_alignments[c] != TextAlignment.Left) continue;
                object? first = null;
                try { first = _selectors[c](sampleRows[0]); } catch (Exception) { }
                if (first is double or float or decimal or int or long or bool)
                {
                    table.SetColumnAlignment(c, TextAlignment.Right);
                }
            }
        }

        if (_style is { } style) table = table.WithStyle(style);
        if (_title is { } title) table = table.Title(title);
        table.MaxWidth(_width);

        // Materialize rows (async or sync).
        List<T> rows = _asyncRows is not null ? EnumerateAsync(_asyncRows).GetAwaiter().GetResult() : _rows.ToList();
        _rowsSourceForAlignment = rows;
        UiTheme theme = ThemeManager.Current;

        // Sort.
        if (_sortKey is not null)
        {
            rows = _sortDescending
                ? rows.OrderByDescending(r => _sortKey(r)).ToList()
                : rows.OrderBy(r => _sortKey(r)).ToList();
        }

        // Group.
        if (_groupBy is not null)
        {
            var groups = rows.GroupBy(_groupBy);
            foreach (var group in groups)
            {
                // Group header row (key repeated across columns; styled muted by the table).
                table.AddRow([.. Enumerable.Repeat(group.Key?.ToString() ?? "(none)", _headers.Count)]);
                foreach (T row in group)
                {
                    table.AddRow(BuildRowCells(row, theme));
                }
            }
        }
        else
        {
            // Row limit.
            int limit = _maxRows > 0 && _maxRows < rows.Count ? _maxRows : rows.Count;
            for (int i = 0; i < limit; i++)
            {
                table.AddRow(BuildRowCells(rows[i], theme));
            }
            if (_maxRows > 0 && rows.Count > _maxRows)
            {
                table.AddRow([.. Enumerable.Repeat($"and {rows.Count - _maxRows} more rows", _headers.Count)]);
            }
        }

        // Totals row.
        if (_showTotals && _selectors.Count > 0)
        {
            var totals = new string?[_headers.Count];
            for (int c = 0; c < _selectors.Count; c++)
            {
                double sum = 0;
                bool allNumeric = true;
                foreach (T row in rows)
                {
                    object? value = _selectors[c](row);
                    if (value is double d) sum += d;
                    else if (value is int i) sum += i;
                    else if (value is not null) allNumeric = false;
                }
                totals[c] = allNumeric ? sum.ToString("0.##", CultureInfo.InvariantCulture) : null;
            }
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
            else if (value is double or float or decimal or int or long)
            {
                text = ((IFormattable)value).ToString(_formats[c] ?? "0.##", CultureInfo.InvariantCulture);
            }
            else
            {
                text = value.ToString() ?? string.Empty;
            }

            // Conditional tone: ToneWhen predicate decides the semantic tone for this cell.
            UiStyle style = theme.TextStyle;
            if (_tonePredicates[c] is { } predicate)
            {
                bool match = false;
                try { match = predicate(row); } catch (Exception) { match = false; }
                if (match && _tones[c] is { } tone)
                {
                    style = ToneResolver.Resolve(tone, theme);
                }
            }
            else if (_tones[c] is { } staticTone)
            {
                style = ToneResolver.Resolve(staticTone, theme);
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

    private static async Task<List<T>> EnumerateAsync(IAsyncEnumerable<T> source)
    {
        var list = new List<T>();
        await foreach (T item in source) list.Add(item);
        return list;
    }
}