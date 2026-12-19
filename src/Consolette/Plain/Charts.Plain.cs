using System.Globalization;

namespace Consolette;

// What the charts say without a drawing: every value with its name, or in words how a line goes.

public abstract partial class ValueChart<TSelf>
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) => PlainList(width, theme, []);

    /// <summary>One row for every label. With several values each one has the name of its series.</summary>
    private protected List<Row> PlainList(int width, UiTheme theme, string[] series, bool percent = false)
    {
        List<ChartItem> items = Shown();
        if (items.Count == 0) return RowKit.NoData(theme);
        double sum = items.Where(item => double.IsFinite(item.Value)).Sum(item => item.Value);
        return [.. items.SelectMany(item => PlainLooks.Line(item.Label, item.Parts is { } parts
            ? string.Join(", ", parts.Select((value, i) => $"{(i < series.Length ? series[i] : string.Empty)} {Text(value)}".TrimStart()))
            : percent && sum > 0 ? $"{Text(item.Value)} ({ValueFormat.Percent(item.Value, sum, 0)})" : Text(item.Value), width, theme))];

        string Text(double value) => double.IsFinite(value) ? Number(value) : "no value";
    }
}

public sealed partial class BarChart
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) => PlainList(width, theme, _series, _percent);
}

public sealed partial class ShareChart
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        List<(string Label, double Value, UiColor? Color)> parts = _top == 0 ? _items : [.. _items.OrderByDescending(item => item.Value)];
        if (_top > 0 && parts.Count > _top + 1) parts = [.. parts.Take(_top), (_others, parts.Skip(_top).Sum(item => Math.Max(0, item.Value)), null)];
        double sum = parts.Sum(part => Math.Max(0, part.Value));
        if (parts.Count == 0 || !double.IsFinite(sum)) return RowKit.NoData(theme);
        if (sum == 0) sum = 1;
        int decimals = ChartNumbers.Decimals(parts.Select(part => part.Value));
        return [.. parts.SelectMany(part => PlainLooks.Line(part.Label,
            $"{Number(part.Value, decimals)} ({ValueFormat.Percent(part.Value, sum, 1)})", width, theme))];
    }
}

public abstract partial class PlotChart<TSelf>
{
    /// <summary>What the data of a series says, in words.</summary>
    private protected abstract string Words(int series, Func<double, string> number);

    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        IReadOnlyList<string> names = Names;
        if (names.Count == 0) return RowKit.NoData(theme);
        string Number(double value) => ChartAxis.Texts([value], _format, _unit)[0];
        List<Row> rows = [.. names.SelectMany((name, i) => PlainLooks.Line(name, Words(i, Number), width, theme))];
        foreach ((double value, string label, _) in _limits)
            rows.AddRange(PlainLooks.Line("Limit", label.Length > 0 ? $"{Number(value)}, {label}" : Number(value), width, theme));
        return rows;
    }
}

public sealed partial class LineChart
{
    private protected override string Words(int series, Func<double, string> number)
    {
        Series line = _series[series];
        int first = First(line);
        bool days = line.At.Count > 0 && line.At[^1] - line.At[0] > 2 * TimeSpan.TicksPerDay;
        return PlainLooks.Summary(line.Values.GetRange(first, line.Values.Count - first), number, i => _kind switch
        {
            ChartPositions.Text => (int)line.At[first + i] is >= 0 and var at && at < _labels.Length ? _labels[at] : string.Empty,
            ChartPositions.Number => RowKit.Number(line.At[first + i]),
            ChartPositions.Time => new DateTime((long)line.At[first + i]).ToString(days ? "MMM d" : "HH:mm", UI.Culture),
            ChartPositions.Duration => WorkText.Took(new TimeSpan((long)line.At[first + i])),
            _ => string.Empty,
        });
    }
}

public sealed partial class ScatterChart
{
    private protected override string Words(int series, Func<double, string> number)
    {
        List<(double X, double Y)> points = _series[series].Points;
        if (points.Count == 0) return "no data";
        return string.Create(CultureInfo.InvariantCulture, $"{points.Count} points, across from {RowKit.Number(points.Min(p => p.X))} to {RowKit.Number(points.Max(p => p.X))}, up from {number(points.Min(p => p.Y))} to {number(points.Max(p => p.Y))}");
    }
}

public sealed partial class Heatmap
{
    /// <summary>The values as a table when there is room for them, else in words: the sum of every month, or the ends of every row.</summary>
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        int rowCount = _values.GetLength(0), columnCount = _values.GetLength(1);
        double[] all = [.. _values.Cast<double>().Where(double.IsFinite)];
        if (all.Length == 0) return RowKit.NoData(theme);
        int decimals = ChartNumbers.Decimals(all);
        string Text(double value) => double.IsFinite(value) ? ChartNumbers.Text(value, _format, decimals) + _unit : string.Empty;

        if (_firstDay is { } day)
        {
            // The first value is the first day, and every column is a week.
            var months = new List<(string Name, double Sum, int Days)>();
            for (DateOnly at = day; at <= _lastDay; at = at.AddDays(1))
            {
                double value = _values[0, at.DayNumber - day.DayNumber];
                string name = at.ToString("MMMM yyyy", UI.Culture);
                if (months.Count == 0 || months[^1].Name != name) months.Add((name, 0, 0));
                if (double.IsFinite(value) && value != 0) months[^1] = (name, months[^1].Sum + value, months[^1].Days + 1);
            }

            return [.. months.SelectMany(month => PlainLooks.Line(month.Name, month.Days == 0 ? "nothing" : $"{Text(month.Sum)} on {month.Days} {(month.Days == 1 ? "day" : "days")}", width, theme))];
        }

        var table = new Table(["", .. Enumerable.Range(0, columnCount).Select(x => x < _columns.Length ? _columns[x] : (x + 1).ToString(CultureInfo.InvariantCulture))]);
        for (int x = 0; x < columnCount; x++) table.Column(x < _columns.Length ? _columns[x] : (x + 1).ToString(CultureInfo.InvariantCulture), column => column.Right());
        for (int y = 0; y < rowCount; y++) table.Row([y < _rows.Length ? _rows[y] : (y + 1).ToString(CultureInfo.InvariantCulture), .. Enumerable.Range(0, columnCount).Select(x => (object?)Text(_values[y, x]))]);
        if (table.Measure(10_000).Width <= width) return table.RowsFor(width);
        return [.. Enumerable.Range(0, rowCount).SelectMany(y => PlainLooks.Line(y < _rows.Length ? _rows[y] : (y + 1).ToString(CultureInfo.InvariantCulture),
            PlainLooks.Summary([.. Enumerable.Range(0, columnCount).Select(x => _values[y, x])], Text, x => x < _columns.Length ? _columns[x] : string.Empty), width, theme))];
    }
}

public sealed partial class Histogram
{
    /// <summary>One row for every step that has values: "20 to 40 ms: 12".</summary>
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        if (_values.Length == 0) return RowKit.NoData(theme);
        HistogramSteps steps = Count(24);
        List<Row> rows = TextLayout.Wrap(RowKit.Of(Words(), theme.TextStyle), width);
        for (int i = 0; i < steps.Counts.Length; i++)
        {
            if (steps.Counts[i] == 0) continue;
            string name = steps.Single ? Number(steps.Edge(i)) : $"{RowKit.Number(steps.Edge(i))} to {Number(steps.Edge(i + 1))}";
            rows.AddRange(PlainLooks.Line(name, RowKit.Number(steps.Counts[i]), width, theme));
        }

        foreach ((double value, string label, _) in _marks) rows.AddRange(PlainLooks.Line(label.Length > 0 ? label : "mark", Number(value), width, theme));
        return rows;
    }
}
