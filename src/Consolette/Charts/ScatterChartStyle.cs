namespace Consolette;

/// <summary>How a <see cref="ScatterChart"/> draws its points.</summary>
public enum ScatterShape
{
    /// <summary>One mark for every point.</summary>
    Marks,

    /// <summary>Very small dots, eight places in every cell.</summary>
    Fine,

    /// <summary>The more points share a cell, the darker it is.</summary>
    Density,

    /// <summary>The number of points in every cell.</summary>
    Count,

    /// <summary>Marks that stand on a thin line.</summary>
    Stems,
}

/// <summary>The look of a <see cref="ScatterChart"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record ScatterChartStyle
{
    /// <summary>How the points are drawn.</summary>
    public ScatterShape Shape { get; init; }

    /// <summary>The marks of the series, in their order.</summary>
    public string Marks { get; init; } = "•";

    /// <summary>Quiet lines at the numbers of the scale.</summary>
    public bool Grid { get; init; } = true;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="ScatterChart"/>.</summary>
public static class ScatterChartStyles
{
    /// <summary>A dot for every point. The default.</summary>
    public static ScatterChartStyle Dots { get; } = new();

    /// <summary>Every series has its own shape.</summary>
    public static ScatterChartStyle Shapes { get; } = new() { Marks = "◆○▲□✚", Grid = false };

    /// <summary>Very small dots, for many points.</summary>
    public static ScatterChartStyle Fine { get; } = new() { Shape = ScatterShape.Fine };

    /// <summary>Darker where many points are.</summary>
    public static ScatterChartStyle Density { get; } = new() { Shape = ScatterShape.Density, Grid = false };

    /// <summary>The number of points in every cell.</summary>
    public static ScatterChartStyle Count { get; } = new() { Shape = ScatterShape.Count };

    /// <summary>Points that stand on a thin line.</summary>
    public static ScatterChartStyle Stems { get; } = new() { Shape = ScatterShape.Stems, Marks = "●" };

    /// <summary>ASCII characters only.</summary>
    public static ScatterChartStyle Ascii { get; } = new() { Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ScatterChartStyle> All { get; } = [Dots, Shapes, Fine, Density, Count, Stems, Ascii];
}
