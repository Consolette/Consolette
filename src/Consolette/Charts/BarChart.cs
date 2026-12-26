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
        return this;
    }

    /// <summary>Sets the character of the bars. It wins over the look.</summary>
    public BarChart Glyph(char glyph)
    {
        _glyph = glyph;
        return this;
    }

    /// <summary>Writes the share of the total behind every number.</summary>
    public BarChart Percent(bool show = true)
    {
        _percent = show;
        return this;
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
        (double low, double high) = Range(items);
        double range = high - low;
        if (items.Count == 0) return [];

        double total = _percent ? items.Sum(i => ChartNumbers.Part(i.Value)) : 0;
        string[] numbers = [.. items.Select(i => !_style.ShowValues ? string.Empty
            : total > 0 && double.IsFinite(i.Value) ? $"{Number(i.Value)} ({ValueFormat.Percent(i.Value, total, 0)})" : Number(i.Value))];
        int number = numbers.Max(CharacterWidth.Width);
        int label = Math.Min(items.Max(i => CharacterWidth.Width(i.Label)), Math.Max(1, width / 3));
        if (width - label - 2 - number < 6) number = 0; // in a very narrow window the bar says more than the number
        int room = Math.Max(1, width - label - 1 - (number > 0 ? number + 1 : 0));
        int left = low < 0 ? Math.Clamp((int)Math.Round(-low / range * room), 1, Math.Max(1, room - 1)) : 0;
        if (low < 0 && number > 0) // the numbers of negative bars stand left of them
            (room, left) = (Math.Max(2, room), Math.Min(room - 1, Math.Max(left, number + 2)));
        int right = Math.Max(1, room - left - (left > 0 ? 1 : 0));

        UiStyle labelStyle = _style.LabelColor is { } l ? l : theme.TextStyle;
        UiStyle valueStyle = _style.ValueColor is { } v ? v : theme.MutedStyle;
        double largest = 1e-12; // for the color of every bar
        foreach (ChartItem item in items)
            if (double.IsFinite(item.Value)) largest = Math.Max(largest, Math.Abs(item.Value));
        var rows = new List<Row>();
        for (int i = 0; i < items.Count; i++)
        {
            ChartItem item = items[i];
            string value = number > 0 ? numbers[i] : string.Empty;
            double size = !double.IsFinite(item.Value) ? 0 : item.Value >= 0 ? Math.Min(1, high > 0 ? item.Value / high : 0) : Math.Min(1, item.Value / low);
            if (group > 1 && i > 0 && i % group == 0) rows.Add(left > 0 ? RowKit.Of(RowKit.Space(label + 1 + left), default).Put("│", theme.BorderStyle) : []);
            List<Row> names = Label(item.Label, label, labelStyle);
            Row row = names[0].Pad(label + 1);
            if (left > 0)
            {
                int free = left - (value.Length > 0 && item.Value < 0 ? CharacterWidth.Width(value) + 1 : 0);
                Row bar = item.Value < 0 ? Bar(item, i, size, largest, Math.Max(1, free), theme, true) : [];
                string text = item.Value < 0 && value.Length > 0 ? value + " " : string.Empty;
                row.Put(RowKit.Space(left - bar.Columns() - CharacterWidth.Width(text)), default).Put(text, valueStyle).Put(bar);
                row.Put("│", theme.BorderStyle);
            }

            if (item.Value >= 0 || left == 0)
            {
                Row bar = Bar(item, i, Math.Max(0, item.Value) == 0 ? 0 : size, largest, right, theme, false);
                if (_style.Inside && value.Length > 0 && bar.Columns() >= CharacterWidth.Width(value) + 2) row.Put(Inside(bar, value));
                else row.Put(bar).Put(value.Length > 0 ? " " + value : string.Empty, valueStyle);
            }

            rows.Add(row);
            rows.AddRange(names.Skip(1).Select(name => left > 0 ? name.Pad(label + 1 + left).Put("│", theme.BorderStyle) : name));
        }

        return rows;
    }

    /// <summary>The label in one row, or in several ones when it may wrap.</summary>
    private List<Row> Label(string text, int width, UiStyle style) =>
        Wraps ? RowKit.Wrap(text, style, width) : [RowKit.Of(RowKit.Shorten(text, width), style)];

    private Row Bar(ChartItem item, int index, double size, double largest, int room, UiTheme theme, bool toTheLeft)
    {
        double share = Limit is > 0 || size == 0 ? size : Math.Abs(item.Value) / largest;
        string full = _glyph?.ToString() ?? _style.Bar;
        string text = Fill(size * room, full, toTheLeft ? string.Empty : _style.Ends, toTheLeft ? string.Empty : _style.Tip, size > 0);
        Row bar;
        if (_style.Paint == ChartPaint.Gradient && item.Color is null && item.Tone == Tone.Default)
            bar = RowKit.Paint(text, theme.Gradient, default, 0, room);
        else
        {
            UiStyle style = UiStyle.Plain.Color(_style.BarColor is { } own && item.Color is null ? own : item.Paint(_style.Paint, theme, index, share, size));
            bar = RowKit.Of(text, _style.Dim ? style.Dim() : style);
        }

        int free = room - CharacterWidth.Width(text);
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
