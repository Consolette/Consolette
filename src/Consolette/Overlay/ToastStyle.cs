namespace Consolette;

/// <summary>How a <see cref="Toast"/> is drawn.</summary>
public enum ToastShape
{
    /// <summary>A frame around the message.</summary>
    Card,

    /// <summary>A filled row in the color of the message.</summary>
    Pill,

    /// <summary>A thick line at the left side and a quiet background.</summary>
    Bar,

    /// <summary>A quiet background with soft edges, no line.</summary>
    Soft,

    /// <summary>Only the sign and the text.</summary>
    Line,
}

/// <summary>The look of a short message. Presets are in <see cref="ToastStyles"/>.</summary>
public sealed record ToastStyle
{
    /// <summary>How the message is drawn.</summary>
    public ToastShape Shape { get; init; }

    /// <summary>The frame of a <see cref="ToastShape.Card"/>. Its color is the one of the message.</summary>
    public PaneStyle Frame { get; init; } = PaneStyles.Rounded;

    /// <summary>The line at the bottom of a card gets shorter as long as the message stays.</summary>
    public bool ShowsTime { get; init; }

    /// <summary>Empty rows between two messages.</summary>
    public int Gap { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for short messages.</summary>
public static class ToastStyles
{
    /// <summary>A frame in the color of the message. The default.</summary>
    public static ToastStyle Card { get; } = new();

    /// <summary>A frame whose lower line shows how long the message stays.</summary>
    public static ToastStyle Timer { get; } = new() { ShowsTime = true };

    /// <summary>A filled row.</summary>
    public static ToastStyle Pill { get; } = new() { Shape = ToastShape.Pill, Gap = 1 };

    /// <summary>A thick line at the left side.</summary>
    public static ToastStyle Bar { get; } = new() { Shape = ToastShape.Bar, Gap = 1 };

    /// <summary>A quiet background with soft edges.</summary>
    public static ToastStyle Soft { get; } = new() { Shape = ToastShape.Soft };

    /// <summary>A heavy frame, for something that nobody may miss.</summary>
    public static ToastStyle Heavy { get; } = new() { Frame = PaneStyles.Heavy };

    /// <summary>Only the sign and the text.</summary>
    public static ToastStyle Line { get; } = new() { Shape = ToastShape.Line };

    /// <summary>ASCII characters only.</summary>
    public static ToastStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ToastStyle> All { get; } = [Card, Timer, Pill, Bar, Soft, Heavy, Line, Ascii];
}

/// <summary>What all short messages of the program have in common, see <see cref="UI.Toasts"/>.</summary>
public sealed class ToastSettings
{
    /// <summary>The look.</summary>
    public ToastStyle Style { get => field ?? ToastStyles.Card; set => field = value ?? throw new ArgumentNullException(nameof(value)); }

    /// <summary>The place in the window.</summary>
    public Spot Spot { get; set; } = Spot.TopRight;

    /// <summary>How long a message stays.</summary>
    public TimeSpan Stays { get; set; } = TimeSpan.FromSeconds(4);

    /// <summary>The largest number of messages at the same time. The oldest one goes first.</summary>
    public int Most { get; set; } = 5;
}
