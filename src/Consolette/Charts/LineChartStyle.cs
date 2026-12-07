namespace Consolette;

/// <summary>How a <see cref="LineChart"/> draws its lines.</summary>
public enum LineShape
{
    /// <summary>A line of box characters.</summary>
    Line,

    /// <summary>A fine line of braille dots, eight in every cell.</summary>
    Braille,

    /// <summary>A dot for every value.</summary>
    Dots,

    /// <summary>The space below the line is filled.</summary>
    Area,
}

/// <summary>The look of a <see cref="LineChart"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record LineChartStyle
{
    /// <summary>How the lines are drawn.</summary>
    public LineShape Shape { get; init; }

    /// <summary>Thick lines.</summary>
    public bool Heavy { get; init; }

    /// <summary>A value stays until the next one comes, with sharp corners.</summary>
    public bool Steps { get; init; }

    /// <summary>A light raster below the first line.</summary>
    public bool Shadow { get; init; }

    /// <summary>Quiet lines at the numbers of the scale.</summary>
    public bool Grid { get; init; } = true;

    /// <summary>The color flows from the bottom to the top. Only for one series.</summary>
    public bool Gradient { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="LineChart"/>.</summary>
public static class LineChartStyles
{
    /// <summary>A thin line with round corners. The default.</summary>
    public static LineChartStyle Smooth { get; } = new();

    /// <summary>A very fine line, the best one for many values.</summary>
    public static LineChartStyle Braille { get; } = new() { Shape = LineShape.Braille };

    /// <summary>A dot for every value and small ones between them.</summary>
    public static LineChartStyle Dots { get; } = new() { Shape = LineShape.Dots };

    /// <summary>Filled, with colors that flow from the bottom to the top.</summary>
    public static LineChartStyle Area { get; } = new() { Shape = LineShape.Area, Gradient = true };

    /// <summary>A value stays until the next one comes.</summary>
    public static LineChartStyle Steps { get; } = new() { Steps = true };

    /// <summary>A thick line in the colors of the gradient.</summary>
    public static LineChartStyle Heavy { get; } = new() { Heavy = true, Gradient = true };

    /// <summary>A line with a light raster below it.</summary>
    public static LineChartStyle Shadow { get; } = new() { Shadow = true, Grid = false };

    /// <summary>ASCII characters only.</summary>
    public static LineChartStyle Ascii { get; } = new() { Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<LineChartStyle> All { get; } = [Smooth, Braille, Dots, Area, Steps, Heavy, Shadow, Ascii];
}

/// <summary>
/// The characters of the lines: straight, wall, corner ╭, corner ╮, corner ╰, corner ╯, a value that stands alone.
/// Every series has its own kind of line, so that they can be told apart without colors too.
/// </summary>
internal static class LineGlyphs
{
    public const string Ascii = "-|..''*";

    /// <summary>Filled cells of several series. On a screen with colors they are all solid.</summary>
    public const string Textures = "█▒░▓";

    private static readonly string[] Round = ["─│╭╮╰╯•", "╌╎╭╮╰╯•", "━┃┏┓┗┛•", "═║╔╗╚╝•"];
    private static readonly string[] Sharp = ["─│┌┐└┘•", "╌╎┌┐└┘•", "━┃┏┓┗┛•", "═║╔╗╚╝•"];
    private static readonly string[] Thick = ["━┃┏┓┗┛•", "╍╏┏┓┗┛•", "─│┌┐└┘•", "═║╔╗╚╝•"];

    public static string Of(LineChartStyle style, int series) => (style.Heavy ? Thick : style.Steps ? Sharp : Round)[series % 4];

    public static char AsciiMark(int series) => "*+ox#"[(series - 1) % 5];
}
