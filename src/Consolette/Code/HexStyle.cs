namespace Consolette;

/// <summary>The look of a <see cref="HexView"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record HexStyle
{
    private readonly int _group = 1;

    /// <summary>How many bytes stand together without a space.</summary>
    public int Group
    {
        get => _group;
        init => _group = Math.Clamp(value, 1, 16);
    }

    /// <summary>A line between the numbers and the text.</summary>
    public bool Bars { get; init; }

    /// <summary>A row above that numbers the columns.</summary>
    public bool Header { get; init; }

    /// <summary>A frame around everything, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Small letters: ff and not FF.</summary>
    public bool Lower { get; init; }

    /// <summary>Two dots stand for a zero, so that the other bytes are easy to find.</summary>
    public bool QuietZeros { get; init; }

    /// <summary>The bigger the byte, the farther its background is in the gradient of the theme.</summary>
    public bool Heat { get; init; }

    /// <summary>One small block for every byte, without numbers: for big files.</summary>
    public bool Map { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="HexView"/>.</summary>
public static class HexStyles
{
    /// <summary>Numbers, a line and the text. The default.</summary>
    public static HexStyle Columns { get; } = new() { Bars = true };

    /// <summary>A frame, and a row above that numbers the columns.</summary>
    public static HexStyle Framed { get; } = new() { Bars = true, Header = true, Frame = PaneStyles.Rounded };

    /// <summary>Four bytes together, without lines.</summary>
    public static HexStyle Words { get; } = new() { Group = 4, Lower = true };

    /// <summary>Zeros are dots, so that the other bytes are easy to find.</summary>
    public static HexStyle Sparse { get; } = new() { QuietZeros = true, Group = 2, Bars = true };

    /// <summary>Every byte has a background, from low to high.</summary>
    public static HexStyle Heat { get; } = new() { Heat = true, Bars = true };

    /// <summary>One small block for every byte, for big files.</summary>
    public static HexStyle Map { get; } = new() { Map = true, Heat = true };

    /// <summary>ASCII characters only.</summary>
    public static HexStyle Ascii { get; } = new() { Bars = true, Header = true, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<HexStyle> All { get; } = [Columns, Framed, Words, Sparse, Heat, Map, Ascii];
}
