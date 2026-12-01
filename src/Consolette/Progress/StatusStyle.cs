using Consolette.Style;
using Consolette.Theming;

using Consolette.Rendering;

namespace Consolette.Progress;

/// <summary>
/// The visual language of a <see cref="StatusIndicator"/>: glyph set and emphasis.
/// Immutable — make your own variant with a <c>with</c> expression, e.g.
/// <c>StatusStyles.Circle with { Success = "✔" }</c>. All glyphs fall back to ASCII
/// in the <see cref="StatusStyles.Ascii"/> preset.
/// </summary>
public sealed record StatusStyle
{
    /// <summary>Glyph for <see cref="StatusLevel.Info"/>.</summary>
    public string Info { get; init; } = "●";

    /// <summary>Glyph for <see cref="StatusLevel.Success"/>.</summary>
    public string Success { get; init; } = "●";

    /// <summary>Glyph for <see cref="StatusLevel.Warning"/>.</summary>
    public string Warning { get; init; } = "●";

    /// <summary>Glyph for <see cref="StatusLevel.Error"/>.</summary>
    public string Error { get; init; } = "●";

    /// <summary>Bold glyph.</summary>
    public bool Bold { get; init; }

    /// <summary>Bold message text too (default: normal).</summary>
    public bool BoldMessage { get; init; }

    /// <summary>Force the glyph set to render identically on any terminal (ASCII preset).</summary>
    public bool Ascii { get; init; }

    /// <summary>The built-in default, for <c>with</c>-based customization.</summary>
    internal static StatusStyle Default { get; } = new();
}

/// <summary>Ready-made <see cref="StatusStyle"/> presets. All work in every theme and have ASCII fallbacks.</summary>
public static class StatusStyles
{
    /// <summary>The default look: filled circles for every level.</summary>
    public static StatusStyle Default { get; } = new();

    /// <summary>Level letters (i, ✓, !, ✗): compact and unambiguous.</summary>
    public static StatusStyle Letters { get; } = new() { Info = "i", Success = "✓", Warning = "!", Error = "✗" };

    /// <summary>Check, cross, bang, info: classic status marks.</summary>
    public static StatusStyle Marks { get; } = new() { Info = "ℹ", Success = "✔", Warning = "⚠", Error = "✖" };

    /// <summary>Bold filled circles.</summary>
    public static StatusStyle Bold { get; } = new() { Bold = true };

    /// <summary>Open circles: a light, airy look.</summary>
    public static StatusStyle Circle { get; } = new() { Info = "○", Success = "○", Warning = "○", Error = "○" };

    /// <summary>ASCII fallback: letters only, renders identically everywhere.</summary>
    public static StatusStyle Ascii { get; } = new() { Info = "i", Success = "v", Warning = "!", Error = "x", Ascii = true };

    /// <summary>Every preset, in a stable order for cycling and docs.</summary>
    public static IReadOnlyList<StatusStyle> All { get; } =
    [
        Default, Letters, Marks, Bold, Circle, Ascii,
    ];
}

/// <summary>Extension methods for style-aware status indicators.</summary>
public static class StatusIndicatorStyleExtensions
{
    /// <summary>Applies a <see cref="StatusStyle"/> preset (glyph set and emphasis).</summary>
    public static StatusIndicator Style(this StatusIndicator status, StatusStyle style)
    {
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(style);
        return status.WithStyle(style);
    }

    /// <summary>Applies a <see cref="StatusStyle"/> preset (glyph set and emphasis).</summary>
    public static BarChart WithStyle(this BarChart chart, BarChartStyle style)
        => chart.WithStyle(style);

    /// <summary>Applies a <see cref="ShareChartStyle"/> preset.</summary>
    public static ShareChart WithStyle(this ShareChart chart, ShareChartStyle style)
        => chart.WithStyle(style);

    /// <summary>Fluent builder entry point: returns this so calls can be chained.</summary>
    public static StatusIndicator Align(this StatusIndicator status, TextAlignment alignment) => status;

    /// <summary>Renders the indicator at the current cursor position (plain-text safe).</summary>
    public static void Print(this StatusIndicator status) => UI.Print(status);
}
/// <summary>Fluent helpers for status indicators: preset styling and one-shot printing.</summary>
public static class StatusIndicatorExtensions
{
    /// <summary>Prints a status line with the given message (plain-text safe).</summary>
    public static void Print(this StatusIndicator indicator, string message)
    {
        ArgumentNullException.ThrowIfNull(indicator);
        indicator.WithMessage(message);
        (int width, _) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(1, width), 1);
        indicator.Render(buffer, 0, 0, buffer.Width);
        UI.PrintTreeRows(buffer, 1);
    }
}
