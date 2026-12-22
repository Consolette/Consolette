namespace Consolette;

/// <summary>The look of a <see cref="Rule"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record RuleStyle
{
    /// <summary>The character of the line.</summary>
    public char Glyph { get; init; } = '─';

    /// <summary>Where the title is.</summary>
    public TextAlignment Alignment { get; init; } = TextAlignment.Left;

    /// <summary>The text before the title.</summary>
    public string Open { get; init; } = " ";

    /// <summary>The text after the title.</summary>
    public string Close { get; init; } = " ";

    /// <summary>The line has the accent color of the theme.</summary>
    public bool AccentLine { get; init; }

    /// <summary>The line gets thinner from left to right.</summary>
    public bool Fade { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Rule"/>.</summary>
public static class RuleStyles
{
    /// <summary>A thin line, the title on the left. The default.</summary>
    public static RuleStyle Line { get; } = new();

    /// <summary>The title in the middle.</summary>
    public static RuleStyle Centered { get; } = new() { Alignment = TextAlignment.Center };

    /// <summary>The title on the right.</summary>
    public static RuleStyle Right { get; } = new() { Alignment = TextAlignment.Right };

    /// <summary>A heavy line.</summary>
    public static RuleStyle Heavy { get; } = new() { Glyph = '━' };

    /// <summary>Two lines.</summary>
    public static RuleStyle Double { get; } = new() { Glyph = '═' };

    /// <summary>A dashed line.</summary>
    public static RuleStyle Dashed { get; } = new() { Glyph = '╌' };

    /// <summary>A line of dots.</summary>
    public static RuleStyle Dotted { get; } = new() { Glyph = '·' };

    /// <summary>The title between brackets.</summary>
    public static RuleStyle Bracket { get; } = new() { Open = "┤ ", Close = " ├", Alignment = TextAlignment.Center };

    /// <summary>The line in the accent color.</summary>
    public static RuleStyle Accent { get; } = new() { Glyph = '━', AccentLine = true };

    /// <summary>The line gets thinner until it is gone.</summary>
    public static RuleStyle Fade { get; } = new() { Fade = true, AccentLine = true };

    /// <summary>ASCII characters only.</summary>
    public static RuleStyle Ascii { get; } = new() { Glyph = '-', Open = "[ ", Close = " ]", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<RuleStyle> All { get; } =
        [Line, Centered, Right, Heavy, Double, Dashed, Dotted, Bracket, Accent, Fade, Ascii];
}
