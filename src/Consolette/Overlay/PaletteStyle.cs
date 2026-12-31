namespace Consolette;

/// <summary>How the current command of a <see cref="Palette"/> or a <see cref="Menu"/> is marked.</summary>
public enum PaletteMark
{
    /// <summary>A filled row.</summary>
    Filled,

    /// <summary>A quiet background.</summary>
    Soft,

    /// <summary>A thick line at the left side.</summary>
    Bar,

    /// <summary>An arrow.</summary>
    Arrow,
}

/// <summary>The look of a <see cref="Palette"/>. Presets are in <see cref="PaletteStyles"/>.</summary>
public sealed record PaletteStyle
{
    /// <summary>The frame.</summary>
    public PaneStyle Frame { get; init; } = PaneStyles.Rounded;

    /// <summary>The sign before the search text.</summary>
    public string Sign { get; init; } = "❯";

    /// <summary>How the current command is marked.</summary>
    public PaletteMark Mark { get; init; }

    /// <summary>A line between the search text and the commands.</summary>
    public bool Line { get; init; } = true;

    /// <summary>The keys look like the ones of a keyboard.</summary>
    public bool KeyCaps { get; init; }

    /// <summary>The color of frame, signs and the current command.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>The place in a full screen.</summary>
    public Spot Spot { get; init; } = Spot.Top;

    /// <summary>In a full screen it goes from one side of the window to the other.</summary>
    public bool Wide { get; init; }

    /// <summary>What happens in a full screen to the picture below, and the shadow.</summary>
    public OverlayStyle Overlay { get; init; } = OverlayStyles.Focus;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Palette"/>.</summary>
public static class PaletteStyles
{
    /// <summary>A frame at the upper edge, like in an editor. The default.</summary>
    public static PaletteStyle Editor { get; } = new();

    /// <summary>A quiet background without lines, in the middle of the window.</summary>
    public static PaletteStyle Soft { get; } = new() { Frame = PaneStyles.CardBar, Mark = PaletteMark.Soft, Line = false, Spot = Spot.Center };

    /// <summary>The keys look like the ones of a keyboard.</summary>
    public static PaletteStyle Keyboard { get; } = new() { KeyCaps = true, Mark = PaletteMark.Bar };

    /// <summary>At the lower edge from side to side, with a colon.</summary>
    public static PaletteStyle Sheet { get; } = new()
    {
        Frame = PaneStyles.Lines,
        Sign = ":",
        Mark = PaletteMark.Arrow,
        Line = false,
        Spot = Spot.Bottom,
        Wide = true,
        Overlay = OverlayStyles.Focus with { Shadow = ShadowKind.None },
    };

    /// <summary>A frame in the colors of the gradient, with a light around it.</summary>
    public static PaletteStyle Glow { get; } = new() { Frame = PaneStyles.Gradient, Mark = PaletteMark.Soft, Overlay = OverlayStyles.Glow };

    /// <summary>A double frame.</summary>
    public static PaletteStyle Classic { get; } = new() { Frame = PaneStyles.Double, Sign = "»", Overlay = OverlayStyles.Solid with { Dims = true } };

    /// <summary>ASCII characters only.</summary>
    public static PaletteStyle Ascii { get; } = new()
    {
        Frame = PaneStyles.Ascii,
        Sign = ">",
        Mark = PaletteMark.Arrow,
        KeyCaps = true,
        Overlay = OverlayStyles.Ascii with { Dims = true },
        Ascii = true,
    };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<PaletteStyle> All { get; } = [Editor, Soft, Keyboard, Sheet, Glow, Classic, Ascii];
}
