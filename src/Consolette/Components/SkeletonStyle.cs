namespace Consolette;

/// <summary>The look of a <see cref="Skeleton"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record SkeletonStyle
{
    /// <summary>The character of the bars.</summary>
    public char Glyph { get; init; } = '▆';

    /// <summary>The bars have a touch of the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Skeleton"/>.</summary>
public static class SkeletonStyles
{
    /// <summary>Bars with a little space between the rows. The default.</summary>
    public static SkeletonStyle Bars { get; } = new();

    /// <summary>Solid blocks.</summary>
    public static SkeletonStyle Blocks { get; } = new() { Glyph = '█' };

    /// <summary>Thick lines.</summary>
    public static SkeletonStyle Lines { get; } = new() { Glyph = '━' };

    /// <summary>Fine dots.</summary>
    public static SkeletonStyle Dots { get; } = new() { Glyph = '⠶' };

    /// <summary>A raster.</summary>
    public static SkeletonStyle Shade { get; } = new() { Glyph = '▒' };

    /// <summary>Bars with a touch of the gradient.</summary>
    public static SkeletonStyle Gradient { get; } = new() { Gradient = true };

    /// <summary>ASCII characters only.</summary>
    public static SkeletonStyle Ascii { get; } = new() { Glyph = '=', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<SkeletonStyle> All { get; } = [Bars, Blocks, Lines, Dots, Shade, Gradient, Ascii];
}
