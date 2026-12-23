using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// True while a component is drawn for an output without colors. Pixels that are only different in their color
/// would all look the same there.
/// </summary>
internal static class PlainText
{
    [ThreadStatic] private static bool _active, _asked;

    public static bool IsActive => _active;

    /// <summary>
    /// The same, while somebody types: a quiet example or suggestion looks like typed text there. The text of a picture, <c>ToText()</c>, has no cursor, so
    /// nobody takes it for typed.
    /// </summary>
    public static bool HidesQuiet => _active && _asked;

    public static T Draw<T>(bool plain, Func<T> draw, bool asked = false)
    {
        (bool, bool) before = (_active, _asked);
        (_active, _asked) = (plain, asked);
        try
        {
            return draw();
        }
        finally
        {
            (_active, _asked) = before;
        }
    }

    public static void Draw(bool plain, Action draw) => Draw(plain, () =>
    {
        draw();
        return true;
    });
}
