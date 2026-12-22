using Consolette.Rendering;

namespace Consolette;

/// <summary>The look of a <see cref="Split"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record SplitStyle
{
    /// <summary>The kind of the lines between the areas, or none.</summary>
    public LineKind Lines { get; init; } = LineKind.Light;

    /// <summary>A line around all areas.</summary>
    public bool Frame { get; init; }

    /// <summary>Round corners, for thin lines.</summary>
    public bool Round { get; init; }

    /// <summary>A frame of its own around every area.</summary>
    public bool Boxes { get; init; }

    /// <summary>Empty rows between the areas when there are no lines; twice as many columns.</summary>
    public int Gap { get; init; }

    /// <summary>The areas have the card color of the theme.</summary>
    public bool Filled { get; init; }

    /// <summary>The color of the lines. Null: the line color of the theme.</summary>
    public Tone? Tone { get; init; }

    /// <summary>The lines flow through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Split"/>.</summary>
public static class SplitStyles
{
    /// <summary>Thin lines between the areas. The default.</summary>
    public static SplitStyle Lines { get; } = new();

    /// <summary>No lines and no space: the areas touch.</summary>
    public static SplitStyle None { get; } = new() { Lines = LineKind.None };

    /// <summary>Empty space between the areas.</summary>
    public static SplitStyle Air { get; } = new() { Lines = LineKind.None, Gap = 1 };

    /// <summary>Thin lines, also around everything.</summary>
    public static SplitStyle Framed { get; } = new() { Frame = true, Round = true };

    /// <summary>Thick lines in the main color of the theme.</summary>
    public static SplitStyle Heavy { get; } = new() { Lines = LineKind.Heavy, Tone = Tone.Accent };

    /// <summary>Double lines, also around everything.</summary>
    public static SplitStyle Double { get; } = new() { Lines = LineKind.Double, Frame = true };

    /// <summary>Dotted lines.</summary>
    public static SplitStyle Dotted { get; } = new() { Lines = LineKind.Dotted };

    /// <summary>Lines that flow through the gradient of the theme.</summary>
    public static SplitStyle Gradient { get; } = new() { Lines = LineKind.Heavy, Frame = true, Gradient = true };

    /// <summary>A frame around every area.</summary>
    public static SplitStyle Boxes { get; } = new() { Boxes = true };

    /// <summary>Every area is a card.</summary>
    public static SplitStyle Cards { get; } = new() { Lines = LineKind.None, Gap = 1, Filled = true };

    /// <summary>ASCII characters only.</summary>
    public static SplitStyle Ascii { get; } = new() { Frame = true, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<SplitStyle> All { get; } = [Lines, None, Air, Framed, Heavy, Double, Dotted, Gradient, Boxes, Cards, Ascii];
}
