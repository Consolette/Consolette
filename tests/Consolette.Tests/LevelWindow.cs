using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A tree, JSON or an object in a window, for the tests of its keys.</summary>
internal static class LevelWindow
{
    public static void Test(Func<UiComponent> draw, Action<UiKeys> keys, int width = 60, int height = 12) => UI.Test(() => { UI.FullScreen(draw, _ => { }); }, keys, width, height);

    /// <summary>The whole picture without the line of the keys.</summary>
    public static Action<Recording> Is(string expected) => window =>
        Assert.Equal(expected.ReplaceLineEndings("\n"), string.Join('\n', window.Text.Split('\n')[..^1].Select(row => row.TrimEnd())).TrimEnd('\n'));

    /// <summary>The line of the keys.</summary>
    public static string Names(Recording window) => window.Text.Split('\n')[^1].Trim();

    /// <summary>The text that stands out, because the user is there.</summary>
    public static string Chosen(Recording window)
    {
        var buffer = ScreenBuffer.Create(window.Width, window.Height);
        window.RenderComponent(buffer, 0, 0, window.Width, window.Height);
        var text = new System.Text.StringBuilder();
        for (int y = 0; y < window.Height; y++)
        {
            for (int x = 0; x < window.Width; x++)
            {
                Cell cell = buffer.ReadCell(x, y);
                if (cell.Style.Background == UI.Theme.Selection) text.Append(cell.Text);
            }
        }

        return text.ToString().Trim();
    }

    public static ConsoleKeyInfo Key(ConsoleKey key, char sign = '\0') => new(sign, key, false, false, false);
}
