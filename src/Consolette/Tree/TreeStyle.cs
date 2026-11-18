using Consolette.Style;

namespace Consolette;

/// <summary>
/// Visual style of a <see cref="Tree"/>: connector glyphs, title emphasis and indentation.
/// Create variants with <c>with</c> expressions, e.g. <c>TreeStyles.Rounded with { Ascii = true }</c>.
/// </summary>
public sealed record TreeStyle
{
    /// <summary>Connector glyph family.</summary>
    public TreeConnector Family { get; init; } = TreeConnector.Round;

    /// <summary>Bold titles for root nodes.</summary>
    public bool BoldRoots { get; init; }

    /// <summary>Color root titles with the accent color.</summary>
    public bool AccentRoots { get; init; }

    /// <summary>Muted color for leaf nodes.</summary>
    public bool MutedLeaves { get; init; }

    /// <summary>Two-space indent instead of the connector width (flatter look).</summary>
    public bool FlatIndent { get; init; }

    /// <summary>Use pure ASCII connectors (+-- and |).</summary>
    public bool Ascii { get; init; }

    /// <summary>Custom root title color override (null = theme default).</summary>
    public UiColor? RootColor { get; init; }

    /// <summary>Custom leaf title color override (null = theme default).</summary>
    public UiColor? LeafColor { get; init; }
}

/// <summary>Connector glyph families for trees.</summary>
public enum TreeConnector
{
    /// <summary>Rounded connectors (╰─, ├─).</summary>
    Round,

    /// <summary>Square connectors (╰─, ├─ with sharp corners).</summary>
    Square,

    /// <summary>Heavy connectors (━┃ family).</summary>
    Heavy,

    /// <summary>Double-line connectors.</summary>
    Double,

    /// <summary>Plain ASCII (+-- and |--).</summary>
    Ascii,
}

/// <summary>Ready-made <see cref="TreeStyle"/> presets. All work in every theme and have ASCII fallbacks.</summary>
public static class TreeStyles
{
    /// <summary>Rounded connectors, default look.</summary>
    public static TreeStyle Round { get; } = new();

    /// <summary>Rounded connectors, bold roots.</summary>
    public static TreeStyle BoldRoots { get; } = new() { BoldRoots = true };

    /// <summary>Rounded connectors, accent-colored roots.</summary>
    public static TreeStyle AccentRoots { get; } = new() { AccentRoots = true };

    /// <summary>Rounded connectors, muted leaves.</summary>
    public static TreeStyle MutedLeaves { get; } = new() { MutedLeaves = true };

    /// <summary>Heavy connectors.</summary>
    public static TreeStyle Heavy { get; } = new() { Family = TreeConnector.Heavy };

    /// <summary>Double-line connectors.</summary>
    public static TreeStyle Double { get; } = new() { Family = TreeConnector.Double };

    /// <summary>Flat two-space indent, no connectors.</summary>
    public static TreeStyle Flat { get; } = new() { FlatIndent = true };

    /// <summary>Pure ASCII (+-- and |--).</summary>
    public static TreeStyle Ascii { get; } = new() { Ascii = true, Family = TreeConnector.Ascii };

    /// <summary>Rounded look with accent roots and muted leaves.</summary>
    public static TreeStyle Rounded { get; } = new() { AccentRoots = true, MutedLeaves = true };

    /// <summary>All presets, for galleries and tests.</summary>
    public static IReadOnlyList<TreeStyle> All { get; } =
    [
        Round, BoldRoots, AccentRoots, MutedLeaves, Heavy, Double, Flat, Ascii, Rounded,
    ];
}