using System.Runtime.CompilerServices;

namespace Consolette;

// The charts with one value for every name take the same data as a LineChart: any value as the name, such as a date or an enum, and values that
// can be missing. The priorities keep it quiet: a text and a number go the same way as always, and only what does not fit there comes here.

public sealed partial class BarChart
{
    /// <summary>One bar for every item of a list. A null is a gap: the name stays, with "–" as its value.</summary>
    [OverloadResolutionPriority(-2)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, double?> value) =>
        From(items, label, ChartFunctions.Gaps(value));

    /// <summary>One bar for every item of a list, with exact values. A null is a gap.</summary>
    [OverloadResolutionPriority(-3)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, decimal?> value) =>
        From(items, label, ChartFunctions.Gaps(value));

    /// <summary>One bar for every item of a list, with any value as its name, such as a date or an enum. A null is a gap.</summary>
    [OverloadResolutionPriority(-4)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, object?> label, Func<T, double?> value) =>
        From(items, ChartFunctions.Names(label), ChartFunctions.Gaps(value));

    /// <summary>One bar for every item of a list, with any value as its name and exact values. A null is a gap.</summary>
    [OverloadResolutionPriority(-5)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, object?> label, Func<T, decimal?> value) =>
        From(items, ChartFunctions.Names(label), ChartFunctions.Gaps(value));

    /// <summary>Several values for every item, in which some are missing.</summary>
    [OverloadResolutionPriority(-2)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, params (string Name, Func<T, double?> Value)[] series) =>
        From(items, label, ChartFunctions.Gaps(series));

    /// <summary>Several exact values for every item, in which some are missing.</summary>
    [OverloadResolutionPriority(-3)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, params (string Name, Func<T, decimal?> Value)[] series) =>
        From(items, label, ChartFunctions.Gaps(series));

    /// <summary>Several values for every item, with any value as its name, such as a date or an enum.</summary>
    [OverloadResolutionPriority(-4)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, object?> label, params (string Name, Func<T, double?> Value)[] series) =>
        From(items, ChartFunctions.Names(label), ChartFunctions.Gaps(series));

    /// <summary>Several exact values for every item, with any value as its name.</summary>
    [OverloadResolutionPriority(-5)]
    public static BarChart From<T>(IEnumerable<T> items, Func<T, object?> label, params (string Name, Func<T, decimal?> Value)[] series) =>
        From(items, ChartFunctions.Names(label), ChartFunctions.Gaps(series));
}

public sealed partial class ColumnChart
{
    /// <summary>One column for every item of a list. A null is a gap: the name stays, with "–" as its value.</summary>
    [OverloadResolutionPriority(-2)]
    public static ColumnChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, double?> value) =>
        From(items, label, ChartFunctions.Gaps(value));

    /// <summary>One column for every item of a list, with exact values. A null is a gap.</summary>
    [OverloadResolutionPriority(-3)]
    public static ColumnChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, decimal?> value) =>
        From(items, label, ChartFunctions.Gaps(value));

    /// <summary>One column for every item of a list, with any value as its name, such as a date or an enum. A null is a gap.</summary>
    [OverloadResolutionPriority(-4)]
    public static ColumnChart From<T>(IEnumerable<T> items, Func<T, object?> label, Func<T, double?> value) =>
        From(items, ChartFunctions.Names(label), ChartFunctions.Gaps(value));

    /// <summary>One column for every item of a list, with any value as its name and exact values. A null is a gap.</summary>
    [OverloadResolutionPriority(-5)]
    public static ColumnChart From<T>(IEnumerable<T> items, Func<T, object?> label, Func<T, decimal?> value) =>
        From(items, ChartFunctions.Names(label), ChartFunctions.Gaps(value));
}

public sealed partial class ShareChart
{
    /// <summary>One part for every item of a list. A null is a gap: the name stays, with "–" as its value.</summary>
    [OverloadResolutionPriority(-2)]
    public static ShareChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, double?> value) =>
        From(items, label, ChartFunctions.Gaps(value));

    /// <summary>One part for every item of a list, with exact values. A null is a gap.</summary>
    [OverloadResolutionPriority(-3)]
    public static ShareChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, decimal?> value) =>
        From(items, label, ChartFunctions.Gaps(value));

    /// <summary>One part for every item of a list, with any value as its name, such as a date or an enum. A null is a gap.</summary>
    [OverloadResolutionPriority(-4)]
    public static ShareChart From<T>(IEnumerable<T> items, Func<T, object?> label, Func<T, double?> value) =>
        From(items, ChartFunctions.Names(label), ChartFunctions.Gaps(value));

    /// <summary>One part for every item of a list, with any value as its name and exact values. A null is a gap.</summary>
    [OverloadResolutionPriority(-5)]
    public static ShareChart From<T>(IEnumerable<T> items, Func<T, object?> label, Func<T, decimal?> value) =>
        From(items, ChartFunctions.Names(label), ChartFunctions.Gaps(value));
}

/// <summary>Turns the functions of the user into the ones that a chart works with.</summary>
internal static class ChartFunctions
{
    /// <summary>A null is a gap. A chart writes "–" for it.</summary>
    public static Func<T, double> Gaps<T>(Func<T, double?> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return item => value(item) ?? double.NaN;
    }

    /// <inheritdoc cref="Gaps{T}(Func{T, double?})"/>
    public static Func<T, double> Gaps<T>(Func<T, decimal?> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return item => (double?)value(item) ?? double.NaN;
    }

    /// <summary>The same for several values with their names.</summary>
    public static (string Name, Func<T, double> Value)[] Gaps<T>((string Name, Func<T, double?> Value)[] series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return Array.ConvertAll(series, one => (one.Name, Gaps(one.Value)));
    }

    /// <inheritdoc cref="Gaps{T}(ValueTuple{string, Func{T, double?}}[])"/>
    public static (string Name, Func<T, double> Value)[] Gaps<T>((string Name, Func<T, decimal?> Value)[] series)
    {
        ArgumentNullException.ThrowIfNull(series);
        return Array.ConvertAll(series, one => (one.Name, Gaps(one.Value)));
    }

    /// <summary>Any value as a name, in the way of <see cref="UI.Values"/>.</summary>
    public static Func<T, StyledLine> Names<T>(Func<T, object?> name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return item => name(item) is var value && value is StyledLine line ? line : RowKit.Text(value);
    }
}
