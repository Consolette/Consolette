namespace Consolette.Theming;

/// <summary>
/// Canonical names for the built-in themes (UiTheme itself has no Name).
/// The order matches <see cref="UiThemes.All"/>.
/// </summary>
public static class ThemeNames
{
    /// <summary>Names for every built-in theme, in <see cref="UiThemes.All"/> order.</summary>
    public static IReadOnlyList<(string Name, UiTheme Theme)> All { get; } =
    [
        ("Aurora", UiThemes.Aurora),
        ("Ember", UiThemes.Ember),
        ("Lagoon", UiThemes.Lagoon),
        ("Classic", UiThemes.Classic),
        ("Meadow", UiThemes.Meadow),
        ("Paper", UiThemes.Paper),
        ("Mono", UiThemes.Mono),
        ("Phosphor", UiThemes.Phosphor),
        ("Dune", UiThemes.Dune),
        ("Contrast", UiThemes.Contrast),
    ];

    /// <summary>The theme name, or "Custom" for user-defined themes.</summary>
    public static string NameOf(UiTheme theme)
    {
        foreach (var (name, t) in All)
            if (ReferenceEquals(t, theme)) return name;
        return "Custom";
    }
}
