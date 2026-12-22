namespace Consolette;

/// <summary>The look of a <see cref="StatCard"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record StatCardStyle
{
    /// <summary>A frame around the card, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>The frame has the accent color.</summary>
    public bool ColoredEdge { get; init; }

    /// <summary>A bar on the left side, or null.</summary>
    public char? Side { get; init; }

    /// <summary>A line below the card, or null.</summary>
    public char? Under { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="StatCard"/>.</summary>
public static class StatCardStyles
{
    /// <summary>A rounded frame. The default.</summary>
    public static StatCardStyle Boxed { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>A heavy frame in the accent color.</summary>
    public static StatCardStyle Heavy { get; } = new() { Frame = PaneStyles.Heavy, ColoredEdge = true };

    /// <summary>A double frame.</summary>
    public static StatCardStyle Double { get; } = new() { Frame = PaneStyles.Double };

    /// <summary>A bar on the left.</summary>
    public static StatCardStyle Bar { get; } = new() { Side = '┃' };

    /// <summary>Only text.</summary>
    public static StatCardStyle Plain { get; } = new();

    /// <summary>A line below.</summary>
    public static StatCardStyle Underline { get; } = new() { Under = '━' };

    /// <summary>ASCII characters only.</summary>
    public static StatCardStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<StatCardStyle> All { get; } = [Boxed, Heavy, Double, Bar, Plain, Underline, Ascii];
}
