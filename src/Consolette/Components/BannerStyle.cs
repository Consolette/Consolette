namespace Consolette;

/// <summary>How the letters of a <see cref="Banner"/> are drawn.</summary>
public enum BannerShape
{
    /// <summary>Half blocks: smooth, with round corners.</summary>
    Halves,

    /// <summary>Whole blocks, two for every dot.</summary>
    Blocks,

    /// <summary>Braille dots: small and fine.</summary>
    Braille,

    /// <summary>Blocks that become lighter from top to bottom.</summary>
    Shades,

    /// <summary>Half blocks with a shadow. <see cref="BannerStyle.ShadowRight"/> and <see cref="BannerStyle.ShadowDown"/> say where it falls.</summary>
    Shadow,

    /// <summary>A thin line around every letter.</summary>
    Outline,

    /// <summary>Every letter is made of itself.</summary>
    Letters,

    /// <summary>ASCII characters.</summary>
    Ascii,

    /// <summary>Smooth letters that lean to the right.</summary>
    Slant,

    /// <summary>Strong letters with a line behind them, as if they stood in front of the window.</summary>
    Depth,

    /// <summary>Letters of thin lines, three rows high.</summary>
    Thin,
}

/// <summary>How a <see cref="Banner"/> moves when it is played, see <see cref="Banner.Play"/>.</summary>
public enum BannerMove
{
    /// <summary>A light runs over the letters.</summary>
    Light,

    /// <summary>The letters appear one after the other.</summary>
    Write,

    /// <summary>The colors flow through the letters once.</summary>
    Flow,
}

/// <summary>How close the letters of a <see cref="Banner"/> stand together.</summary>
public enum BannerSpacing
{
    /// <summary>As the font says.</summary>
    Normal,

    /// <summary>More space. The letters of a FIGlet font keep their whole width.</summary>
    Wide,

    /// <summary>The letters move together until they nearly touch.</summary>
    Close,

    /// <summary>The letters touch. Those of a FIGlet font share their sides.</summary>
    Merged,
}

/// <summary>The look of a <see cref="Banner"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record BannerStyle
{
    /// <summary>How the letters are drawn.</summary>
    public BannerShape Shape { get; init; }

    /// <summary>The color flows through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>A gradient flows to the right and down at the same time.</summary>
    public bool Diagonal { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    /// <summary>How far a shadow falls to the right, from -4 to 4. One is the width of a character, less than zero is to the left.</summary>
    public int ShadowRight { get; init; } = 1;

    /// <summary>How far a shadow falls down, from -4 to 4. One is half a row, less than zero is up.</summary>
    public int ShadowDown { get; init; } = 1;
}

/// <summary>Ready-made looks for a <see cref="Banner"/>.</summary>
public static class BannerStyles
{
    /// <summary>Smooth letters of half blocks. The default.</summary>
    public static BannerStyle Half { get; } = new();

    /// <summary>Large letters of whole blocks.</summary>
    public static BannerStyle Block { get; } = new() { Shape = BannerShape.Blocks };

    /// <summary>Small, fine letters of Braille dots.</summary>
    public static BannerStyle Braille { get; } = new() { Shape = BannerShape.Braille };

    /// <summary>Blocks that become lighter from top to bottom.</summary>
    public static BannerStyle Shade { get; } = new() { Shape = BannerShape.Shades };

    /// <summary>Smooth letters with a shadow.</summary>
    public static BannerStyle Shadow { get; } = new() { Shape = BannerShape.Shadow };

    /// <summary>Smooth letters that stand out, with a dark side.</summary>
    public static BannerStyle Raised { get; } = new() { Shape = BannerShape.Shadow, ShadowRight = 2, ShadowDown = 2 };

    /// <summary>Smooth letters that lean to the right.</summary>
    public static BannerStyle Slant { get; } = new() { Shape = BannerShape.Slant };

    /// <summary>Strong letters with a line behind them.</summary>
    public static BannerStyle Depth { get; } = new() { Shape = BannerShape.Depth };

    /// <summary>Letters of thin lines.</summary>
    public static BannerStyle Thin { get; } = new() { Shape = BannerShape.Thin };

    /// <summary>Only a thin line around every letter.</summary>
    public static BannerStyle Outline { get; } = new() { Shape = BannerShape.Outline };

    /// <summary>Every big letter is made of small ones.</summary>
    public static BannerStyle Letters { get; } = new() { Shape = BannerShape.Letters };

    /// <summary>Smooth letters in the gradient of the theme.</summary>
    public static BannerStyle Gradient { get; } = new() { Gradient = true, Diagonal = true };

    /// <summary>ASCII characters only.</summary>
    public static BannerStyle Ascii { get; } = new() { Shape = BannerShape.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<BannerStyle> All { get; } = [Half, Slant, Depth, Raised, Shadow, Thin, Outline, Block, Shade, Braille, Letters, Gradient, Ascii];
}
