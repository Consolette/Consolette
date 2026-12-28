using System.Numerics;
using System.Runtime.CompilerServices;

namespace Consolette;

// Money is a decimal, and .NET never turns one into a double by itself. So everything that takes a double takes a decimal too. The lower
// priority keeps it quiet: a whole number and a double go the same way as always, only a decimal comes here.

public abstract partial class ValueChart<TSelf>
{
    /// <summary>Adds an exact value, such as an amount of money.</summary>
    [OverloadResolutionPriority(-1)]
    public TSelf Add(StyledLine label, decimal value, UiColor? color = null) => Add(label, (double)value, color);

    /// <summary>Adds an exact value that is colored by its meaning.</summary>
    [OverloadResolutionPriority(-1)]
    public TSelf Add(StyledLine label, decimal value, Tone tone) => Add(label, (double)value, tone);

    /// <summary>Replaces the value of a label, or adds it.</summary>
    [OverloadResolutionPriority(-1)]
    public TSelf Set(StyledLine label, decimal value) => Set(label, (double)value);

    /// <summary>The value of a full bar, for example a budget.</summary>
    [OverloadResolutionPriority(-1)]
    public TSelf Max(decimal value) => Max((double)value);
}

public sealed partial class BarChart
{
    /// <summary>One bar for every item of a list, with exact values: <c>BarChart.From(orders, o => o.City, o => o.Total)</c>.</summary>
    [OverloadResolutionPriority(-1)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, decimal> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return From(items, label, item => (double)value(item));
    }

    /// <summary>Several exact values for every item, below each other or, with <see cref="Stacked"/>, in one bar.</summary>
    [OverloadResolutionPriority(-1)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, params (string Name, Func<T, decimal> Value)[] series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return From(items, label, Array.ConvertAll<(string Name, Func<T, decimal> Value), (string, Func<T, double>)>(series, one => (one.Name, item => (double)one.Value(item))));
    }

    /// <summary>Adds a label with one exact value for every series.</summary>
    [OverloadResolutionPriority(-1)]
    public BarChart Add(StyledLine label, params decimal[] values) => Add(label, ChartNumbers.Doubles(values));

    /// <summary>Replaces the values of a label, or adds them.</summary>
    [OverloadResolutionPriority(-1)]
    public BarChart Set(StyledLine label, params decimal[] values) => Set(label, ChartNumbers.Doubles(values));
}

public sealed partial class ColumnChart
{
    /// <summary>One column for every item of a list, with exact values such as amounts of money.</summary>
    [OverloadResolutionPriority(-1)]
    public static ColumnChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, decimal> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return From(items, label, item => (double)value(item));
    }
}

public sealed partial class ShareChart
{
    /// <summary>One part for every item of a list, with exact values such as amounts of money.</summary>
    [OverloadResolutionPriority(-1)]
    public static ShareChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, decimal> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return From(items, label, item => (double)value(item));
    }

    /// <summary>Adds an exact value.</summary>
    [OverloadResolutionPriority(-1)]
    public ShareChart Add(StyledLine label, decimal value, UiColor? color = null) => Add(label, (double)value, color);

    /// <summary>Changes the value of a part, or adds it.</summary>
    [OverloadResolutionPriority(-1)]
    public ShareChart Set(StyledLine label, decimal value) => Set(label, (double)value);
}

public sealed partial class Gauge
{
    /// <summary>One exact value from 0 to 100, or in the range that you set.</summary>
    [OverloadResolutionPriority(-1)]
    public Gauge(decimal value) : this((double)value)
    {
    }

    /// <summary>One exact value with a name.</summary>
    [OverloadResolutionPriority(-1)]
    public Gauge(StyledLine label, decimal value) : this(label, (double)value)
    {
    }

    /// <summary>One gauge for every item of a list, with exact values.</summary>
    [OverloadResolutionPriority(-1)]
    public static Gauge From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, decimal> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return From(items, label, item => (double)value(item));
    }

    /// <summary>The lowest and the highest value, for example 0 and a budget.</summary>
    [OverloadResolutionPriority(-1)]
    public Gauge Range(decimal low, decimal high) => Range((double)low, (double)high);
}

public abstract partial class PlotChart<TSelf>
{
    /// <summary>The value at the bottom.</summary>
    [OverloadResolutionPriority(-1)]
    public TSelf Min(decimal value) => Min((double)value);

    /// <summary>The value at the top.</summary>
    [OverloadResolutionPriority(-1)]
    public TSelf Max(decimal value) => Max((double)value);

    /// <summary>Marks an exact value with a line across the chart, for example a budget.</summary>
    [OverloadResolutionPriority(-1)]
    public TSelf Limit(decimal value, StyledLine? label = null, Tone tone = Tone.Error) => Limit((double)value, label, tone);
}

public sealed partial class LineChart
{
    /// <summary>One point for every item, with exact values such as prices. A <c>null</c> leaves a gap.</summary>
    [OverloadResolutionPriority(-1)]
    public static LineChart From<T>(IEnumerable<T> items, Func<T, object?> x, Func<T, decimal?> y) => From(items, x, (string.Empty, y));

    /// <summary>Several lines from the same items, with exact values.</summary>
    [OverloadResolutionPriority(-1)]
    public static LineChart From<T>(IEnumerable<T> items, Func<T, object?> x, params (string Name, Func<T, decimal?> Value)[] series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return From(items, x, Array.ConvertAll<(string Name, Func<T, decimal?> Value), (string, Func<T, double?>)>(series, one => (one.Name, item => (double?)one.Value(item))));
    }

    /// <summary>Adds a line of exact values.</summary>
    [OverloadResolutionPriority(-1)]
    public LineChart Add(StyledLine name, params IEnumerable<decimal> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Add(name, values.Select(value => (double)value));
    }

    /// <summary>Adds a line of exact values in which some are missing. A <c>null</c> leaves a gap.</summary>
    [OverloadResolutionPriority(-1)]
    public LineChart Add(StyledLine name, params IEnumerable<decimal?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Add(name, values.Select(value => (double?)value));
    }

    /// <summary>Adds one exact value at a time.</summary>
    [OverloadResolutionPriority(-1)]
    public LineChart Add(StyledLine name, DateTime time, decimal value) => Add(name, time, (double)value);
}

public sealed partial class ScatterChart
{
    /// <summary>One point for every item of a list. Every kind of number works, for example a decimal for a price.</summary>
    [OverloadResolutionPriority(-1)]
    public static ScatterChart From<T, TX, TY>(IEnumerable<T> items, Func<T, TX> x, Func<T, TY> y) where TX : INumber<TX> where TY : INumber<TY> =>
        From(items, x, y, _ => string.Empty);

    /// <summary>One point for every item, with a color for every group. Every kind of number works, for example a decimal for a price.</summary>
    [OverloadResolutionPriority(-1)]
    public static ScatterChart From<T, TX, TY>(IEnumerable<T> items, Func<T, TX> x, Func<T, TY> y, Func<T, StyledLine> group) where TX : INumber<TX> where TY : INumber<TY>
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        return From(items, item => double.CreateChecked(x(item)), item => double.CreateChecked(y(item)), group);
    }
}

public sealed partial class Heatmap
{
    /// <summary>A grid from any list, with exact values such as amounts of money. Items of the same cell are added up.</summary>
    [OverloadResolutionPriority(-1)]
    public static Heatmap From<T>(IEnumerable<T> items, Func<T, object?> row, Func<T, object?> column, Func<T, decimal?> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return From(items, row, column, item => (double?)value(item));
    }

    /// <summary>One small square for every day of a year, with exact values.</summary>
    [OverloadResolutionPriority(-1)]
    public static Heatmap Year(int year, Func<DateOnly, decimal?> value) => Days(new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), value);

    /// <summary>One small square for every day, with exact values.</summary>
    [OverloadResolutionPriority(-1)]
    public static Heatmap Days(DateOnly from, DateOnly to, Func<DateOnly, decimal?> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Days(from, to, day => (double?)value(day));
    }

    /// <summary>The value of the lowest color.</summary>
    [OverloadResolutionPriority(-1)]
    public Heatmap Min(decimal value) => Min((double)value);

    /// <summary>The value of the highest color.</summary>
    [OverloadResolutionPriority(-1)]
    public Heatmap Max(decimal value) => Max((double)value);
}

public sealed partial class Histogram
{
    /// <summary>Counts these exact numbers.</summary>
    [OverloadResolutionPriority(-1)]
    public Histogram(params decimal[] values) : this(ChartNumbers.Doubles(values))
    {
    }

    /// <summary>Counts one exact number for every item of a list, for example the total of every order.</summary>
    [OverloadResolutionPriority(-1)]
    public static Histogram From<T>(IEnumerable<T> items, Func<T, decimal> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return From(items, item => (double)value(item));
    }

    /// <summary>How big one step is.</summary>
    [OverloadResolutionPriority(-1)]
    public Histogram Step(decimal size) => Step((double)size);

    /// <summary>Marks an exact value with an upright line.</summary>
    [OverloadResolutionPriority(-1)]
    public Histogram Mark(decimal value, StyledLine? label = null, Tone tone = Tone.Warning) => Mark((double)value, label, tone);
}

public sealed partial class Sparkline
{
    /// <summary>A small chart of exact values in one row.</summary>
    [OverloadResolutionPriority(-1)]
    public Sparkline(params decimal[] values) : this(ChartNumbers.Doubles(values))
    {
    }

    /// <summary>A small chart of exact values in one row.</summary>
    [OverloadResolutionPriority(-1)]
    public Sparkline(IEnumerable<decimal> values) : this(values.Select(value => (double)value))
    {
    }

    /// <summary>One exact value for every item of a list.</summary>
    [OverloadResolutionPriority(-1)]
    public static Sparkline From<T>(IEnumerable<T> items, Func<T, decimal> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return From(items, item => (double)value(item));
    }
}

public sealed partial class StatCard
{
    /// <summary>A card with a name and an exact number. 12.50 keeps its decimals.</summary>
    [OverloadResolutionPriority(-1)]
    public StatCard(StyledLine name, decimal value) : this(name, ValueFormat.Number(value), (double)value)
    {
    }

    /// <summary>The change in percent. Up is green and down is red, or the other way round.</summary>
    [OverloadResolutionPriority(-1)]
    public StatCard Change(decimal percent, bool downIsGood = false) => Change((double)percent, downIsGood);

    /// <summary>The last exact values, drawn as a small line of bars.</summary>
    [OverloadResolutionPriority(-1)]
    public StatCard Trend(params decimal[] values) => Trend(ChartNumbers.Doubles(values));
}
