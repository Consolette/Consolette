using System.Text;

namespace Consolette.Tests;

/// <summary>
/// What a window says in <see cref="UI.Plain"/>, written down like a talk: <c>[Down]</c> is a key and <c>["Le"]</c> are letters that somebody types, and
/// below it stands everything that is said after it. At the end the window is closed, and nothing more may be said.
/// </summary>
internal static class Heard
{
    public static void Is(string talk, UiComponent part, Action<ScreenKeys>? own = null, int width = 80, int height = 400) => Is(talk, () => part, own, width, height);

    public static void Is(string talk, Func<UiComponent> parts, Action<ScreenKeys>? own = null, int width = 80, int height = 400)
    {
        string[] rows = talk.ReplaceLineEndings("\n").Trim('\n').Split('\n');
        string said = After([.. rows.Where(IsKey).Select(row => row[1..^1])], parts, own, width, height);
        int same = rows.Zip(said.Split('\n')).TakeWhile(both => both.First == both.Second).Count();
        Assert.True(said == string.Join('\n', rows), $"Row {same + 1} is another one. All that was said:\n{said}\n");
    }

    /// <summary>The whole talk, for the keys that are pressed one after the other.</summary>
    public static string After(string[] pressed, Func<UiComponent> parts, Action<ScreenKeys>? own = null, int width = 80, int height = 400)
    {
        var talk = new StringBuilder();
        int heard = 0;
        ScreenKeys? window = null;
        Recording all = UI.Test(() => UI.FullScreen(parts, keys =>
        {
            window = keys;
            own?.Invoke(keys);
        }), keys =>
        {
            keys.Look(Listen);
            foreach (string key in pressed)
            {
                keys.Look(_ => talk.Append('[').Append(key).Append("]\n"));
                if (key.StartsWith('"')) keys.Type(key.Trim('"'));
                else if (KeyText.Read(key) is { } one) keys.Press(one.Key, with: one.Modifiers);
                else throw new ArgumentException($"There is no key \"{key}\".");
                keys.Look(Listen);
            }

            keys.Look(_ => window!.Close()).Press(ConsoleKey.F12);
        }, width, height);
        Assert.Equal(string.Empty, all.Text[heard..].Trim('\n'));
        return talk.ToString().Trim('\n');

        void Listen(Recording now)
        {
            string said = now.Text[Math.Min(heard, now.Text.Length)..].Trim('\n');
            heard = now.Text.Length;
            if (said.Length > 0) talk.Append(said).Append('\n');
        }
    }

    private static bool IsKey(string row) => row.StartsWith('[') && row.EndsWith(']') && (row[1] == '"' || KeyText.Read(row[1..^1]) is not null);
}
