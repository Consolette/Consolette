namespace Consolette;

/// <summary>How a <see cref="Histogram"/> draws its steps.</summary>
public enum HistogramShape
{
    /// <summary>Upright bars that touch each other.</summary>
    Bars,

    /// <summary>Only the line around the bars.</summary>
    Outline,

    /// <summary>One mark for every value, on top of each other.</summary>
    Dots,

    /// <summary>A smooth hill.</summary>
    Curve,

    /// <summary>Bars that grow up and down from the middle.</summary>
    Mirror,

    /// <summary>One row: the more values, the brighter.</summary>
    Strip,

    /// <summary>One row for every step, with its ends and the number.</summary>
    Lying,
}

/// <summary>The look of a <see cref="Histogram"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record HistogramStyle
{
    /// <summary>How the steps are drawn.</summary>
    public HistogramShape Shape { get; init; }

    /// <summary>How the steps get their colors.</summary>
    public ChartPaint Paint { get; init; }

    /// <summary>The character of a bar or of a mark, or '\0' for solid bars.</summary>
    public char Glyph { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Histogram"/>.</summary>
public static class HistogramStyles
{
    /// <summary>Solid bars that touch each other. The default.</summary>
    public static HistogramStyle Solid { get; } = new();

    /// <summary>The color flows from the bottom to the top.</summary>
    public static HistogramStyle Gradient { get; } = new() { Paint = ChartPaint.Gradient };

    /// <summary>Only the line around the bars, like stairs.</summary>
    public static HistogramStyle Outline { get; } = new() { Shape = HistogramShape.Outline };

    /// <summary>One dot for every value.</summary>
    public static HistogramStyle Dots { get; } = new() { Shape = HistogramShape.Dots, Glyph = '●', Paint = ChartPaint.Colorful };

    /// <summary>A smooth hill of fine dots.</summary>
    public static HistogramStyle Curve { get; } = new() { Shape = HistogramShape.Curve, Paint = ChartPaint.Gradient };

    /// <summary>Bars that grow up and down from the middle.</summary>
    public static HistogramStyle Mirror { get; } = new() { Shape = HistogramShape.Mirror, Paint = ChartPaint.Gradient };

    /// <summary>One row: the more values, the brighter.</summary>
    public static HistogramStyle Strip { get; } = new() { Shape = HistogramShape.Strip };

    /// <summary>One row for every step, with its ends and the number.</summary>
    public static HistogramStyle Lying { get; } = new() { Shape = HistogramShape.Lying };

    /// <summary>ASCII characters only.</summary>
    public static HistogramStyle Ascii { get; } = new() { Glyph = '#', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<HistogramStyle> All { get; } = [Solid, Gradient, Outline, Dots, Curve, Mirror, Strip, Lying, Ascii];
}
