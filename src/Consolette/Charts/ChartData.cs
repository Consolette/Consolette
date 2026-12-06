using System.Globalization;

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
internal readonly record struct ChartItem(string Label, double Value, UiColor? Color, Tone Tone)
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

/// <summary>The common part of charts that show one value for every label.</summary>
public abstract class ValueChart<TSelf> : UiBlock<TSelf> where TSelf : ValueChart<TSelf>
{
    private protected readonly List<ChartItem> Items = [];
    private protected double? Limit;
    private string? _format;
    private string _unit = string.Empty;

    private protected ValueChart()
    {
    }

    /// <summary>The number of values.</summary>
    public int Count => Items.Count;

    /// <summary>Adds a value. Without a color the look decides.</summary>
    public TSelf Add(string label, double value, UiColor? color = null) => Add(new ChartItem(label ?? string.Empty, value, color, Tone.Default));

    /// <summary>Adds a value that is colored by its meaning.</summary>
    public TSelf Add(string label, double value, Tone tone) => Add(new ChartItem(label ?? string.Empty, value, null, tone));

    private protected TSelf Add(ChartItem item)
    {
        Items.Add(item);
        return (TSelf)this;
    }

    /// <summary>Replaces the value of a label, or adds it: for charts that change while they are shown.</summary>
    public TSelf Set(string label, double value)
    {
        int at = Items.FindIndex(item => item.Label == label);
        if (at < 0) return Add(label, value);
        Items[at] = Items[at] with { Value = value };
        return (TSelf)this;
    }

    /// <summary>Puts the largest value first.</summary>
    public TSelf Sorted(bool largestFirst = true)
    {
        ChartItem[] sorted = [.. largestFirst ? Items.OrderByDescending(i => i.Value) : Items.OrderBy(i => i.Value)];
        Items.Clear();
        Items.AddRange(sorted);
        return (TSelf)this;
    }

    /// <summary>The value of a full bar, such as 100 for percent. Without it the largest value fills the space.</summary>
    public TSelf Max(double value)
    {
        Limit = value;
        return (TSelf)this;
    }

    /// <summary>Writes the numbers with a .NET format such as "0.00" or "N0".</summary>
    public TSelf Format(string format)
    {
        _format = format;
        return (TSelf)this;
    }

    /// <summary>Writes a unit behind every number: "%", " MB".</summary>
    public TSelf Unit(string unit)
    {
        _unit = unit ?? string.Empty;
        return (TSelf)this;
    }

    /// <summary>All numbers of a chart have the same number of decimals.</summary>
    private protected string Number(double value) =>
        value.ToString(_format ?? (Items.All(i => Math.Abs(i.Value % 1) < 1e-9) ? "#,0" : "#,0.0"), CultureInfo.InvariantCulture) + _unit;

    /// <summary>The largest and the smallest value of the axis. Zero always belongs to it.</summary>
    private protected (double Low, double High) Range()
    {
        double high = Limit ?? Items.Where(i => double.IsFinite(i.Value)).Select(i => i.Value).DefaultIfEmpty(0).Max();
        double low = Items.Where(i => double.IsFinite(i.Value)).Select(i => i.Value).DefaultIfEmpty(0).Min();
        return (Math.Min(0, low), Math.Max(0, high));
    }

    /// <summary>Draws the chart into the buffer at (column, row) and returns the rows used.</summary>
    public int Render(Rendering.ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        using var scope = ThemeManager.Use(theme ?? ThemeManager.Current);
        return RenderComponent(buffer, column, row, buffer.Width - column, buffer.Height - row);
    }

    private protected static TChart Fill<TChart, T>(TChart chart, IEnumerable<T> items, Func<T, string> label, Func<T, double> value)
        where TChart : ValueChart<TChart>
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        foreach (T item in items) chart.Add(label(item), value(item));
        return chart;
    }
}
