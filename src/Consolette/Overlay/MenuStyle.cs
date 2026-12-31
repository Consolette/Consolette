namespace Consolette;

/// <summary>The look of a <see cref="Menu"/>. Presets are in <see cref="MenuStyles"/>.</summary>
public sealed record MenuStyle
{
    /// <summary>The frame.</summary>
    public PaneStyle Frame { get; init; } = PaneStyles.Rounded;

    /// <summary>How the current entry is marked. Without colors it is always an arrow.</summary>
    public PaletteMark Mark { get; init; }

    /// <summary>The color of the current entry. One with a tone of its own keeps that.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>What happens in a full screen to the picture below, and the shadow.</summary>
    public OverlayStyle Overlay { get; init; } = OverlayStyles.Soft;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Menu"/>.</summary>
public static class MenuStyles
{
    /// <summary>A thin frame with round corners. The default.</summary>
    public static MenuStyle Rounded { get; } = new();

    /// <summary>A quiet background without lines around it.</summary>
    public static MenuStyle Soft { get; } = new() { Frame = PaneStyles.Card, Mark = PaletteMark.Soft };

    /// <summary>A thick line at the left side of the current entry.</summary>
    public static MenuStyle Bar { get; } = new() { Mark = PaletteMark.Bar };

    /// <summary>A frame in the colors of the gradient, with a light around it.</summary>
    public static MenuStyle Glow { get; } = new() { Frame = PaneStyles.Gradient, Mark = PaletteMark.Soft, Overlay = OverlayStyles.Glow with { Dims = false } };

    /// <summary>A double frame with a solid shadow, like in the first programs with windows.</summary>
    public static MenuStyle Classic { get; } = new() { Frame = PaneStyles.Double, Overlay = OverlayStyles.Solid };

    /// <summary>ASCII characters only.</summary>
    public static MenuStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Mark = PaletteMark.Arrow, Overlay = OverlayStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<MenuStyle> All { get; } = [Rounded, Soft, Bar, Glow, Classic, Ascii];
}
