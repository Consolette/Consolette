namespace Consolette;

/// <summary>The look of a <see cref="Sparkline"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record SparklineStyle
{
    /// <summary>The characters from the lowest to the highest value.</summary>
    public string Levels { get; init; } = "▁▂▃▄▅▆▇█";

    /// <summary>The height in rows.</summary>
    public int Height { get; init; } = 1;

    /// <summary>The highest value has the success color, the lowest one the error color.</summary>
    public bool MarkHighLow { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Sparkline"/>.</summary>
public static class SparklineStyles
{
    /// <summary>Bars of eight heights. The default.</summary>
    public static SparklineStyle Bars { get; } = new();

    /// <summary>A thin line that moves up and down.</summary>
    public static SparklineStyle Line { get; } = new() { Levels = "⎽⎼─⎻⎺" };

    /// <summary>From light to dark.</summary>
    public static SparklineStyle Shade { get; } = new() { Levels = "░▒▓█" };

    /// <summary>Marks the highest and the lowest value.</summary>
    public static SparklineStyle HighLow { get; } = new() { MarkHighLow = true };

    /// <summary>Three rows high.</summary>
    public static SparklineStyle Tall { get; } = new() { Height = 3 };

    /// <summary>Columns of dots.</summary>
    public static SparklineStyle Dots { get; } = new() { Levels = "⣀⣤⣶⣿" };

    /// <summary>ASCII characters only.</summary>
    public static SparklineStyle Ascii { get; } = new() { Levels = "_.-=+*#", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<SparklineStyle> All { get; } = [Bars, Line, Shade, HighLow, Tall, Dots, Ascii];
}
