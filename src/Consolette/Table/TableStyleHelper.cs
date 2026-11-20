using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// Character pairs used to draw each <see cref="TableFrame"/>. Centralized here
/// so the table renderer stays readable and ASCII fallback is trivial.
/// </summary>
internal readonly record struct FrameGlyphs(
    char TopLeft, char TopRight, char BottomLeft, char BottomRight,
    char Horizontal, char Vertical, char Cross,
    char TopTee, char BottomTee, char LeftTee, char RightTee)
{
    public static FrameGlyphs Get(TableFrame frame) => frame switch
    {
        TableFrame.Rounded => new FrameGlyphs('╭', '╮', '╰', '╯', '─', '│', '┼', '┬', '┴', '├', '┤'),
        TableFrame.Heavy => new FrameGlyphs('┏', '┓', '┗', '┛', '━', '┃', '╋', '┳', '┻', '┣', '┫'),
        TableFrame.Double => new FrameGlyphs('╔', '╗', '╚', '╝', '═', '║', '╬', '╦', '╩', '╠', '╣'),
        TableFrame.Ascii => new FrameGlyphs('+', '+', '+', '+', '-', '|', '+', '+', '+', '+', '+'),
        _ => default,
    };

    public static FrameGlyphs AsciiSet { get; } = new('+', '+', '+', '+', '-', '|', '+', '+', '+', '+', '+');
}

/// <summary>
/// Computes frame-aware layout insets and glyph sets for a <see cref="TableStyle"/>.
/// Airy and None frames use no side borders (content starts at column 0 of the
/// table area); box frames inset content by one.
/// </summary>
internal static class TableStyleHelper
{
    /// <summary>True when the frame family draws vertical side borders.</summary>
    public static bool HasSideBorders(TableStyle style) =>
        style.Frame is TableFrame.Rounded or TableFrame.Heavy or TableFrame.Double or TableFrame.Ascii;

    /// <summary>True when any frame or row decoration is drawn at all.</summary>
    public static bool HasFrame(TableStyle style) =>
        HasSideBorders(style) || style.Frame == TableFrame.Airy || style.Cards;

    /// <summary>Resolves the glyph set for a frame, honoring the ASCII flag.</summary>
    public static FrameGlyphs GlyphsFor(TableStyle style, UiTheme theme)
    {
        if (style.Ascii || style.Frame == TableFrame.Ascii) return FrameGlyphs.AsciiSet;
        return style.Frame switch
        {
            TableFrame.Rounded => FrameGlyphs.Get(TableFrame.Rounded),
            TableFrame.Heavy => FrameGlyphs.Get(TableFrame.Heavy),
            TableFrame.Double => FrameGlyphs.Get(TableFrame.Double),
            _ => new FrameGlyphs(
                theme.Glyphs.TopLeft[0], theme.Glyphs.TopRight[0],
                theme.Glyphs.BottomLeft[0], theme.Glyphs.BottomRight[0],
                theme.Glyphs.Horizontal[0], theme.Glyphs.Vertical[0], '+', '+', '+', '+', '+'),
        };
    }

    /// <summary>
    /// Zebra background color: explicit override, else a theme-appropriate dim.
    /// </summary>
    public static UiColor ZebraBackground(TableStyle style, UiTheme theme)
    {
        if (style.ZebraColor is { } zebra) return zebra;
        return theme.IsLight
            ? UiColor.Rgb(236, 238, 242)  // very light gray for light themes
            : UiColor.Rgb(38, 42, 52);    // subtle dark gray for dark themes
    }
}