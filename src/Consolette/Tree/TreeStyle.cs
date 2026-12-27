namespace Consolette;

/// <summary>What the colors of a <see cref="Tree"/> show.</summary>
public enum TreePaint
{
    /// <summary>Calm: the lines are muted, the texts have the normal color.</summary>
    None,

    /// <summary>Branches with something below them have the accent color.</summary>
    Parents,

    /// <summary>Every level has its own color, the lines too.</summary>
    Levels,
}

/// <summary>
/// The look of a <see cref="Tree"/>. Make your own with a <c>with</c> expression. <see cref="Branch"/>,
/// <see cref="End"/> and <see cref="Line"/> must have the same width.
/// </summary>
public sealed record TreeStyle
{
    /// <summary>The line to a branch that has another one below it.</summary>
    public string Branch { get; init; } = "├─ ";

    /// <summary>The line to the last branch.</summary>
    public string End { get; init; } = "╰─ ";

    /// <summary>The line that goes past the branches of a lower level.</summary>
    public string Line { get; init; } = "│  ";

    /// <summary>A sign before a branch with something below it.</summary>
    public string ParentMark { get; init; } = string.Empty;

    /// <summary>A sign before a branch with nothing below it.</summary>
    public string LeafMark { get; init; } = string.Empty;

    /// <summary>A sign before a branch that is folded.</summary>
    public string? FoldedMark { get; init; }

    /// <summary>What the colors show.</summary>
    public TreePaint Paint { get; init; } = TreePaint.Parents;

    /// <summary>Bold texts for branches with something below them.</summary>
    public bool BoldParents { get; init; }

    /// <summary>A quiet color for branches with nothing below them.</summary>
    public bool MutedLeaves { get; init; }

    /// <summary>Numbers like 1.2.1 before the texts.</summary>
    public bool Numbers { get; init; }

    /// <summary>An own color for branches with something below them.</summary>
    public UiColor? ParentColor { get; init; }

    /// <summary>An own color for branches with nothing below them.</summary>
    public UiColor? LeafColor { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Tree"/>.</summary>
public static class TreeStyles
{
    /// <summary>Thin lines with round ends. The default.</summary>
    public static TreeStyle Rounded { get; } = new();

    /// <summary>Every level has its own color.</summary>
    public static TreeStyle Rainbow { get; } = new() { Paint = TreePaint.Levels };

    /// <summary>Folders with a triangle, files with a dot.</summary>
    public static TreeStyle Folders { get; } = new() { ParentMark = "▾ ", LeafMark = "· ", FoldedMark = "▸ ", BoldParents = true };

    /// <summary>A point at every branch, like stations on a line.</summary>
    public static TreeStyle Stations { get; } = new() { Branch = "├─", End = "╰─", Line = "│ ", ParentMark = "◆ ", LeafMark = "○ ", Paint = TreePaint.Levels };

    /// <summary>Numbers like in a book: 1.2.1.</summary>
    public static TreeStyle Numbered { get; } = new() { Branch = "  ", End = "  ", Line = "  ", Numbers = true, BoldParents = true };

    /// <summary>Thick lines.</summary>
    public static TreeStyle Heavy { get; } = new() { Branch = "┣━ ", End = "┗━ ", Line = "┃  ", BoldParents = true };

    /// <summary>Double lines.</summary>
    public static TreeStyle Double { get; } = new() { Branch = "╠═ ", End = "╚═ ", Line = "║  " };

    /// <summary>Dotted lines and quiet texts at the ends.</summary>
    public static TreeStyle Dotted { get; } = new() { Branch = "┊┄ ", End = "┊┄ ", Line = "┊  ", MutedLeaves = true };

    /// <summary>Only guide lines, like in an editor.</summary>
    public static TreeStyle Guides { get; } = new() { Branch = "│ ", End = "│ ", Line = "│ ", MutedLeaves = true };

    /// <summary>Arrows to every branch.</summary>
    public static TreeStyle Arrows { get; } = new() { Branch = "├▸ ", End = "└▸ ", Line = "│  " };

    /// <summary>No lines, only space.</summary>
    public static TreeStyle Flat { get; } = new() { Branch = "  ", End = "  ", Line = "  ", BoldParents = true };

    /// <summary>ASCII characters only.</summary>
    public static TreeStyle Ascii { get; } = new() { Branch = "+- ", End = "`- ", Line = "|  ", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<TreeStyle> All { get; } =
        [Rounded, Rainbow, Folders, Stations, Numbered, Heavy, Double, Dotted, Guides, Arrows, Flat, Ascii];
}
