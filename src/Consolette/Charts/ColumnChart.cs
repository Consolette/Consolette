namespace Consolette;

/// <summary>
/// Vertical bars that grow from a base line, one for every value. Negative values grow down.
/// <code>
/// ColumnChart.From(months, m => m.Name, m => m.Sales).Height(8).Style(ColumnChartStyles.Gradient).Print();
/// </code>
/// </summary>
public sealed class ColumnChart : ValueChart<ColumnChart>
{
    private const string Eighths = "▁▂▃▄▅▆▇";

    private ColumnChartStyle _style = ColumnChartStyles.Solid;
    private int _height = 8;

    /// <summary>One column for every item of a list.</summary>
    public static ColumnChart From<T>(IEnumerable<T> items, Func<T, string> label, Func<T, double> value) =>
        Fill(new ColumnChart(), items, label, value);

    /// <summary>One bar for every entry: <c>ColumnChart.From(countries).Sorted()</c> for a dictionary of names and numbers.</summary>
    public static ColumnChart From<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> entries) where TValue : System.Numerics.INumber<TValue> =>
        From(entries, entry => RowKit.Text(entry.Key), entry => double.CreateChecked(entry.Value));

    /// <summary>Applies a look from <see cref="ColumnChartStyles"/>.</summary>
    public ColumnChart Style(ColumnChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets how many rows the columns can grow. The default is 8.</summary>
    public ColumnChart Height(int rows)
    {
        _height = Math.Max(1, rows);
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        List<ChartItem> all = Shown();
        (double low, double high) = Range(all);
        double range = high - low;
        if (all.Count == 0) return [];
        bool flat = range <= 0; // all values are 0: only the numbers, the line and the names

        // The scale at the left, when there is enough space.
        int scale = _style.Scale && width >= 30 ? Math.Max(CharacterWidth.Width(Number(high)), CharacterWidth.Width(Number(low))) + 2 : 0;
        int room = width - scale;
        int wanted = Math.Clamp(Math.Max(_style.Thin ? 1 : 3, all.Max(i => Math.Max(CharacterWidth.Width(i.Label), _style.ShowValues ? CharacterWidth.Width(Number(i.Value)) : 0))), 1, 12);
        int gap = room + 1 >= all.Count * 3 ? 1 : 0;
        int cell = Math.Clamp((room + gap) / all.Count - gap, 1, wanted);
        int shown = Math.Min(all.Count, Math.Max(1, (room + gap) / (cell + gap))); // more columns than cells: the last ones
        List<(ChartItem Item, int Index)> items = [.. all.Select((item, i) => (item, i)).Skip(all.Count - shown)];

        int below = flat ? 0 : low < 0 ? Math.Clamp((int)Math.Round(-low / range * _height), 1, Math.Max(1, _height - 1)) : 0;
        int above = high > 0 ? Math.Max(1, _height - below) : 0;
        // Numbers never touch each other: when they are too wide, first the decimals go, then the numbers.
        bool Fit(Func<double, string> text) => items.All(i => CharacterWidth.Width(text(i.Item.Value)) < cell + gap);
        Func<double, string> number = Fit(Number) ? Number : Rounded;
        bool numbers = _style.ShowValues && Fit(number);

        var rows = new List<Row>();
        for (int y = above + (numbers && (flat || above > 0) ? 1 : 0); y >= 1; y--) rows.Add(Line(y, true));
        rows.Add(Base());
        for (int y = 1; y <= below + (numbers && below > 0 ? 1 : 0); y++) rows.Add(Line(y, false));
        if (_style.ShowLabels) rows.AddRange(Labels());
        return rows;

        Row Line(int y, bool up)
        {
            int size = up ? above : below;
            double top = up ? high : low;
            Row row = Margin(y == size ? Number(top) : string.Empty);
            foreach ((ChartItem item, int index) in items)
            {
                if (index != items[0].Index) row.Put(RowKit.Space(gap), default);
                bool mine = !flat && item.Value >= 0 == up && double.IsFinite(item.Value) && item.Value != 0;
                double length = mine ? Math.Min(1, item.Value / top) * size : 0;
                string text = string.Empty;
                UiStyle style = default;
                double fill = length - (y - 1);
                if (fill > 0.0625 || (mine && y == 1))
                {
                    double share = Math.Abs(item.Value) / Math.Max(Math.Abs(high), Math.Abs(low));
                    style = item.Paint(_style.Paint, theme, index, share, size < 2 ? 1 : (y - 1.0) / (size - 1));
                    bool last = fill <= 1;
                    char glyph = last && _style.Tip != '\0' ? _style.Tip
                        : !last || !_style.Exact ? _style.Bar
                        : fill > 0.9375 ? '█'
                        : up ? Eighths[Math.Clamp((int)Math.Round(fill * 8) - 1, 0, 6)] : fill > 0.5 ? '█' : '▀';
                    text = _style.Thin ? Middle(glyph.ToString(), cell) : RowKit.Repeat(glyph, cell);
                }
                else if (numbers && (flat || mine) && y == (flat ? 1 : Math.Max(1, (int)Math.Ceiling(length - 0.0625)) + 1))
                {
                    text = Middle(number(item.Value), cell);
                    style = theme.MutedStyle;
                }

                row.Put(text, style).Put(RowKit.Space(cell - CharacterWidth.Width(text)), default);
            }

            return row;
        }

        Row Margin(string text) => scale == 0 ? [] : RowKit.Of(RowKit.Space(scale - 2 - CharacterWidth.Width(text)) + text + " ", theme.MutedStyle)
            .Put(text.Length > 0 ? "┤" : "│", theme.BorderStyle);

        Row Base()
        {
            int line = items.Count * (cell + gap) - gap;
            if (scale == 0) return RowKit.Of(RowKit.Repeat('─', line), theme.BorderStyle);
            return RowKit.Of(RowKit.Space(scale - 3) + "0 ", theme.MutedStyle).Put((below > 0 ? "┼" : "└") + RowKit.Repeat('─', line), theme.BorderStyle);
        }

        List<Row> Labels()
        {
            // A label that may wrap gets as many rows as the longest one needs.
            var names = items.Select(i => cell < 3 ? [First(i.Item.Label, cell)] : Wraps
                ? RowKit.Wrap(i.Item.Label, default, cell).ConvertAll(r => string.Concat(r.Select(s => s.Text)).Trim()) : [RowKit.Shorten(i.Item.Label, cell)]).ToList<List<string>>();
            var lines = new List<Row>();
            for (int y = 0; y < names.Max(n => n.Count); y++)
            {
                Row row = RowKit.Of(RowKit.Space(scale), default);
                foreach (List<string> name in names) row.Put(Middle(y < name.Count ? name[y] : string.Empty, cell), theme.TextStyle).Put(RowKit.Space(gap), default);
                lines.Add(row);
            }

            return lines;
        }
    }

    private static string First(string text, int width)
    {
        if (text.Length == 0) return text;
        int length = CharacterWidth.NextCluster(text, out int columns);
        return columns > width ? string.Empty : text[..length];
    }

    private static string Middle(string text, int width)
    {
        int free = Math.Max(0, width - CharacterWidth.Width(text));
        return RowKit.Space(free / 2) + text + RowKit.Space(free - free / 2);
    }
}

/// <summary>The look of a <see cref="ColumnChart"/>.</summary>
public sealed record ColumnChartStyle
{
    /// <summary>The character of the columns.</summary>
    public char Bar { get; init; } = '█';

    /// <summary>The character at the top of a column, or '\0' for none.</summary>
    public char Tip { get; init; }

    /// <summary>The top cell shows the value exact to an eighth of a cell.</summary>
    public bool Exact { get; init; }

    /// <summary>Columns are one cell wide.</summary>
    public bool Thin { get; init; }

    /// <summary>How the columns get their colors.</summary>
    public ChartPaint Paint { get; init; }

    /// <summary>Shows the numbers above the columns.</summary>
    public bool ShowValues { get; init; } = true;

    /// <summary>Shows the labels below the columns.</summary>
    public bool ShowLabels { get; init; } = true;

    /// <summary>Shows a scale at the left.</summary>
    public bool Scale { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Built-in looks for a <see cref="ColumnChart"/>.</summary>
public static class ColumnChartStyles
{
    /// <summary>The default: solid columns, exact to an eighth of a cell.</summary>
    public static ColumnChartStyle Solid { get; } = new() { Exact = true };

    /// <summary>The color flows from the bottom to the top.</summary>
    public static ColumnChartStyle Gradient { get; } = new() { Exact = true, Paint = ChartPaint.Gradient };

    /// <summary>Every column has its own color.</summary>
    public static ColumnChartStyle Colorful { get; } = new() { Exact = true, Paint = ChartPaint.Colorful };

    /// <summary>Green, yellow or red, depending on the value.</summary>
    public static ColumnChartStyle ByValue { get; } = new() { Exact = true, Paint = ChartPaint.ByValue };

    /// <summary>With a scale at the left instead of numbers.</summary>
    public static ColumnChartStyle Scale { get; } = new() { Exact = true, Scale = true, ShowValues = false };

    /// <summary>Thick lines.</summary>
    public static ColumnChartStyle Thin { get; } = new() { Bar = '┃', Thin = true };

    /// <summary>Thin lines with a dot at the top.</summary>
    public static ColumnChartStyle Lollipop { get; } = new() { Bar = '│', Tip = '●', Thin = true, Paint = ChartPaint.Colorful };

    /// <summary>Stacked small blocks.</summary>
    public static ColumnChartStyle Blocks { get; } = new() { Bar = '▆', Paint = ChartPaint.Gradient };

    /// <summary>Fine dots.</summary>
    public static ColumnChartStyle Dots { get; } = new() { Bar = '⣿' };

    /// <summary>A raster with a solid top.</summary>
    public static ColumnChartStyle Shade { get; } = new() { Bar = '▒', Tip = '█' };

    /// <summary>ASCII characters only.</summary>
    public static ColumnChartStyle Ascii { get; } = new() { Bar = '#', Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<ColumnChartStyle> All { get; } =
    [
        Solid, Gradient, Colorful, ByValue, Scale, Thin, Lollipop, Blocks, Dots, Shade, Ascii,
    ];
}
