using Consolette.Rendering;

namespace Consolette;

/// <summary>What a <see cref="QrCode"/> is made of.</summary>
public enum QrShape
{
    /// <summary>Half blocks: one column and half a row for every module.</summary>
    Half,

    /// <summary>Two columns and one row for every module.</summary>
    Block,

    /// <summary>Two <c>#</c> for every module.</summary>
    Letter,
}

/// <summary>The look of a <see cref="QrCode"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record QrStyle
{
    /// <summary>What the modules are made of.</summary>
    public QrShape Shape { get; init; } = QrShape.Half;

    /// <summary>The dark modules have the main color of the theme, as dark as a camera needs it.</summary>
    public bool Tinted { get; init; }

    /// <summary>The dark modules have the colors of this gradient, as dark as a camera needs them.</summary>
    public Gradient? Gradient { get; init; }

    /// <summary>Light modules on a dark background. Phones can read it, a few old readers cannot.</summary>
    public bool Inverse { get; init; }

    /// <summary>A frame around the code.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="QrCode"/>.</summary>
public static class QrStyles
{
    /// <summary>Half blocks, small and square. The default.</summary>
    public static QrStyle HalfBlocks { get; } = new();

    /// <summary>Twice as large, for a projector or a screen far away.</summary>
    public static QrStyle Blocks { get; } = new() { Shape = QrShape.Block };

    /// <summary>In the main color of the theme.</summary>
    public static QrStyle Tinted { get; } = new() { Tinted = true };

    /// <summary>With colors that flow.</summary>
    public static QrStyle Neon { get; } = new() { Gradient = Gradient.Neon };

    /// <summary>Light on dark.</summary>
    public static QrStyle Inverse { get; } = new() { Inverse = true };

    /// <summary>In a frame.</summary>
    public static QrStyle Framed { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>ASCII characters only.</summary>
    public static QrStyle Ascii { get; } = new() { Shape = QrShape.Letter, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<QrStyle> All { get; } = [HalfBlocks, Blocks, Tinted, Neon, Inverse, Framed, Ascii];
}
