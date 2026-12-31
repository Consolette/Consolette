namespace Consolette;

/// <summary>How the bars of a chart get their colors.</summary>
public enum ChartPaint
{
    /// <summary>All in the accent color of the theme.</summary>
    Accent,

    /// <summary>The color flows along the bar through the gradient of the theme.</summary>
    Gradient,

    /// <summary>Every bar has its own color.</summary>
    Colorful,

    /// <summary>Good, attention and bad: the color depends on how large the value is.</summary>
    ByValue,
}

/// <summary>One bar of a chart.</summary>
internal readonly record struct ChartItem(string Label, double Value, UiColor? Color, Tone Tone, double[]? Parts = null)
{
    /// <summary>The color of the bar at a place from 0 (start) to 1 (longest bar).</summary>
    public UiColor Paint(ChartPaint paint, UiTheme theme, int index, double share, double place) =>
        Color ?? (Tone != Tone.Default ? Tone.Color(theme) : paint switch
        {
            ChartPaint.Gradient => theme.Gradient.At(place),
            ChartPaint.Colorful => theme.SeriesColor(index),
            ChartPaint.ByValue => share >= 0.9 ? theme.Error : share >= 0.6 ? theme.Warning : theme.Success,
            _ => theme.Accent,
        });
}

/// <summary>What charts want to know about their numbers.</summary>
internal static class ChartNumbers
{
    /// <summary>True for 3, and also for a value that has no number at all.</summary>
    public static bool IsWhole(double value) => !double.IsFinite(value) || (Math.Abs(value % 1) < 1e-9 && (value == 0 || Math.Abs(value) >= 0.5));

    /// <summary>The decimals for all these values: none when all are whole.</summary>
    public static int Decimals(IEnumerable<double> values)
    {
        int decimals = 0;
        double largest = 0;
        foreach (double value in values)
        {
            if (!IsWhole(value)) decimals = Math.Max(decimals, ValueFormat.Decimals(value));
            if (double.IsFinite(value)) largest = Math.Max(largest, Math.Abs(value));
        }

        return ValueFormat.Together(decimals, largest);
    }

    /// <summary>Exact numbers for a chart. A picture has no place for more digits than a double has.</summary>
    public static double[] Doubles(decimal[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Array.ConvertAll(values, value => (double)value);
    }

    /// <summary>The sum of several values. When all of them are missing, it is missing too.</summary>
    public static double Sum(double[] values) => Array.Exists(values, double.IsFinite) ? values.Where(double.IsFinite).Sum() : double.NaN;

    /// <summary>A value as a part of a whole: nothing for a negative one, and for one that is no number.</summary>
    public static double Part(double value) => value > 0 && double.IsFinite(value) ? value : 0;

    /// <summary>A number in the format of the user, or with the decimals of its chart.</summary>
    public static string Text(double value, string? format, int decimals) =>
        format is not null ? RowKit.Text(value, format) : ValueFormat.Aligned(value, decimals, grouped: true);
}

/// <summary>The common part of charts that show one value for every label.</summary>
public abstract partial class ValueChart<TSelf> : UiBlock<TSelf> where TSelf : ValueChart<TSelf>
{
    private protected readonly List<ChartItem> Items = [];
    private protected double? Limit;
    private string? _format;
    private string _unit = string.Empty;
    private int _top;
    private string _others = string.Empty;
    private protected bool Wraps;

    private protected ValueChart()
    {
    }

    private protected sealed override Lock Gate { get; } = new();

    /// <summary>The number of values.</summary>
    public int Count => Items.Count;

    /// <summary>Adds a value. Without a color the look decides.</summary>
    public TSelf Add(StyledLine label, double value, UiColor? color = null) => Add(new ChartItem(label.Plain(), value, color, Tone.Default));

    /// <summary>Adds a value that is colored by its meaning.</summary>
    public TSelf Add(StyledLine label, double value, Tone tone) => Add(new ChartItem(label.Plain(), value, null, tone));

    private protected TSelf Add(ChartItem item)
    {
        lock (Gate)
        {
            Items.Add(item with { Label = RowKit.OneRow(item.Label) });
            _decimals = null;
        }

        return Redrawn();
    }

    /// <summary>Replaces the value of a label, or adds it: for charts that change while they are shown.</summary>
    public TSelf Set(StyledLine label, double value) => Set(label, value, null);

    private protected TSelf Set(StyledLine label, double value, double[]? parts)
    {
        string name = RowKit.OneRow(label.Plain());
        lock (Gate)
        {
            int at = Items.FindIndex(item => item.Label == name);
            if (at < 0) return Add(new ChartItem(name, value, null, Tone.Default, parts));
            Items[at] = Items[at] with { Value = value, Parts = parts };
            _decimals = null;
        }

        return Redrawn();
    }

    /// <summary>Puts the largest value first.</summary>
    public TSelf Sorted(bool largestFirst = true)
    {
        lock (Gate)
        {
            ChartItem[] sorted = [.. largestFirst ? Items.OrderByDescending(i => i.Value) : Items.OrderBy(i => i.Value)];
            Items.Clear();
            Items.AddRange(sorted);
        }

        return Redrawn();
    }

    /// <summary>Shows only the largest values, the largest one first. All others are added up in one bar at the end.</summary>
    public TSelf Top(int count, StyledLine? others = null)
    {
        _top = Math.Max(1, count);
        _others = others.Or(Said("Others"));
        return Redrawn();
    }

    /// <summary>Breaks long labels into several rows. Without it they end with "…".</summary>
    public TSelf WrapLabels(bool wrap = true)
    {
        Wraps = wrap;
        return Redrawn();
    }

    /// <summary>The items that are drawn: all, or the largest ones and the sum of the others.</summary>
    private protected List<ChartItem> Shown()
    {
        if (_top == 0 || Items.Count <= _top + 1) return _top == 0 ? Items : [.. Items.OrderByDescending(i => i.Value)];
        List<ChartItem> sorted = [.. Items.OrderByDescending(i => i.Value)], rest = sorted[_top..];
        double[]? parts = null;
        foreach (ChartItem item in rest)
        {
            if (item.Parts is null) continue;
            parts ??= new double[rest.Max(i => i.Parts?.Length ?? 0)];
            for (int i = 0; i < item.Parts.Length; i++) parts[i] += item.Parts[i];
        }

        return [.. sorted.Take(_top), new ChartItem(_others, rest.Where(i => double.IsFinite(i.Value)).Sum(i => i.Value), null, Tone.Muted, parts)];
    }

    /// <summary>The value of a full bar, such as 100 for percent. Without it the largest value fills the space.</summary>
    public TSelf Max(double value)
    {
        Limit = value;
        return Redrawn();
    }

    /// <summary>Writes the numbers with a .NET format such as "0.00" or "N0", or with "bytes", "duration", "short" or "money €".</summary>
    public TSelf Format(string format)
    {
        _format = format;
        return Redrawn();
    }

    /// <summary>Writes a unit behind every number: "%", " MB".</summary>
    public TSelf Unit(StyledLine unit)
    {
        _unit = unit.Plain();
        return Redrawn();
    }

    /// <summary>All numbers of a chart have the same number of decimals, enough for the smallest one. A missing value is "–".</summary>
    private protected string Number(double value) =>
        !double.IsFinite(value) ? "–" : ChartNumbers.Text(value, _format, _decimals ??= ChartNumbers.Decimals(Items.SelectMany(item => (double[])[item.Value, .. item.Parts ?? []]))) + _unit;

    /// <summary>The number without decimals, for places that are too narrow. A format of the user stays, and small numbers stay too.</summary>
    private protected string Rounded(double value) =>
        _format is null && (value == 0 || Math.Abs(value) >= 0.5) ? value.ToString("#,0", UI.Culture) + _unit : Number(value);

    private int? _decimals; // null after a change

    /// <summary>The largest and the smallest value of the axis. Zero always belongs to it.</summary>
    private protected (double Low, double High) Range(List<ChartItem> items)
    {
        double high = Limit ?? items.Where(i => double.IsFinite(i.Value)).Select(i => i.Value).DefaultIfEmpty(0).Max();
        double low = items.Where(i => double.IsFinite(i.Value)).Select(i => i.Value).DefaultIfEmpty(0).Min();
        return (Math.Min(0, low), Math.Max(0, high));
    }

    /// <summary>Draws the chart into the buffer at (column, row) and returns the rows used.</summary>
    public int Render(Rendering.ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        using IDisposable? scope = theme is null ? null : ThemeManager.Use(theme);
        return RenderComponent(buffer, column, row, buffer.Width - column, buffer.Height - row);
    }

    private protected static TChart Fill<TChart, T>(TChart chart, IEnumerable<T> items, Func<T, StyledLine> label, Func<T, double> value)
        where TChart : ValueChart<TChart>
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        foreach (T item in items) chart.Add(label(item), value(item));
        return chart;
    }
}
