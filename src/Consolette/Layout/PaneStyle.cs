namespace Consolette;

/// <summary>
/// The look of a frame: its characters, which sides it has and how it is colored. Create variants with <c>with</c>,
/// e.g. <c>PaneStyles.Rounded with { BorderTone = Tone.Success }</c>, or draw your own with <see cref="From"/>. Colors come from the active theme when the
/// pane is drawn, so presets follow light and dark themes.
/// </summary>
public sealed partial record PaneStyle
{
    /// <summary>Top-left corner character.</summary>
    public char TopLeft { get; init; } = '╭';

    /// <summary>Top-right corner character.</summary>
    public char TopRight { get; init; } = '╮';

    /// <summary>Bottom-left corner character.</summary>
    public char BottomLeft { get; init; } = '╰';

    /// <summary>Bottom-right corner character.</summary>
    public char BottomRight { get; init; } = '╯';

    /// <summary>The line at the top, and at the bottom when <see cref="Bottom"/> is not set.</summary>
    public char Horizontal { get; init; } = '─';

    /// <summary>The line on the left, and on the right when <see cref="Right"/> is not set.</summary>
    public char Vertical { get; init; } = '│';

    /// <summary>Another line at the bottom, or null.</summary>
    public char? Bottom { get; init; }

    /// <summary>Another line on the right, or null.</summary>
    public char? Right { get; init; }

    /// <summary>Which sides are drawn.</summary>
    public PaneSides Sides { get; init; } = PaneSides.All;

    /// <summary>When true, every character is ASCII (plus-shaped corners).</summary>
    public bool Ascii { get; init; }

    /// <summary>The color of the frame. Null: the line color of the theme.</summary>
    public Tone? BorderTone { get; init; }

    /// <summary>The frame flows through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>The color of the title.</summary>
    public Tone TitleTone { get; init; } = Tone.Accent;

    /// <summary>When true, the title is not bold.</summary>
    public bool TitleNotBold { get; init; }

    /// <summary>Where the title stands.</summary>
    public TextAlignment TitleAlignment { get; init; } = TextAlignment.Left;

    /// <summary>The title is a filled row over the whole width.</summary>
    public bool TitleBand { get; init; }

    /// <summary>The inside has the card color of the theme.</summary>
    public bool Filled { get; init; }

    /// <summary>A shadow on the right and below.</summary>
    public bool Shadow { get; init; }
}

/// <summary>The sides of a frame.</summary>
[Flags]
public enum PaneSides
{
    /// <summary>No line at all.</summary>
    None = 0,

    /// <summary>The line above.</summary>
    Top = 1,

    /// <summary>The line on the right.</summary>
    Right = 2,

    /// <summary>The line below.</summary>
    Bottom = 4,

    /// <summary>The line on the left.</summary>
    Left = 8,

    /// <summary>A whole frame.</summary>
    All = Top | Right | Bottom | Left,
}

/// <summary>Built-in frames. All colors come from the active theme.</summary>
public static class PaneStyles
{
    /// <summary>Rounded corners, quiet lines, accent title. The default look.</summary>
    public static PaneStyle Rounded { get; } = new();

    /// <summary>Square corners.</summary>
    public static PaneStyle Square { get; } = new() { TopLeft = '┌', TopRight = '┐', BottomLeft = '└', BottomRight = '┘' };

    /// <summary>Heavy corners and lines.</summary>
    public static PaneStyle Heavy { get; } = new()
    {
        TopLeft = '┏',
        TopRight = '┓',
        BottomLeft = '┗',
        BottomRight = '┛',
        Horizontal = '━',
        Vertical = '┃',
    };

    /// <summary>Double-line corners and lines.</summary>
    public static PaneStyle Double { get; } = new()
    {
        TopLeft = '╔',
        TopRight = '╗',
        BottomLeft = '╚',
        BottomRight = '╝',
        Horizontal = '═',
        Vertical = '║',
    };

    /// <summary>Rounded corners in the accent color.</summary>
    public static PaneStyle Accent { get; } = new() { BorderTone = Tone.Accent };

    /// <summary>The frame flows through the gradient of the theme.</summary>
    public static PaneStyle Gradient { get; } = new() { Gradient = true };

    /// <summary>A heavy frame with the gradient of the theme.</summary>
    public static PaneStyle GradientHeavy { get; } = Heavy with { Gradient = true };

    /// <summary>No lines, only the card color behind the content.</summary>
    public static PaneStyle Card { get; } = new() { Sides = PaneSides.None, Filled = true };

    /// <summary>The card color with a thick accent bar on the left.</summary>
    public static PaneStyle CardBar { get; } = new() { Sides = PaneSides.Left, Vertical = '▌', Filled = true, BorderTone = Tone.Accent };

    /// <summary>A filled title over the whole width, thin lines below.</summary>
    public static PaneStyle Band { get; } = Square with { TitleBand = true, Sides = PaneSides.All };

    /// <summary>Rounded corners with a shadow.</summary>
    public static PaneStyle Shadow { get; } = new() { Shadow = true };

    /// <summary>A frame of solid half blocks.</summary>
    public static PaneStyle Block { get; } = new()
    {
        TopLeft = '▛',
        TopRight = '▜',
        BottomLeft = '▙',
        BottomRight = '▟',
        Horizontal = '▀',
        Bottom = '▄',
        Vertical = '▌',
        Right = '▐',
        BorderTone = Tone.Accent,
    };

    /// <summary>Half blocks that lie close around the content, like a key of a keyboard.</summary>
    public static PaneStyle Slim { get; } = new()
    {
        TopLeft = '▗',
        TopRight = '▖',
        BottomLeft = '▝',
        BottomRight = '▘',
        Horizontal = '▄',
        Bottom = '▀',
        Vertical = '▐',
        Right = '▌',
    };

    /// <summary>Dashed lines.</summary>
    public static PaneStyle Dashed { get; } = new() { Horizontal = '╌', Vertical = '╎' };

    /// <summary>Dotted lines.</summary>
    public static PaneStyle Dotted { get; } = new() { Horizontal = '┈', Vertical = '┊' };

    /// <summary>One thick line on the left.</summary>
    public static PaneStyle LeftBar { get; } = new() { Sides = PaneSides.Left, Vertical = '┃', BorderTone = Tone.Accent };

    /// <summary>Lines above and below only.</summary>
    public static PaneStyle Lines { get; } = new() { Sides = PaneSides.Top | PaneSides.Bottom, TopLeft = '─', TopRight = '─', BottomLeft = '─', BottomRight = '─' };

    /// <summary>Only the four corners, like the finder of a camera.</summary>
    public static PaneStyle Corners { get; } = Square with { Horizontal = ' ', Vertical = ' ', BorderTone = Tone.Accent };

    /// <summary>Everything in quiet colors.</summary>
    public static PaneStyle Quiet { get; } = new() { TitleTone = Tone.Muted, TitleNotBold = true };

    /// <summary>Pure ASCII: plus corners, dashes and pipes.</summary>
    public static PaneStyle Ascii { get; } = new()
    {
        TopLeft = '+',
        TopRight = '+',
        BottomLeft = '+',
        BottomRight = '+',
        Horizontal = '-',
        Vertical = '|',
        Ascii = true,
    };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<PaneStyle> All { get; } =
    [
        Rounded, Square, Heavy, Double, Accent, Gradient, GradientHeavy, Card, CardBar, Band, Shadow, Block, Slim, Dashed, Dotted,
        LeftBar, Lines, Corners, Quiet, Ascii,
    ];
}
