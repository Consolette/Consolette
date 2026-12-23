using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// True while a component is drawn for an output without colors. Pixels that are only different in their color
/// would all look the same there.
/// </summary>
internal static class PlainText
{
    [ThreadStatic] private static bool _active;

    public static bool IsActive => _active;

    public static T Draw<T>(bool plain, Func<T> draw)
    {
        bool before = _active;
        _active = plain;
        try
        {
            return draw();
        }
        finally
        {
            _active = before;
        }
    }

    public static void Draw(bool plain, Action draw) => Draw(plain, () =>
    {
        draw();
        return true;
    });
}
