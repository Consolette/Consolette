namespace Consolette.Showcase;

/// <summary>
/// The theme that the user has chosen with t, or with the arrows in the menu. It is the same on all pages.
/// </summary>
internal static class Look
{
    private static int Index => Math.Max(0, ThemeNames.All.ToList().FindIndex(t => ReferenceEquals(t.Theme, UI.Theme)));

    public static string Name => ThemeNames.All[Index].Name;

    public static void Next(int step) => UI.Theme = ThemeNames.All[(Index + step + ThemeNames.All.Count) % ThemeNames.All.Count].Theme;
}
