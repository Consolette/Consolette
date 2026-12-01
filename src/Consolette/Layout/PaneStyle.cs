using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Layout;

/// <summary>
/// The look of a pane border: corner characters, line characters, and which
/// theme color roles are used. Create variants with <c>with</c> expressions,
/// e.g. <c>PaneStyles.Rounded with { TitleRole = PaneColorRole.Success }</c>.
/// Colors are resolved from the active theme when the pane is rendered, so
/// presets follow light and dark themes automatically.
/// </summary>
public sealed record PaneStyle
{
    /// <summary>Top-left corner character.</summary>
    public char TopLeft { get; init; } = '╭';

    /// <summary>Top-right corner character.</summary>
    public char TopRight { get; init; } = '╮';

    /// <summary>Bottom-left corner character.</summary>
    public char BottomLeft { get; init; } = '╰';

    /// <summary>Bottom-right corner character.</summary>
    public char BottomRight { get; init; } = '╯';

    /// <summary>Horizontal line character.</summary>
    public char Horizontal { get; init; } = '─';

    /// <summary>Vertical line character.</summary>
    public char Vertical { get; init; } = '│';

    /// <summary>When true, every character is ASCII (plus-shaped corners).</summary>
    public bool Ascii { get; init; }

    /// <summary>Theme color role of the border. Defaults to muted.</summary>
    public PaneColorRole BorderRole { get; init; } = PaneColorRole.Muted;

    /// <summary>Theme color role of the title. Defaults to accent.</summary>
    public PaneColorRole TitleRole { get; init; } = PaneColorRole.Accent;

    /// <summary>When true, the title is not bold.</summary>
    public bool TitleNotBold { get; init; }
}

/// <summary>Theme color roles a pane style can pick from.</summary>
public enum PaneColorRole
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
/// Built-in pane looks. All colors come from the active theme, so the presets
/// follow light and dark themes automatically.
/// </summary>
public static class PaneStyles
{
    /// <summary>Rounded corners, muted border, accent title. The default look.</summary>
    public static PaneStyle Rounded { get; } = new();

    /// <summary>Heavy corners and lines.</summary>
    public static PaneStyle Heavy { get; } = new()
    {
        TopLeft = '┏', TopRight = '┓', BottomLeft = '┗', BottomRight = '┛',
        Horizontal = '━', Vertical = '┃',
    };

    /// <summary>Double-line corners and lines.</summary>
    public static PaneStyle Double { get; } = new()
    {
        TopLeft = '╔', TopRight = '╗', BottomLeft = '╚', BottomRight = '╝',
        Horizontal = '═', Vertical = '║',
    };

    /// <summary>Pure ASCII: plus corners, dashes and pipes.</summary>
    public static PaneStyle Ascii { get; } = new()
    {
        TopLeft = '+', TopRight = '+', BottomLeft = '+', BottomRight = '+',
        Horizontal = '-', Vertical = '|', Ascii = true,
    };

    /// <summary>Rounded corners with an accent-colored border.</summary>
    public static PaneStyle AccentBorder { get; } = new() { BorderRole = PaneColorRole.Accent };

    /// <summary>Rounded corners with a muted title (quiet look).</summary>
    public static PaneStyle MutedTitle { get; } = new() { TitleRole = PaneColorRole.Muted, TitleNotBold = true };

    /// <summary>Heavy corners with an accent-colored border.</summary>
    public static PaneStyle HeavyAccent { get; } = new()
    {
        TopLeft = '┏', TopRight = '┓', BottomLeft = '┗', BottomRight = '┛',
        Horizontal = '━', Vertical = '┃',
        BorderRole = PaneColorRole.Accent,
    };

    /// <summary>Double corners, success-colored border and title.</summary>
    public static PaneStyle DoubleSuccess { get; } = new()
    {
        TopLeft = '╔', TopRight = '╗', BottomLeft = '╚', BottomRight = '╝',
        Horizontal = '═', Vertical = '║',
        BorderRole = PaneColorRole.Success, TitleRole = PaneColorRole.Success,
    };

    /// <summary>Rounded corners with a warning-colored title.</summary>
    public static PaneStyle WarmTitle { get; } = new() { TitleRole = PaneColorRole.Warning };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<PaneStyle> All { get; } =
    [
        Rounded, Heavy, Double, Ascii, AccentBorder, MutedTitle, HeavyAccent, DoubleSuccess, WarmTitle,
    ];
}

/// <summary>Fluent helpers for panes: presets and one-shot printing.</summary>
public static class PaneExtensions
{
    /// <summary>Applies a <see cref="PaneStyle"/> preset (border glyphs and theme colors).</summary>
    public static Pane Style(this Pane pane, PaneStyle style)
    {
        ArgumentNullException.ThrowIfNull(pane);
        ArgumentNullException.ThrowIfNull(style);
        return pane.WithStyle(style);
    }

    /// <summary>Prints the pane (border, title and a callback-rendered content) at the given position and returns the height used.</summary>
    public static int Print(this Pane pane, int width = 60, int height = 10, Action<ScreenBuffer, int, int, int, int>? renderContent = null)
    {
        ArgumentNullException.ThrowIfNull(pane);
        width = Math.Max(2, width);
        height = Math.Max(1, height);
        var buffer = ScreenBuffer.Create(width, height);
        pane.Render(buffer, 0, 0, width, height);
        if (renderContent is not null)
        {
            var area = pane.GetContentArea(0, 0, width, height);
            renderContent(buffer, area.ContentX, area.ContentY, area.ContentWidth, area.ContentHeight);
        }

        UI.PrintTreeRows(buffer, height);
        return height;
    }
}