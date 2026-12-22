using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>The look of a <see cref="Callout"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record CalloutStyle
{
    /// <summary>A bar on the left side, or null.</summary>
    public char? Side { get; init; }

    /// <summary>A frame around the message, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Lines above and below, or null.</summary>
    public char? Rules { get; init; }

    /// <summary>Only the sign and the text, without the title.</summary>
    public bool OneLine { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Callout"/>.</summary>
public static class CalloutStyles
{
    /// <summary>A bar on the left. The default.</summary>
    public static CalloutStyle Bar { get; } = new() { Side = '┃' };

    /// <summary>A thick bar on the left.</summary>
    public static CalloutStyle HeavyBar { get; } = new() { Side = '█' };

    /// <summary>A rounded frame.</summary>
    public static CalloutStyle Box { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>A double frame, for the most important message.</summary>
    public static CalloutStyle Double { get; } = new() { Frame = PaneStyles.Double };

    /// <summary>A line above and below.</summary>
    public static CalloutStyle Lines { get; } = new() { Rules = '─' };

    /// <summary>Only the sign and the text.</summary>
    public static CalloutStyle Quiet { get; } = new() { OneLine = true };

    /// <summary>ASCII characters only.</summary>
    public static CalloutStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<CalloutStyle> All { get; } = [Bar, HeavyBar, Box, Double, Lines, Quiet, Ascii];
}
