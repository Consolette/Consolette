namespace Consolette;

/// <summary>The form of a <see cref="Gauge"/>.</summary>
public enum GaugeShape
{
    /// <summary>A bar in one row.</summary>
    Bar,

    /// <summary>A bar above a scale with numbers.</summary>
    Meter,

    /// <summary>A half circle that fills up.</summary>
    Arc,

    /// <summary>A half circle with a needle, like in a car.</summary>
    Needle,

    /// <summary>A glass tube that stands.</summary>
    Thermometer,
}

/// <summary>The look of a <see cref="Gauge"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record GaugeStyle
{
    /// <summary>The form.</summary>
    public GaugeShape Shape { get; init; }

    /// <summary>The character of the filled part of a bar.</summary>
    public char Full { get; init; } = '▰';

    /// <summary>The character of the rest of a bar.</summary>
    public char Empty { get; init; } = '▱';

    /// <summary>How many pieces a bar has. 0: as many as fit.</summary>
    public int Pieces { get; init; }

    /// <summary>The columns of one piece.</summary>
    public int Piece { get; init; } = 1;

    /// <summary>There is a space between the pieces.</summary>
    public bool Spaced { get; init; }

    /// <summary>One solid bar with the number on it.</summary>
    public bool Inside { get; init; }

    /// <summary>The largest number of columns of a bar.</summary>
    public int Longest { get; init; } = 40;

    /// <summary>The text before the bar.</summary>
    public string Open { get; init; } = string.Empty;

    /// <summary>The text behind the bar.</summary>
    public string Close { get; init; } = string.Empty;

    /// <summary>Without zones the color flows through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Gauge"/>.</summary>
public static class GaugeStyles
{
    /// <summary>Slanted segments in one row. The default.</summary>
    public static GaugeStyle Segments { get; } = new() { Gradient = true };

    /// <summary>A bar above a scale with numbers.</summary>
    public static GaugeStyle Meter { get; } = new() { Shape = GaugeShape.Meter, Gradient = true };

    /// <summary>A half circle that fills up.</summary>
    public static GaugeStyle Arc { get; } = new() { Shape = GaugeShape.Arc, Gradient = true };

    /// <summary>A half circle with a needle.</summary>
    public static GaugeStyle Needle { get; } = new() { Shape = GaugeShape.Needle };

    /// <summary>One solid bar with the number on it.</summary>
    public static GaugeStyle Solid { get; } = new() { Inside = true };

    /// <summary>Ten blocks, one for every tenth.</summary>
    public static GaugeStyle Blocks { get; } = new() { Full = '▇', Empty = '▁', Pieces = 10, Piece = 2, Spaced = true };

    /// <summary>Ten dots.</summary>
    public static GaugeStyle Dots { get; } = new() { Full = '●', Empty = '○', Pieces = 10, Spaced = true };

    /// <summary>A thermometer that stands.</summary>
    public static GaugeStyle Thermometer { get; } = new() { Shape = GaugeShape.Thermometer };

    /// <summary>ASCII characters only.</summary>
    public static GaugeStyle Ascii { get; } = new() { Full = '#', Empty = '-', Open = "[", Close = "]", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<GaugeStyle> All { get; } = [Segments, Meter, Arc, Needle, Solid, Blocks, Dots, Thermometer, Ascii];
}
