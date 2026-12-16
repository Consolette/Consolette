namespace Consolette;

/// <summary>What surrounds something that lies on top.</summary>
public enum ShadowKind
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>A shadow at the right side and below. What stands in it can still be read.</summary>
    Soft,

    /// <summary>A solid shadow of half blocks.</summary>
    Solid,

    /// <summary>A shadow of the character <see cref="OverlayStyle.Pattern"/>.</summary>
    Pattern,

    /// <summary>A light in the main color around all sides.</summary>
    Glow,

    /// <summary>Empty space around all sides.</summary>
    Space,
}

/// <summary>
/// The look of an <see cref="Overlay"/>: what surrounds the upper part and what happens to the lower one. Make your own
/// with <c>OverlayStyles.Soft with { Dims = true }</c>.
/// </summary>
public sealed record OverlayStyle
{
    /// <summary>What surrounds the upper part.</summary>
    public ShadowKind Shadow { get; init; } = ShadowKind.Soft;

    /// <summary>The character of a shadow with a pattern.</summary>
    public char Pattern { get; init; } = '░';

    /// <summary>The part below loses most of its color, so that the eye goes to the upper one.</summary>
    public bool Dims { get; init; }

    /// <summary>The part below disappears behind this character, or null.</summary>
    public char? Veil { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for an <see cref="Overlay"/>.</summary>
public static class OverlayStyles
{
    /// <summary>A shadow that darkens what is below it. The default.</summary>
    public static OverlayStyle Soft { get; } = new();

    /// <summary>A shadow, and everything below is dimmed. The one for questions.</summary>
    public static OverlayStyle Focus { get; } = new() { Dims = true };

    /// <summary>A solid shadow, like in the first programs with windows.</summary>
    public static OverlayStyle Solid { get; } = new() { Shadow = ShadowKind.Solid };

    /// <summary>A shadow of small dots.</summary>
    public static OverlayStyle Dotted { get; } = new() { Shadow = ShadowKind.Pattern };

    /// <summary>A light in the main color around the upper part.</summary>
    public static OverlayStyle Glow { get; } = new() { Shadow = ShadowKind.Glow, Dims = true };

    /// <summary>Empty space around the upper part, no shadow.</summary>
    public static OverlayStyle Space { get; } = new() { Shadow = ShadowKind.Space };

    /// <summary>A pattern hides everything below.</summary>
    public static OverlayStyle Veil { get; } = new() { Shadow = ShadowKind.Space, Veil = '╱' };

    /// <summary>ASCII characters only.</summary>
    public static OverlayStyle Ascii { get; } = new() { Shadow = ShadowKind.Pattern, Pattern = ':', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<OverlayStyle> All { get; } = [Soft, Focus, Solid, Dotted, Glow, Space, Veil, Ascii];
}
