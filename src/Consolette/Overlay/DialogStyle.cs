namespace Consolette;

/// <summary>How the buttons of a <see cref="Dialog"/> look.</summary>
public enum ButtonShape
{
    /// <summary>A filled field. The chosen one has the color of its tone.</summary>
    Solid,

    /// <summary>Square brackets around the chosen one.</summary>
    Brackets,

    /// <summary>A frame around every button, a heavy one around the chosen one.</summary>
    Framed,

    /// <summary>One button per row, with an arrow before the chosen one. Good for long texts.</summary>
    Rows,
}

/// <summary>The look of a <see cref="Dialog"/>. Presets are in <see cref="DialogStyles"/>.</summary>
public sealed record DialogStyle
{
    /// <summary>The frame.</summary>
    public PaneStyle Frame { get; init; } = PaneStyles.Rounded;

    /// <summary>The color of frame, title and sign.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>A sign before the title, or empty.</summary>
    public string Sign { get; init; } = "";

    /// <summary>Title and text stand in the middle, and the title is a row of its own.</summary>
    public bool Centered { get; init; }

    /// <summary>The look of the buttons.</summary>
    public ButtonShape Buttons { get; init; }

    /// <summary>Where the buttons stand.</summary>
    public TextAlignment ButtonsAt { get; init; } = TextAlignment.Right;

    /// <summary>The place in a full screen.</summary>
    public Spot Spot { get; init; } = Spot.Center;

    /// <summary>In a full screen it goes from one side of the window to the other.</summary>
    public bool Wide { get; init; }

    /// <summary>What happens in a full screen to the picture below, and the shadow.</summary>
    public OverlayStyle Overlay { get; init; } = OverlayStyles.Focus;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Dialog"/>.</summary>
public static class DialogStyles
{
    /// <summary>A frame with the title in its line and the buttons at the right side. The default.</summary>
    public static DialogStyle Window { get; } = new();

    /// <summary>Everything in the middle.</summary>
    public static DialogStyle Centered { get; } = new() { Centered = true, ButtonsAt = TextAlignment.Center };

    /// <summary>The title is a filled row.</summary>
    public static DialogStyle Band { get; } = new() { Frame = PaneStyles.Band, Buttons = ButtonShape.Framed, ButtonsAt = TextAlignment.Center };

    /// <summary>A quiet background instead of lines.</summary>
    public static DialogStyle Card { get; } = new() { Frame = PaneStyles.CardBar, Overlay = OverlayStyles.Focus };

    /// <summary>For something that cannot be undone: a heavy red frame and a sign.</summary>
    public static DialogStyle Danger { get; } = new() { Frame = PaneStyles.Heavy, Tone = Tone.Error, Sign = "!" };

    /// <summary>One button per row, for long answers.</summary>
    public static DialogStyle Choices { get; } = new() { Buttons = ButtonShape.Rows, ButtonsAt = TextAlignment.Left };

    /// <summary>A sheet at the lower edge of the window.</summary>
    public static DialogStyle Sheet { get; } = new()
    {
        Frame = PaneStyles.Lines,
        Spot = Spot.Bottom,
        Wide = true,
        ButtonsAt = TextAlignment.Left,
        Overlay = OverlayStyles.Focus with { Shadow = ShadowKind.None },
    };

    /// <summary>A double frame and brackets, like in the first programs with windows.</summary>
    public static DialogStyle Classic { get; } = new()
    {
        Frame = PaneStyles.Double,
        Buttons = ButtonShape.Brackets,
        ButtonsAt = TextAlignment.Center,
        Overlay = OverlayStyles.Solid with { Dims = true },
    };

    /// <summary>ASCII characters only.</summary>
    public static DialogStyle Ascii { get; } = new()
    {
        Frame = PaneStyles.Ascii,
        Buttons = ButtonShape.Brackets,
        Overlay = OverlayStyles.Ascii with { Dims = true },
        Ascii = true,
    };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<DialogStyle> All { get; } = [Window, Centered, Band, Card, Danger, Choices, Sheet, Classic, Ascii];
}
