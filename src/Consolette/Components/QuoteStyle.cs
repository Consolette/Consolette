namespace Consolette;

/// <summary>How a <see cref="Quote"/> is arranged.</summary>
public enum QuoteShape
{
    /// <summary>A bar at the left.</summary>
    Bar,

    /// <summary>Quotation marks around the words.</summary>
    Marks,

    /// <summary>Big quotation marks at the left.</summary>
    BigMarks,

    /// <summary>A frame with the author in its lower line.</summary>
    Frame,

    /// <summary>In the middle of the window.</summary>
    Centered,

    /// <summary>A line above and below.</summary>
    Lines,
}

/// <summary>The look of a <see cref="Quote"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record QuoteStyle
{
    /// <summary>How the quote is arranged.</summary>
    public QuoteShape Shape { get; init; }

    /// <summary>The text before every row, for the shape with a bar.</summary>
    public string Bar { get; init; } = "▌ ";

    /// <summary>The text before the author.</summary>
    public string Dash { get; init; } = "— ";

    /// <summary>The frame, for the shape with a frame.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Quote"/>.</summary>
public static class QuoteStyles
{
    /// <summary>A bar at the left. The default.</summary>
    public static QuoteStyle Bar { get; } = new();

    /// <summary>Quotation marks, the author at the right.</summary>
    public static QuoteStyle Marks { get; } = new() { Shape = QuoteShape.Marks };

    /// <summary>Two big quotation marks beside the words.</summary>
    public static QuoteStyle BigMarks { get; } = new() { Shape = QuoteShape.BigMarks };

    /// <summary>A rounded frame with the author in its lower line.</summary>
    public static QuoteStyle Boxed { get; } = new() { Shape = QuoteShape.Frame, Frame = PaneStyles.Rounded };

    /// <summary>A card with its own background.</summary>
    public static QuoteStyle Card { get; } = new() { Shape = QuoteShape.Frame, Frame = PaneStyles.Card };

    /// <summary>In the middle of the window.</summary>
    public static QuoteStyle Centered { get; } = new() { Shape = QuoteShape.Centered };

    /// <summary>A line above and below.</summary>
    public static QuoteStyle Lines { get; } = new() { Shape = QuoteShape.Lines };

    /// <summary>ASCII characters only, like in a mail.</summary>
    public static QuoteStyle Ascii { get; } = new() { Bar = "> ", Dash = "-- ", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<QuoteStyle> All { get; } = [Bar, Marks, BigMarks, Boxed, Card, Centered, Lines, Ascii];
}
