namespace Consolette;

/// <summary>The look of a <see cref="BarChart"/>. Take a preset from <see cref="BarChartStyles"/> or change one with <c>with</c>.</summary>
public sealed record BarChartStyle
{
    internal const string Eighths = "▏▎▍▌▋▊▉";

    /// <summary>The character of the bar.</summary>
    public string Bar { get; init; } = "█";

    /// <summary>Characters for a last cell that is filled in part, from little to much. Empty: only whole cells.</summary>
    public string Ends { get; init; } = Eighths;

    /// <summary>The character at the end of the bar.</summary>
    public string Tip { get; init; } = string.Empty;

    /// <summary>The character of the free space behind the bar.</summary>
    public string Track { get; init; } = string.Empty;

    /// <summary>The free space behind the bar has the card color of the theme.</summary>
    public bool Trough { get; init; }

    /// <summary>How the bars get their colors.</summary>
    public ChartPaint Paint { get; init; }

    /// <summary>Shows the numbers.</summary>
    public bool ShowValues { get; init; } = true;

    /// <summary>The numbers stand inside the bars that are long enough.</summary>
    public bool Inside { get; init; }

    /// <summary>Faint bars.</summary>
    public bool Dim { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    /// <summary>The color of the bars; null = <see cref="Paint"/> decides.</summary>
    public UiColor? BarColor { get; init; }

    /// <summary>The color of the labels; null = the text color of the theme.</summary>
    public UiColor? LabelColor { get; init; }

    /// <summary>The color of the numbers; null = the muted color of the theme.</summary>
    public UiColor? ValueColor { get; init; }
}

/// <summary>Built-in looks for a <see cref="BarChart"/>.</summary>
public static class BarChartStyles
{
    /// <summary>The default: solid bars, exact to an eighth of a cell.</summary>
    public static BarChartStyle Solid { get; } = new();

    /// <summary>The color flows along the bars.</summary>
    public static BarChartStyle Gradient { get; } = new() { Paint = ChartPaint.Gradient };

    /// <summary>Every bar has its own color.</summary>
    public static BarChartStyle Colorful { get; } = new() { Paint = ChartPaint.Colorful };

    /// <summary>Green, yellow or red, depending on the value.</summary>
    public static BarChartStyle ByValue { get; } = new() { Paint = ChartPaint.ByValue, Trough = true };

    /// <summary>The numbers stand inside the bars.</summary>
    public static BarChartStyle Inside { get; } = new() { Ends = string.Empty, Inside = true, Paint = ChartPaint.Colorful };

    /// <summary>Bars in a trough that shows the full length.</summary>
    public static BarChartStyle Trough { get; } = new() { Trough = true };

    /// <summary>Thick lines on a thin one.</summary>
    public static BarChartStyle Line { get; } = new() { Bar = "━", Ends = string.Empty, Track = "─" };

    /// <summary>A thin line that ends in a dot.</summary>
    public static BarChartStyle Lollipop { get; } = new() { Bar = "─", Ends = string.Empty, Tip = "●", Paint = ChartPaint.Colorful };

    /// <summary>Rows of small squares.</summary>
    public static BarChartStyle Squares { get; } = new() { Bar = "■", Ends = string.Empty, Track = "·" };

    /// <summary>Slanted segments.</summary>
    public static BarChartStyle Segments { get; } = new() { Bar = "▰", Ends = string.Empty, Track = "▱", Paint = ChartPaint.Gradient };

    /// <summary>Fine dots.</summary>
    public static BarChartStyle Dots { get; } = new() { Bar = "⣿", Ends = "⡀⡄⡆⡇⣇⣧⣷" };

    /// <summary>A dark raster.</summary>
    public static BarChartStyle Shade { get; } = new() { Bar = "▓", Ends = string.Empty, Track = "░" };

    /// <summary>Only labels and faint bars, no numbers.</summary>
    public static BarChartStyle Quiet { get; } = new() { Bar = "▒", Ends = string.Empty, ShowValues = false, Dim = true };

    /// <summary>ASCII characters only.</summary>
    public static BarChartStyle Ascii { get; } = new() { Bar = "#", Ends = string.Empty, Track = ".", Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<BarChartStyle> All { get; } =
    [
        Solid, Gradient, Colorful, ByValue, Inside, Trough, Line, Lollipop, Squares, Segments, Dots, Shade, Quiet, Ascii,
    ];
}
