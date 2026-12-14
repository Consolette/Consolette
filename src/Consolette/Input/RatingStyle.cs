namespace Consolette;

/// <summary>How the points of a <see cref="Rating"/> are shown.</summary>
public enum RatingShape
{
    /// <summary>One sign for every point, for example a star.</summary>
    Signs,

    /// <summary>Bars that get higher, like the signal of a phone.</summary>
    Bars,

    /// <summary>The numbers beside each other, the chosen one is a button.</summary>
    Numbers,

    /// <summary>One row for every possible answer, with its word.</summary>
    Rows,
}

/// <summary>The look of a <see cref="Rating"/>. Presets are in <see cref="RatingStyles"/>.</summary>
public sealed record RatingStyle
{
    /// <summary>How the points are shown.</summary>
    public RatingShape Shape { get; init; }

    /// <summary>The sign of a point that is given.</summary>
    public string Full { get; init; } = "★";

    /// <summary>The sign of a point that is not given.</summary>
    public string Empty { get; init; } = "☆";

    /// <summary>The color of the points.</summary>
    public Tone Tone { get; init; } = Tone.Warning;

    /// <summary>Few points are red, many are green.</summary>
    public bool ByValue { get; init; }

    /// <summary>The look of the question. Null: the one of all questions.</summary>
    public PromptStyle? Question { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a rating.</summary>
public static class RatingStyles
{
    /// <summary>Yellow stars. The default.</summary>
    public static RatingStyle Stars { get; } = new();

    /// <summary>Red hearts.</summary>
    public static RatingStyle Hearts { get; } = new() { Full = "♥", Empty = "♡", Tone = Tone.Error };

    /// <summary>Round signs.</summary>
    public static RatingStyle Dots { get; } = new() { Full = "●", Empty = "○", Tone = Tone.Accent };

    /// <summary>Blocks from red to green.</summary>
    public static RatingStyle Blocks { get; } = new() { Full = "██", Empty = "░░", ByValue = true };

    /// <summary>Bars that get higher, like the signal of a phone.</summary>
    public static RatingStyle Signal { get; } = new() { Shape = RatingShape.Bars, Tone = Tone.Success };

    /// <summary>The numbers beside each other, good for 1 to 10.</summary>
    public static RatingStyle Numbers { get; } = new() { Shape = RatingShape.Numbers, Tone = Tone.Accent };

    /// <summary>One row for every answer, with its stars and its word.</summary>
    public static RatingStyle Rows { get; } = new() { Shape = RatingShape.Rows };

    /// <summary>The stars stand in a frame, the question in its line.</summary>
    public static RatingStyle Boxed { get; } = new() { Full = "◆", Empty = "◇", Tone = Tone.Info, Question = PromptStyles.Boxed };

    /// <summary>ASCII characters only.</summary>
    public static RatingStyle Ascii { get; } = new() { Full = "*", Empty = "-", Question = PromptStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<RatingStyle> All { get; } = [Stars, Hearts, Dots, Blocks, Signal, Numbers, Rows, Boxed, Ascii];
}
