using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Layout;

/// <summary>
/// The look of a tab bar: separators, selected-tab marks, and which theme
/// color roles are used. Colors are resolved from the active theme when the
/// tab bar is rendered, so presets follow light and dark themes automatically.
/// </summary>
public sealed record TabBarStyle
{
    /// <summary>Separator shown between tabs, or null for none.</summary>
    public string? Separator { get; init; } = " │ ";

    /// <summary>Prefix in front of the selected tab's name, or null for none.</summary>
    public string? SelectedPrefix { get; init; }

    /// <summary>Suffix behind the selected tab's name, or null for none.</summary>
    public string? SelectedSuffix { get; init; }

    /// <summary>When true, every character is ASCII.</summary>
    public bool Ascii { get; init; }

    /// <summary>Theme color role of unselected tabs. Defaults to muted.</summary>
    public TabColorRole TabRole { get; init; } = TabColorRole.Muted;

    /// <summary>Theme color role of the selected tab. Defaults to accent.</summary>
    public TabColorRole SelectedRole { get; init; } = TabColorRole.Accent;

    /// <summary>Theme color role of the bottom border. Defaults to muted.</summary>
    public TabColorRole BorderRole { get; init; } = TabColorRole.Muted;
}

/// <summary>Theme color roles a tab bar style can pick from.</summary>
public enum TabColorRole
{
    /// <summary>Muted text color.</summary>
    Muted,

    /// <summary>Accent color.</summary>
    Accent,

    /// <summary>Success color.</summary>
    Success,

    /// <summary>Warning color.</summary>
    Warning,

    /// <summary>Error color.</summary>
    Error,
}

/// <summary>
/// Built-in tab bar looks. All colors come from the active theme, so the
/// presets follow light and dark themes automatically.
/// </summary>
public static class TabBarStyles
{
    /// <summary>Plain tabs separated by a vertical bar, accent-selected. The default look.</summary>
    public static TabBarStyle Default { get; } = new();

    /// <summary>Tabs marked with &lt; &gt; around the selected name.</summary>
    public static TabBarStyle Marked { get; } = new() { SelectedPrefix = "< ", SelectedSuffix = " >" };

    /// <summary>Tabs marked with ► before the selected name.</summary>
    public static TabBarStyle Arrow { get; } = new() { SelectedPrefix = "► " };

    /// <summary>Brackets around every tab; accent on the selected one.</summary>
    public static TabBarStyle Brackets { get; } = new() { Separator = " " };

    /// <summary>Success-colored selected tab.</summary>
    public static TabBarStyle SuccessSelected { get; } = new() { SelectedRole = TabColorRole.Success };

    /// <summary>Accent bottom border under the tabs.</summary>
    public static TabBarStyle AccentBorder { get; } = new() { BorderRole = TabColorRole.Accent };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<TabBarStyle> All { get; } =
    [
        Default, Marked, Arrow, Brackets, SuccessSelected, AccentBorder,
    ];
}

/// <summary>Fluent helpers for tab bars: presets and one-shot printing.</summary>
public static class TabBarExtensions
{
    /// <summary>Applies a <see cref="TabBarStyle"/> preset (separators, marks, theme colors).</summary>
    public static TabBar Style(this TabBar tabBar, TabBarStyle style)
    {
        ArgumentNullException.ThrowIfNull(tabBar);
        ArgumentNullException.ThrowIfNull(style);
        return tabBar.WithStyle(style);
    }

    /// <summary>Renders the tab bar into an existing buffer at the given position (returns rows used).</summary>
    public static int Render(this TabBar tabBar, ScreenBuffer buffer, int x, int y, int width)
    {
        ArgumentNullException.ThrowIfNull(tabBar);
        ArgumentNullException.ThrowIfNull(buffer);
        tabBar.Render(buffer, x, y, width);
        return 2;
    }

    /// <summary>Prints the tab bar at the current position and returns the rows used (2).</summary>
    public static int Print(this TabBar tabBar, int width = 80)
    {
        ArgumentNullException.ThrowIfNull(tabBar);
        width = Math.Max(4, width);
        var buffer = ScreenBuffer.Create(width, 2);
        tabBar.Render(buffer, 0, 0, width);
        UI.PrintTreeRows(buffer, 2);
        return 2;
    }
}