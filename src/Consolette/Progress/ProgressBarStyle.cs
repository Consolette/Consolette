namespace Consolette;

/// <summary>The look of a <see cref="ProgressBar"/>. Take a preset from <see cref="ProgressBarStyles"/> or change one with <c>with</c>.</summary>
public sealed record ProgressBarStyle
{
    /// <summary>The character of the finished part.</summary>
    public char Fill { get; init; } = '█';

    /// <summary>The character of the open part.</summary>
    public char Empty { get; init; } = '░';

    /// <summary>Characters for a cell that is filled in part, from little to much. Empty: only whole cells.</summary>
    public string Ends { get; init; } = string.Empty;

    /// <summary>The character at the end of the finished part.</summary>
    public string Tip { get; init; } = string.Empty;

    /// <summary>What stands in front of the bar.</summary>
    public string Open { get; init; } = string.Empty;

    /// <summary>What stands behind the bar.</summary>
    public string Close { get; init; } = string.Empty;

    /// <summary>How the finished part gets its color. ByValue goes from red over yellow to green.</summary>
    public ChartPaint Paint { get; init; }

    /// <summary>The color of the finished part. Default means the accent color.</summary>
    public Tone Tone { get; init; } = Tone.Default;

    /// <summary>The open part has the card color of the theme.</summary>
    public bool Trough { get; init; }

    /// <summary>Faint colors.</summary>
    public bool Quiet { get; init; }

    /// <summary>In <c>UI.Progress</c> the bar glides to a new value in a fifth of a second. The number beside it is exact at once.</summary>
    public bool Glides { get; init; } = true;

    /// <summary>Shows the percent number.</summary>
    public bool ShowPercentage { get; init; } = true;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Built-in looks for a <see cref="ProgressBar"/>.</summary>
public static class ProgressBarStyles
{
    /// <summary>The default: solid blocks on a light raster.</summary>
    public static ProgressBarStyle Solid { get; } = new();

    /// <summary>The color flows along the bar.</summary>
    public static ProgressBarStyle Gradient { get; } = new() { Paint = ChartPaint.Gradient, Ends = BarChartStyle.Eighths, Empty = ' ', Trough = true };

    /// <summary>Moves in steps of an eighth of a character, good for slow work.</summary>
    public static ProgressBarStyle Smooth { get; } = new() { Ends = BarChartStyle.Eighths, Empty = ' ' };

    /// <summary>Red at the beginning, green at the end.</summary>
    public static ProgressBarStyle Traffic { get; } = new() { Paint = ChartPaint.ByValue, Ends = BarChartStyle.Eighths, Empty = ' ', Trough = true };

    /// <summary>A thin line that becomes thick.</summary>
    public static ProgressBarStyle Line { get; } = new() { Fill = '━', Empty = '─' };

    /// <summary>A thick line in the gradient of the theme.</summary>
    public static ProgressBarStyle Neon { get; } = new() { Fill = '━', Empty = '┄', Paint = ChartPaint.Gradient };

    /// <summary>A knob on a line.</summary>
    public static ProgressBarStyle Slider { get; } = new() { Fill = '━', Empty = '─', Tip = "●" };

    /// <summary>Slanted segments.</summary>
    public static ProgressBarStyle Segments { get; } = new() { Fill = '▰', Empty = '▱' };

    /// <summary>Small squares.</summary>
    public static ProgressBarStyle Squares { get; } = new() { Fill = '■', Empty = '·' };

    /// <summary>Big dots.</summary>
    public static ProgressBarStyle Beads { get; } = new() { Fill = '●', Empty = '○', Paint = ChartPaint.Gradient };

    /// <summary>Fine dots.</summary>
    public static ProgressBarStyle Dots { get; } = new() { Fill = '⣿', Empty = '⣀', Ends = "⡀⡄⡆⡇⣇⣧⣷" };

    /// <summary>A half-high bar.</summary>
    public static ProgressBarStyle Slim { get; } = new() { Fill = '▄', Empty = '▁' };

    /// <summary>A dark raster.</summary>
    public static ProgressBarStyle Shade { get; } = new() { Fill = '▓', Empty = '░', Open = "▕", Close = "▏" };

    /// <summary>Only the bar, no number.</summary>
    public static ProgressBarStyle Bare { get; } = new() { Fill = '▬', Empty = ' ', ShowPercentage = false };

    /// <summary>Faint, for work in the background.</summary>
    public static ProgressBarStyle Quiet { get; } = new() { Fill = '▒', Empty = ' ', Quiet = true };

    /// <summary>In the color for success.</summary>
    public static ProgressBarStyle Success { get; } = new() { Tone = Tone.Success };

    /// <summary>In the color for attention.</summary>
    public static ProgressBarStyle Warning { get; } = new() { Tone = Tone.Warning };

    /// <summary>In the color for errors.</summary>
    public static ProgressBarStyle Error { get; } = new() { Tone = Tone.Error };

    /// <summary>ASCII characters only.</summary>
    public static ProgressBarStyle Ascii { get; } = new() { Fill = '=', Empty = '-', Tip = ">", Open = "[", Close = "]", Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<ProgressBarStyle> All { get; } =
    [
        Solid, Gradient, Smooth, Traffic, Line, Neon, Slider, Segments, Squares, Beads, Dots, Slim, Shade, Bare, Quiet,
        Success, Warning, Error, Ascii,
    ];
}
