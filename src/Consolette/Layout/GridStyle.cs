namespace Consolette;

/// <summary>The look of a <see cref="Grid"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record GridStyle
{
    /// <summary>Empty columns between two cells; with a line, on each side of it.</summary>
    public int Gap { get; init; } = 2;

    /// <summary>Empty rows between two rows; with a line, above and below it.</summary>
    public int RowGap { get; init; }

    /// <summary>The kind of the lines, or none.</summary>
    public LineKind Lines { get; init; } = LineKind.None;

    /// <summary>Lines between the columns.</summary>
    public bool Sides { get; init; }

    /// <summary>Lines between the rows.</summary>
    public bool Between { get; init; }

    /// <summary>The color of the lines. Null: the line color of the theme.</summary>
    public Tone? Tone { get; init; }

    /// <summary>The cells have the card color of the theme.</summary>
    public bool Filled { get; init; }

    /// <summary>Only every second row is filled, over the whole width.</summary>
    public bool EveryOther { get; init; }

    /// <summary>Empty columns inside a cell, on both sides.</summary>
    public int Inside { get; init; }

    /// <summary>Empty rows inside a cell, above and below.</summary>
    public int InsideRows { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Grid"/>.</summary>
public static class GridStyles
{
    /// <summary>Two spaces between the columns. The default.</summary>
    public static GridStyle Plain { get; } = new();

    /// <summary>One space between the columns.</summary>
    public static GridStyle Tight { get; } = new() { Gap = 1 };

    /// <summary>A lot of space, also between the rows.</summary>
    public static GridStyle Airy { get; } = new() { Gap = 5, RowGap = 1 };

    /// <summary>A thin line between the columns.</summary>
    public static GridStyle Divided { get; } = new() { Gap = 1, Lines = LineKind.Light, Sides = true };

    /// <summary>A thin line between the rows.</summary>
    public static GridStyle Ruled { get; } = new() { Lines = LineKind.Light, Between = true };

    /// <summary>Thin lines in both directions.</summary>
    public static GridStyle Crossed { get; } = new() { Gap = 1, Lines = LineKind.Light, Sides = true, Between = true };

    /// <summary>Dotted lines in both directions.</summary>
    public static GridStyle Dotted { get; } = new() { Gap = 1, Lines = LineKind.Dotted, Sides = true, Between = true };

    /// <summary>Thick lines in the main color of the theme.</summary>
    public static GridStyle Bold { get; } = new() { Gap = 1, Lines = LineKind.Heavy, Sides = true, Between = true, Tone = Tone.Accent };

    /// <summary>Every cell is a card.</summary>
    public static GridStyle Cards { get; } = new() { Gap = 2, RowGap = 1, Filled = true, Inside = 2, InsideRows = 1 };

    /// <summary>Every second row is filled.</summary>
    public static GridStyle Bands { get; } = new() { Gap = 2, Filled = true, EveryOther = true, Inside = 1 };

    /// <summary>ASCII characters only.</summary>
    public static GridStyle Ascii { get; } = new() { Gap = 1, Lines = LineKind.Light, Sides = true, Between = true, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<GridStyle> All { get; } = [Plain, Tight, Airy, Divided, Ruled, Crossed, Dotted, Bold, Cards, Bands, Ascii];
}
