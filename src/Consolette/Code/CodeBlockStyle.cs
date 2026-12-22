namespace Consolette;

/// <summary>The look of a <see cref="CodeBlock"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record CodeStyle
{
    /// <summary>A frame around the code, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>A bar on the left side, or null.</summary>
    public char? Bar { get; init; }

    /// <summary>Lines above and below, or null.</summary>
    public char? Rules { get; init; }

    /// <summary>The code stands on the card color of the theme.</summary>
    public bool Filled { get; init; }

    /// <summary>A row above the code with the title and the language.</summary>
    public bool Header { get; init; }

    /// <summary>Three buttons above the code, like a window on the screen. Needs a frame.</summary>
    public bool Window { get; init; }

    /// <summary>Every line has its number. <see cref="CodeBlock.LineNumbers"/> changes it for one block.</summary>
    public bool Numbers { get; init; }

    /// <summary>The line between numbers and code, or null for two spaces.</summary>
    public char? NumberLine { get; init; } = '│';

    /// <summary>The sign in front of a marked line.</summary>
    public char Mark { get; init; } = '▌';

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="CodeBlock"/>.</summary>
public static class CodeStyles
{
    /// <summary>Only the colored code, easy to copy.</summary>
    public static CodeStyle Plain { get; } = new();

    /// <summary>A rounded frame with the title in it. The default.</summary>
    public static CodeStyle Pane { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>A number in front of every line.</summary>
    public static CodeStyle Numbered { get; } = new() { Numbers = true };

    /// <summary>A bar on the left.</summary>
    public static CodeStyle Bar { get; } = new() { Bar = '▌' };

    /// <summary>On the card color of the theme, with title and language above.</summary>
    public static CodeStyle Filled { get; } = new() { Filled = true, Header = true };

    /// <summary>Like an editor: filled, with title, language and numbers.</summary>
    public static CodeStyle Editor { get; } = new() { Filled = true, Header = true, Numbers = true, NumberLine = null };

    /// <summary>Like a window on the screen, with three colored buttons.</summary>
    public static CodeStyle Window { get; } = new() { Frame = PaneStyles.Rounded, Window = true };

    /// <summary>A line above and below, the title in the upper one.</summary>
    public static CodeStyle Lines { get; } = new() { Rules = '─' };

    /// <summary>ASCII characters only, with numbers.</summary>
    public static CodeStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Numbers = true, Mark = '>', NumberLine = '|', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<CodeStyle> All { get; } = [Plain, Pane, Numbered, Bar, Filled, Editor, Window, Lines, Ascii];
}
