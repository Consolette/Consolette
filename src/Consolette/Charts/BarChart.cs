namespace Consolette;

/// <summary>
/// Horizontal bars, one for every value. Negative values grow to the left of a zero line.
/// <code>
/// BarChart.From(servers, s => s.Name, s => s.Cpu).Max(100).Unit("%").Style(BarChartStyles.Gradient).Print();
/// </code>
/// </summary>
public sealed partial class BarChart : ValueChart<BarChart>
{
    private BarChartStyle _style = BarChartStyles.Solid;
    private char? _glyph;
    private bool _percent;

    /// <summary>One bar for every item of a list.</summary>
    public static BarChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, double> value) =>
        Fill(new BarChart(), items, label, value);

    /// <summary>One bar for every entry: <c>BarChart.From(countries).Sorted()</c> for a dictionary of names and numbers.</summary>
    public static BarChart From<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> entries) where TValue : System.Numerics.INumber<TValue> =>
        From(entries, entry => RowKit.Text(entry.Key), entry => double.CreateChecked(entry.Value));

    /// <summary>Applies a look from <see cref="BarChartStyles"/>.</summary>
    public BarChart Style(BarChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>Sets the character of the bars. It wins over the look.</summary>
    public BarChart Glyph(char glyph)
    {
        _glyph = glyph;
        return Redrawn();
    }

    /// <summary>Writes the share of the total behind every number.</summary>
    public BarChart Percent(bool show = true)
    {
        _percent = show;
        return Redrawn();
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        List<ChartItem> items = Shown();
        return items.Any(i => i.Parts is not null) ? Several(items, width, theme) : Bars(items, width, theme);
    }

    /// <summary>One row for every item. A free row stands between two groups.</summary>
    private List<Row> Bars(List<ChartItem> items, int width, UiTheme theme, int group = 1)
    {
        if (items.Count == 0) return RowKit.NoData(theme);
        (double low, double high) = Range(items);
        string[] numbers = Numbers(items);
        BarRoom room = Share(width, items.Max(i => CharacterWidth.Width(i.Label)), low, high, Widest(true), Widest(false));

        double largest = 1e-12; // for the color of every bar
        foreach (ChartItem item in items)
            if (double.IsFinite(item.Value)) largest = Math.Max(largest, Math.Abs(item.Value));
        var rows = new List<Row>();
        for (int i = 0; i < items.Count; i++)
        {
            if (group > 1 && i > 0 && i % group == 0) rows.Add(Empty([], room, theme));
            List<Row> names = Label(items[i].Label, room.Name, _style.LabelColor is { } l ? l : theme.TextStyle);
            rows.Add(OneBar(names[0], items[i], i, room.Number > 0 ? numbers[i] : string.Empty, largest, room, theme));
            rows.AddRange(names.Skip(1).Select(name => Empty(name, room, theme)));
        }

        return rows;

        // The numbers of negative bars stand left of them.
        int Widest(bool negative)
        {
            int widest = 0;
            for (int i = 0; i < items.Count; i++)
                if (items[i].Value < 0 == negative) widest = Math.Max(widest, CharacterWidth.Width(numbers[i]));
            return widest > 0 ? widest + 1 : 0;
        }
    }

    private string[] Numbers(List<ChartItem> items)
    {
        if (!_style.ShowValues) return [.. items.Select(_ => string.Empty)];
        double total = _percent ? items.Sum(i => ChartNumbers.Part(i.Value)) : 0;
        return [.. items.Select(i => total > 0 && double.IsFinite(i.Value) ? $"{Number(i.Value)} ({ValueFormat.Percent(i.Value, total, 0)})" : Number(i.Value))];
    }

    private Row OneBar(Row name, ChartItem item, int index, string value, double largest, BarRoom room, UiTheme theme)
    {
        UiStyle style = _style.ValueColor is { } v ? v : theme.MutedStyle;
        int size = CharacterWidth.Width(value);
        if (!room.HasBars) return name.Pad(room.Name + room.Number - size).Put(value, item.Color is { } own ? own : style);

        Row row = name.Pad(room.Name + 1), bar = Bar(item, index, largest, room, theme);
        if (item.Value < 0)
        {
            string text = size > 0 ? value + " " : string.Empty;
            return row.Put(RowKit.Space(room.Before - bar.Columns() - CharacterWidth.Width(text)), default).Put(text, style).Put(bar).Put("│", theme.BorderStyle);
        }

        row = Empty(row, room, theme);
        return _style.Inside && size > 0 && bar.Columns() >= size + 2 ? row.Put(Inside(bar, value)) : row.Put(bar).Put(size > 0 ? " " + value : string.Empty, style);
    }

    /// <summary>The label in one row, or in several ones when it may wrap.</summary>
    private List<Row> Label(string text, int width, UiStyle style) =>
        Wraps ? RowKit.Wrap(text, style, width) : [RowKit.Of(RowKit.Shorten(text, width), style)];

    private Row Bar(ChartItem item, int index, double largest, BarRoom room, UiTheme theme)
    {
        bool toTheLeft = item.Value < 0;
        int most = toTheLeft ? room.Left : room.Right;
        double length = room.Length(item.Value), size = room.Part(item.Value), share = Limit is > 0 || size == 0 ? size : Math.Abs(item.Value) / largest;
        string full = _glyph?.ToString() ?? _style.Bar;
        string text = Fill(length, full, EndsOf(room, toTheLeft, theme), toTheLeft ? string.Empty : _style.Tip, length > 0);
        if (toTheLeft && text.Length > 1 && text[^1] != full[0]) text = text[^1] + text[..^1]; // the part of a cell is at the other end
        Row bar;
        if (_style.Paint == ChartPaint.Gradient && item.Color is null && item.Tone == Tone.Default)
            bar = RowKit.Paint(text, theme.Gradient, default, 0, most);
        else
        {
            UiStyle style = UiStyle.Plain.Color(_style.BarColor is { } own && item.Color is null ? own : item.Paint(_style.Paint, theme, index, share, size));
            bar = RowKit.Of(text, _style.Dim ? style.Dim() : style);
        }

        int free = most - CharacterWidth.Width(text);
        if (toTheLeft || free <= 0) return bar;
        if (_style.Track.Length > 0) return bar.Put(RowKit.Repeat(_style.Track[0], free), theme.BorderStyle);
        return _style.Trough ? bar.On(theme.Surface).Put(RowKit.Space(free), UiStyle.Plain.On(theme.Surface)) : bar;
    }

    /// <summary>A bar of this length. The last cell can be filled in part.</summary>
    internal static string Fill(double length, string full, string ends, string tip, bool atLeastOne)
    {
        if (tip.Length > 0)
        {
            int cells = Math.Max(atLeastOne ? 1 : 0, (int)Math.Round(length));
            return cells == 0 ? string.Empty : RowKit.Repeat(full[0], cells - 1) + tip;
        }

        if (ends.Length == 0) return RowKit.Repeat(full[0], Math.Max(atLeastOne ? 1 : 0, (int)Math.Round(length)));
        int parts = (int)Math.Round(length * (ends.Length + 1));
        if (atLeastOne) parts = Math.Max(1, parts);
        int whole = Math.DivRem(parts, ends.Length + 1, out int rest);
        return RowKit.Repeat(full[0], whole) + (rest > 0 ? ends[rest - 1].ToString() : string.Empty);
    }

    /// <summary>Writes the value into the end of a filled bar.</summary>
    private static Row Inside(Row bar, string value)
    {
        int keep = bar.Columns() - CharacterWidth.Width(value) - 1;
        var row = new Row();
        int used = 0;
        UiColor last = bar[^1].Style.Foreground;
        foreach (TextSegment segment in bar)
        {
            int columns = Math.Min(CharacterWidth.Width(segment.Text), keep - used);
            if (columns <= 0) break;
            row.Put(RowKit.Space(columns), UiStyle.Plain.On(segment.Style.Foreground));
            used += columns;
        }

        return row.Put(value + " ", RowKit.Filled(last).Bold());
    }
}
