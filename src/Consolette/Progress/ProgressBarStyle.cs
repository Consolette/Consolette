using Consolette.Style;

namespace Consolette.Progress;

/// <summary>
/// The visual language of a <see cref="ProgressBar"/>: bar glyph, fill, percentage
/// display and color tone. Immutable — make your own variant with a <c>with</c>
/// expression, e.g. <c>ProgressBarStyles.Minimal with { ShowPercentage = false }</c>.
/// Colors left null come from the active theme, so presets work everywhere.
/// </summary>
public sealed record ProgressBarStyle
{
    /// <summary>Fill glyph; null = the component default (█).</summary>
    public char? FillChar { get; init; }

    /// <summary>Empty-track glyph; null = the component default (░).</summary>
    public char? EmptyChar { get; init; }

    /// <summary>Whether to show the percentage after the bar.</summary>
    public bool ShowPercentage { get; init; } = true;

    /// <summary>Bold fill.</summary>
    public bool Bold { get; init; }

    /// <summary>Dim fill (calmer, quieter look).</summary>
    public bool Dim { get; init; }

    /// <summary>Semantic tone for the fill color (null = accent).</summary>
    public Tone Tone { get; init; } = Tone.Default;

    /// <summary>Explicit fill color; overrides <see cref="Tone"/>. Null = tone/theme.</summary>
    public UiColor? FillColor { get; init; }

    /// <summary>Explicit empty-track color; null = theme muted.</summary>
    public UiColor? EmptyColor { get; init; }

    /// <summary>The end of the bar moves in steps of an eighth of a character.</summary>
    public bool Smooth { get; init; }
}

/// <summary>Ready-made <see cref="ProgressBarStyle"/> presets. All work in every theme and have ASCII fallbacks.</summary>
public static class ProgressBarStyles
{
    /// <summary>The default look: accent fill, block glyphs, percentage.</summary>
    public static ProgressBarStyle Default { get; } = new();

    /// <summary>Small squares.</summary>
    public static ProgressBarStyle Blocks { get; } = new() { FillChar = '■', EmptyChar = '·' };

    /// <summary>A thin line that becomes heavy.</summary>
    public static ProgressBarStyle Line { get; } = new() { FillChar = '━', EmptyChar = '─' };

    /// <summary>Moves in steps of an eighth of a character, good for slow work.</summary>
    public static ProgressBarStyle Smooth { get; } = new() { Smooth = true, EmptyChar = ' ' };

    /// <summary>Columns of dots.</summary>
    public static ProgressBarStyle Dots { get; } = new() { FillChar = '⣿', EmptyChar = '⣀' };

    /// <summary>Medium blocks (▓) for a softer fill.</summary>
    public static ProgressBarStyle Medium { get; } = new() { FillChar = '▓', EmptyChar = '░' };

    /// <summary>Light shade (▒) fill.</summary>
    public static ProgressBarStyle Light { get; } = new() { FillChar = '▒', EmptyChar = '░' };

    /// <summary>No percentage: just the bar.</summary>
    public static ProgressBarStyle Bare { get; } = new() { ShowPercentage = false };

    /// <summary>Bold fill for emphasis.</summary>
    public static ProgressBarStyle Bold { get; } = new() { Bold = true };

    /// <summary>Dim fill: a calm, quiet bar.</summary>
    public static ProgressBarStyle Dim { get; } = new() { Dim = true };

    /// <summary>Success-green fill for completed work.</summary>
    public static ProgressBarStyle Success { get; } = new() { Tone = Tone.Success };

    /// <summary>Warning-orange fill for slow work.</summary>
    public static ProgressBarStyle Warning { get; } = new() { Tone = Tone.Warning };

    /// <summary>Error-red fill for failing work.</summary>
    public static ProgressBarStyle Error { get; } = new() { Tone = Tone.Error };

    /// <summary>ASCII fallback: = for fill, - for track, no percentage.</summary>
    public static ProgressBarStyle Ascii { get; } = new() { FillChar = '=', EmptyChar = '-', ShowPercentage = false };

    /// <summary>Minimal: light blocks, no percentage, no bold.</summary>
    public static ProgressBarStyle Minimal { get; } = new() { FillChar = '▒', ShowPercentage = false };

    /// <summary>Every preset, in a stable order for cycling and docs.</summary>
    public static IReadOnlyList<ProgressBarStyle> All { get; } =
    [
        Default, Blocks, Line, Smooth, Dots, Medium, Light, Bare, Bold, Dim, Success, Warning, Error, Ascii, Minimal,
    ];
}