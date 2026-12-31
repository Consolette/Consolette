namespace Consolette;

/// <summary>
/// Vertical bars that grow from a base line, one for every value. Negative values grow down.
/// <code>
/// ColumnChart.From(months, m => m.Name, m => m.Sales).Height(8).Style(ColumnChartStyles.Gradient).Print();
/// </code>
/// With more values than the window has columns, neighbors share a column that is as high as the largest of them.
/// </summary>
public sealed partial class ColumnChart : ValueChart<ColumnChart>
{
    private const string Eighths = "▁▂▃▄▅▆▇";

    private ColumnChartStyle _style = ColumnChartStyles.Solid;
    private int _height; // 0: 8 rows, or what its area has

    /// <summary>One column for every item of a list.</summary>
    public static ColumnChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, double> value) =>
        Fill(new ColumnChart(), items, label, value);

    /// <summary>One bar for every entry: <c>ColumnChart.From(countries).Sorted()</c> for a dictionary of names and numbers.</summary>
    public static ColumnChart From<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> entries) where TValue : System.Numerics.INumber<TValue> =>
        From(entries, entry => RowKit.Text(entry.Key), entry => double.CreateChecked(entry.Value));

    /// <summary>Applies a look from <see cref="ColumnChartStyles"/>.</summary>
    public ColumnChart Style(ColumnChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>Sets how many rows the columns can grow. The default is 8, and in an area of a fixed size as many as it has.</summary>
    public ColumnChart Height(int rows)
    {
        _height = Math.Max(1, rows);
        return Redrawn();
    }

    private protected override bool IsAscii => _style.Ascii;

    internal override bool CanGrow => _height == 0 && !Areas.HeightIsOfNeighbours;

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, 0, theme);

    private protected override List<Row> Layout(int width, int area, UiTheme theme)
    {
        if (!CanGrow) area = 0;
        List<ChartItem> all = Shown();
        (double low, double high) = Range(all);
        double range = high - low;
        if (all.Count == 0) return RowKit.NoData(theme);
        bool flat = range <= 0; // all values are 0: only the numbers, the line and the names

        // The scale at the left, when there is enough space.
        int scale = _style.Scale && width >= 30 ? Math.Max(CharacterWidth.Width(Number(high)), CharacterWidth.Width(Number(low))) + 2 : 0;
        int room = width - scale;
        int wanted = Math.Clamp(Math.Max(_style.Thin ? 1 : 3, all.Max(i => Math.Max(CharacterWidth.Width(i.Label), _style.ShowValues ? CharacterWidth.Width(Number(i.Value)) : 0))), 1, 12);
        int gap = room + 1 >= all.Count * 3 ? 1 : 0;
        int cell = Math.Clamp((room + gap) / all.Count - gap, 1, wanted);
        bool joined = all.Count > room; // not even one cell for every value: neighbors share a column
        List<(ChartItem Item, int Index)> items = [.. all.Select((item, i) => (item, i))];
        if (joined) items = Joined(items, room);

        // Numbers never touch each other: when they are too wide, first the decimals go, then the numbers.
        bool Fit(Func<double, string> text) => items.All(i => CharacterWidth.Width(text(i.Item.Value)) < cell + gap);
        Func<double, string> number = Fit(Number) ? Number : Rounded;
        bool numbers = _style.ShowValues && Fit(number);

        // The columns of an area get the rows that the line, the names and the numbers leave.
        List<Row> labels = _style.ShowLabels ? Labels() : [];
        int sides = low < 0 && high > 0 ? 2 : 1, height = _height > 0 ? _height : area > 0 ? area - 1 - labels.Count - (numbers ? sides : 0) : 8;
        if (area > 0 && height < sides) (numbers, height) = (false, Math.Max(sides, area - 1 - labels.Count)); // a very low area
        int below = flat ? 0 : low < 0 ? Math.Clamp((int)Math.Round(-low / range * height), 1, Math.Max(1, height - 1)) : 0;
        int above = high > 0 ? Math.Max(1, height - below) : 0;

        var rows = new List<Row>();
        for (int y = above + (numbers && (flat || above > 0) ? 1 : 0); y >= 1; y--) rows.Add(Line(y, true));
        rows.Add(Base());
        for (int y = 1; y <= below + (numbers && below > 0 ? 1 : 0); y++) rows.Add(Line(y, false));
        return [.. rows, .. labels];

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
                else if (numbers && y == 1 && up == (above > 0 || flat) && !double.IsFinite(item.Value)) (text, style) = (Middle("–", cell), theme.MutedStyle);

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
            if (joined || (cell < 3 && items.Count > MostLetters && items.Exists(i => CharacterWidth.Width(i.Item.Label) > cell)))
            {
                // Whole names below some of the columns. A column of several neighbors has the name of the first one.
                List<(int, string)> places = [.. items.Select((item, i) => (i * (cell + gap) + (cell - 1) / 2, all[(int)((long)i * all.Count / items.Count)].Label))];
                return [ChartLabels.Row(ChartLabels.Texts(places, items.Count * (cell + gap) - gap, scale, 2), scale, theme.TextStyle)];
            }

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

    /// <summary>
    /// One column for some neighbors, with the value that is farthest from zero, so no peak gets lost. It is the same as in a line chart.
    /// </summary>
    private static List<(ChartItem Item, int Index)> Joined(List<(ChartItem Item, int Index)> items, int columns)
    {
        var joined = new List<(ChartItem Item, int Index)>(columns);
        for (int column = 0; column < columns; column++)
        {
            int from = (int)((long)column * items.Count / columns), to = (int)((long)(column + 1) * items.Count / columns), best = from;
            for (int i = from + 1; i < to; i++)
                if (!double.IsFinite(items[best].Item.Value) || Math.Abs(items[i].Item.Value) > Math.Abs(items[best].Item.Value)) best = i;
            joined.Add(items[best]);
        }

        return joined;
    }

    /// <summary>The first letters of the names are enough for the months of a year. Of more columns nobody could say which one is which.</summary>
    private const int MostLetters = 12;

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
