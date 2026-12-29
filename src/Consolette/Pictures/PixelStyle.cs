namespace Consolette;

/// <summary>What the pixels of a <see cref="Canvas"/> or a <see cref="Picture"/> are made of.</summary>
public enum PixelShape
{
    /// <summary>Half blocks: two pixels in one character.</summary>
    Half,

    /// <summary>Quarter blocks: four pixels in one character.</summary>
    Quarter,

    /// <summary>Braille dots: eight fine dots in one character, all in one color.</summary>
    Braille,

    /// <summary>One whole block for every pixel.</summary>
    Block,

    /// <summary>One round dot for every pixel, two characters wide.</summary>
    Dot,

    /// <summary>One character for every pixel. Light and dark pixels get different ones.</summary>
    Letter,

    /// <summary>Letters that also show pixels in the upper or lower half: <c>'</c> and <c>.</c></summary>
    HalfLetter,

    /// <summary>For every character the block that fits best: halves, quarters or eighths, in two colors.</summary>
    Fine,
}

/// <summary>The look of a <see cref="Canvas"/> or a <see cref="Picture"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record PixelStyle
{
    /// <summary>What the pixels are made of.</summary>
    public PixelShape Shape { get; init; } = PixelShape.Half;

    /// <summary>The characters for letters, from dark to light. The first one is for black.</summary>
    public string Letters { get; init; } = " .:-=+*#%@";

    /// <summary>The character of pixels that are empty, or null. Only for round dots.</summary>
    public char? Unlit { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    /// <summary>The columns of one group of pixels.</summary>
    internal int Columns => Shape == PixelShape.Dot ? 2 : 1;

    /// <summary>The pixels of one group beside and below each other.</summary>
    internal (int Across, int Down) Group => Shape switch
    {
        PixelShape.Half or PixelShape.HalfLetter => (1, 2),
        PixelShape.Quarter => (2, 2),
        PixelShape.Braille => (2, 4),
        PixelShape.Fine => (FineBlocks.Fields, FineBlocks.Fields),
        _ => (1, 1),
    };
}

/// <summary>Ready-made looks for a <see cref="Canvas"/> and a <see cref="Picture"/>.</summary>
public static class PixelStyles
{
    /// <summary>Half blocks: every pixel is a small square with its own color. The default of a <see cref="Canvas"/>.</summary>
    public static PixelStyle HalfBlocks { get; } = new();

    /// <summary>The block that fits best for every character, so edges are clear. The default of a <see cref="Picture"/>.</summary>
    public static PixelStyle Fine { get; } = new() { Shape = PixelShape.Fine };

    /// <summary>Quarter blocks: finer edges, two colors in one character.</summary>
    public static PixelStyle Quarter { get; } = new() { Shape = PixelShape.Quarter };

    /// <summary>Braille dots: the finest lines.</summary>
    public static PixelStyle Braille { get; } = new() { Shape = PixelShape.Braille };

    /// <summary>Big blocks.</summary>
    public static PixelStyle Blocks { get; } = new() { Shape = PixelShape.Block };

    /// <summary>Round lamps like on a scoreboard. The dark ones can be seen too.</summary>
    public static PixelStyle Dots { get; } = new() { Shape = PixelShape.Dot, Unlit = '·' };

    /// <summary>Shaded blocks: light pixels are denser.</summary>
    public static PixelStyle Shades { get; } = new() { Shape = PixelShape.Letter, Letters = " ░▒▓█" };

    /// <summary>Colored letters: light pixels get letters with more ink.</summary>
    public static PixelStyle Letters { get; } = new() { Shape = PixelShape.Letter, Letters = " .,:;i1tfLCG08@" };

    /// <summary>ASCII characters only.</summary>
    public static PixelStyle Ascii { get; } = new() { Shape = PixelShape.HalfLetter, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<PixelStyle> All { get; } = [HalfBlocks, Fine, Quarter, Braille, Blocks, Dots, Shades, Letters, Ascii];
}
