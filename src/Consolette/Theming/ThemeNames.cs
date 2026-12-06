namespace Consolette;

/// <summary>The names of the built-in themes, for lists.</summary>
public static class ThemeNames
{
    /// <summary>Names for every built-in theme, in <see cref="UiThemes.All"/> order.</summary>
    public static IReadOnlyList<(string Name, UiTheme Theme)> All { get; } = [.. UiThemes.All.Select(theme => (theme.Name, theme))];

    /// <summary>The theme name, or "Custom" for user-defined themes.</summary>
    public static string NameOf(UiTheme theme) => theme?.Name ?? "Custom";
}
