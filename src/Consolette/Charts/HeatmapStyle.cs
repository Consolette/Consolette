namespace Consolette;

/// <summary>The look of a <see cref="Heatmap"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record HeatmapStyle
{
    internal const string AsciiLevels = ".:-=+*#%@";

    /// <summary>The signs from the lowest to the highest value.</summary>
    public string Glyphs { get; init; } = "░▒▓█";

    /// <summary>The cells are filled with color and touch each other.</summary>
    public bool Filled { get; init; }

    /// <summary>There is a space between the signs.</summary>
    public bool Gap { get; init; }

    /// <summary>The value stands in the cell when there is room.</summary>
    public bool ShowValues { get; init; }

    /// <summary>The numbers themselves have the color, without a filled cell.</summary>
    public bool OnlyNumbers { get; init; }

    /// <summary>From good over attention to bad, in the colors of the theme.</summary>
    public bool Traffic { get; init; }

    /// <summary>The colors of the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>Only the signs show the value, all in one color.</summary>
    public bool OneColor { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Heatmap"/>.</summary>
public static class HeatmapStyles
{
    /// <summary>Filled cells with the value in them. The default.</summary>
    public static HeatmapStyle Blocks { get; } = new() { Filled = true, ShowValues = true };

    /// <summary>From light to dark in one color.</summary>
    public static HeatmapStyle Shades { get; } = new() { OneColor = true };

    /// <summary>Dots that grow with the value.</summary>
    public static HeatmapStyle Dots { get; } = new() { Glyphs = "·•●", Gap = true };

    /// <summary>Only the numbers, in the color of their value.</summary>
    public static HeatmapStyle Numbers { get; } = new() { ShowValues = true, OnlyNumbers = true, Gradient = true };

    /// <summary>Green, yellow and red: for values where a high one is bad.</summary>
    public static HeatmapStyle Traffic { get; } = new() { Filled = true, ShowValues = true, Traffic = true };

    /// <summary>Filled cells in the colors of the gradient, without numbers.</summary>
    public static HeatmapStyle Glow { get; } = new() { Filled = true, Gradient = true };

    /// <summary>Small squares with space between them. The default for days.</summary>
    public static HeatmapStyle Squares { get; } = new() { Glyphs = "▫■■■■", Gap = true };

    /// <summary>ASCII characters only.</summary>
    public static HeatmapStyle Ascii { get; } = new() { ShowValues = false, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<HeatmapStyle> All { get; } = [Blocks, Shades, Dots, Numbers, Traffic, Glow, Squares, Ascii];
}
