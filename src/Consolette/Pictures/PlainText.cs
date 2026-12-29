using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The colors of the output for which a component is drawn now. It is active for an output without colors: pixels that are only different in
/// their color would all look the same there.
/// </summary>
internal static class PlainText
{
    [ThreadStatic] private static ColorMode? _colors;
    [ThreadStatic] private static bool _asked;

    public static bool IsActive => _colors == ColorMode.None;

    /// <summary>The colors that the output can show. A photo with only a few of them needs another way to draw it.</summary>
    public static ColorMode Colors => _colors ?? ColorMode.TrueColor;

    /// <summary>
    /// The same, while somebody types: a quiet example or suggestion looks like typed text there. The text of a picture, <c>ToText()</c>, has no cursor, so
    /// nobody takes it for typed.
    /// </summary>
    public static bool HidesQuiet => IsActive && _asked;

    public static T Draw<T>(ColorMode colors, Func<T> draw, bool asked = false)
    {
        (ColorMode?, bool) before = (_colors, _asked);
        (_colors, _asked) = (colors, asked);
        try
        {
            return draw();
        }
        finally
        {
            (_colors, _asked) = before;
        }
    }

    /// <summary>With or without colors.</summary>
    public static T Draw<T>(bool plain, Func<T> draw, bool asked = false) => Draw(plain ? ColorMode.None : ColorMode.TrueColor, draw, asked);

    public static void Draw(ColorMode colors, Action draw) => Draw(colors, () =>
    {
        draw();
        return true;
    });
}
