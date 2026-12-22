namespace Consolette;

/// <summary>The look of <see cref="Columns"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record ColumnsStyle
{
    /// <summary>Empty columns between two components.</summary>
    public int Gap { get; init; } = 2;

    /// <summary>All columns get the same width.</summary>
    public bool Equal { get; init; }

    /// <summary>A line between two components, or null.</summary>
    public char? Divider { get; init; }

    /// <summary>A frame around every component, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for <see cref="Columns"/>.</summary>
public static class ColumnsStyles
{
    /// <summary>Two spaces between the columns. The default.</summary>
    public static ColumnsStyle Plain { get; } = new();

    /// <summary>All columns are equally wide and use the whole window.</summary>
    public static ColumnsStyle Equal { get; } = new() { Equal = true };

    /// <summary>More space between the columns.</summary>
    public static ColumnsStyle Wide { get; } = new() { Gap = 6 };

    /// <summary>A thin line between the columns.</summary>
    public static ColumnsStyle Divided { get; } = new() { Gap = 1, Divider = '│' };

    /// <summary>A heavy line between the columns.</summary>
    public static ColumnsStyle Heavy { get; } = new() { Gap = 1, Divider = '┃' };

    /// <summary>A dotted line between the columns.</summary>
    public static ColumnsStyle Dotted { get; } = new() { Gap = 1, Divider = '┊' };

    /// <summary>A rounded frame around every column.</summary>
    public static ColumnsStyle Boxed { get; } = new() { Gap = 1, Frame = PaneStyles.Rounded };

    /// <summary>Frames of the same width.</summary>
    public static ColumnsStyle Tiles { get; } = new() { Gap = 1, Equal = true, Frame = PaneStyles.Heavy };

    /// <summary>ASCII characters only.</summary>
    public static ColumnsStyle Ascii { get; } = new() { Gap = 1, Divider = '|', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ColumnsStyle> All { get; } = [Plain, Equal, Wide, Divided, Heavy, Dotted, Boxed, Tiles, Ascii];
}
