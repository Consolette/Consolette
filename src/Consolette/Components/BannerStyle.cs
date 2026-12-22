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

    /// <summary>Half blocks with a shadow.</summary>
    Shadow,

    /// <summary>A thin line around every letter.</summary>
    Outline,

    /// <summary>Every letter is made of itself.</summary>
    Letters,

    /// <summary>ASCII characters.</summary>
    Ascii,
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

    /// <summary>Only a thin line around every letter.</summary>
    public static BannerStyle Outline { get; } = new() { Shape = BannerShape.Outline };

    /// <summary>Every big letter is made of small ones.</summary>
    public static BannerStyle Letters { get; } = new() { Shape = BannerShape.Letters };

    /// <summary>Smooth letters in the gradient of the theme.</summary>
    public static BannerStyle Gradient { get; } = new() { Gradient = true, Diagonal = true };

    /// <summary>ASCII characters only.</summary>
    public static BannerStyle Ascii { get; } = new() { Shape = BannerShape.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<BannerStyle> All { get; } = [Half, Block, Braille, Shade, Shadow, Outline, Letters, Gradient, Ascii];
}
