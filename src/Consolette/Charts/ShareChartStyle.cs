using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The visual language of a <see cref="ShareChart"/>: bar glyph, colors and value
/// display. Immutable — make your own variant with a <c>with</c> expression.
/// Colors left null come from the active theme, so presets work everywhere.
/// </summary>
public sealed record ShareChartStyle
{
    /// <summary>The glyph used to draw bar cells; null = the component default (█).</summary>
    public char? BarGlyph { get; init; }

    /// <summary>Show the value and percentage after each bar (default: true).</summary>
    public bool ShowValues { get; init; } = true;

    /// <summary>Use a light fill glyph instead of the solid block.</summary>
    public bool Dim { get; init; }

    /// <summary>Force the ASCII bar glyph (#) regardless of the theme.</summary>
    public bool Ascii { get; init; }

    /// <summary>One bar that is divided into the parts, with the names below it.</summary>
    public bool OneBar { get; init; }

    /// <summary>Explicit bar color; null = theme accent.</summary>
    public UiColor? BarColor { get; init; }

    /// <summary>Explicit label color; null = theme text.</summary>
    public UiColor? LabelColor { get; init; }

    /// <summary>Explicit value color; null = theme muted.</summary>
    public UiColor? ValueColor { get; init; }

}

/// <summary>Ready-made <see cref="ShareChartStyle"/> presets. All work in every theme and have ASCII fallbacks.</summary>
public static class ShareChartStyles
{
    /// <summary>Solid blocks, accent color, values and percents shown: the default look.</summary>
    public static ShareChartStyle Default { get; } = new();

    /// <summary>Heavy bars (▓) with a calmer look.</summary>
    public static ShareChartStyle Heavy { get; } = new() { BarGlyph = '▓' };

    /// <summary>Light shade bars (░).</summary>
    public static ShareChartStyle Light { get; } = new() { BarGlyph = '░' };

    /// <summary>Medium shade bars (▒).</summary>
    public static ShareChartStyle Medium { get; } = new() { BarGlyph = '▒' };

    /// <summary>A thin line.</summary>
    public static ShareChartStyle Line { get; } = new() { BarGlyph = '━' };

    /// <summary>Small squares.</summary>
    public static ShareChartStyle Squares { get; } = new() { BarGlyph = '■' };

    /// <summary>No value labels: just labels and bars.</summary>
    public static ShareChartStyle Bare { get; } = new() { ShowValues = false };

    /// <summary>One bar that is divided into the parts, with the names below it.</summary>
    public static ShareChartStyle Strip { get; } = new() { OneBar = true };

    /// <summary>ASCII fallback: # bars, pure ASCII.</summary>
    public static ShareChartStyle Ascii { get; } = new() { BarGlyph = '#', Ascii = true };

    /// <summary>Every preset, in a stable order for cycling and docs.</summary>
    public static IReadOnlyList<ShareChartStyle> All { get; } =
    [
        Default, Heavy, Light, Medium, Line, Squares, Bare, Strip, Ascii,
    ];
}
