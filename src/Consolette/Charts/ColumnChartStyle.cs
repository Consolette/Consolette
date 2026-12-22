namespace Consolette;

/// <summary>The look of a <see cref="ColumnChart"/>.</summary>
public sealed record ColumnChartStyle
{
    /// <summary>The character of the columns.</summary>
    public char Bar { get; init; } = '█';

    /// <summary>The character at the top of a column, or '\0' for none.</summary>
    public char Tip { get; init; }

    /// <summary>The top cell shows the value exact to an eighth of a cell.</summary>
    public bool Exact { get; init; }

    /// <summary>Columns are one cell wide.</summary>
    public bool Thin { get; init; }

    /// <summary>How the columns get their colors.</summary>
    public ChartPaint Paint { get; init; }

    /// <summary>Shows the numbers above the columns.</summary>
    public bool ShowValues { get; init; } = true;

    /// <summary>Shows the labels below the columns.</summary>
    public bool ShowLabels { get; init; } = true;

    /// <summary>Shows a scale at the left.</summary>
    public bool Scale { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Built-in looks for a <see cref="ColumnChart"/>.</summary>
public static class ColumnChartStyles
{
    /// <summary>The default: solid columns, exact to an eighth of a cell.</summary>
    public static ColumnChartStyle Solid { get; } = new() { Exact = true };

    /// <summary>The color flows from the bottom to the top.</summary>
    public static ColumnChartStyle Gradient { get; } = new() { Exact = true, Paint = ChartPaint.Gradient };

    /// <summary>Every column has its own color.</summary>
    public static ColumnChartStyle Colorful { get; } = new() { Exact = true, Paint = ChartPaint.Colorful };

    /// <summary>Green, yellow or red, depending on the value.</summary>
    public static ColumnChartStyle ByValue { get; } = new() { Exact = true, Paint = ChartPaint.ByValue };

    /// <summary>With a scale at the left instead of numbers.</summary>
    public static ColumnChartStyle Scale { get; } = new() { Exact = true, Scale = true, ShowValues = false };

    /// <summary>Thick lines.</summary>
    public static ColumnChartStyle Thin { get; } = new() { Bar = '┃', Thin = true };

    /// <summary>Thin lines with a dot at the top.</summary>
    public static ColumnChartStyle Lollipop { get; } = new() { Bar = '│', Tip = '●', Thin = true, Paint = ChartPaint.Colorful };

    /// <summary>Stacked small blocks.</summary>
    public static ColumnChartStyle Blocks { get; } = new() { Bar = '▆', Paint = ChartPaint.Gradient };

    /// <summary>Fine dots.</summary>
    public static ColumnChartStyle Dots { get; } = new() { Bar = '⣿' };

    /// <summary>A raster with a solid top.</summary>
    public static ColumnChartStyle Shade { get; } = new() { Bar = '▒', Tip = '█' };

    /// <summary>ASCII characters only.</summary>
    public static ColumnChartStyle Ascii { get; } = new() { Bar = '#', Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<ColumnChartStyle> All { get; } =
    [
        Solid, Gradient, Colorful, ByValue, Scale, Thin, Lollipop, Blocks, Dots, Shade, Ascii,
    ];
}
