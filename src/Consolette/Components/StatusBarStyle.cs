namespace Consolette;

/// <summary>How the facts of a <see cref="StatusBar"/> look.</summary>
public enum StatusBarShape
{
    /// <summary>Text. A fact with a tone has its color.</summary>
    Text,

    /// <summary>A fact with a tone is a filled block.</summary>
    Blocks,

    /// <summary>Every fact is a small label of its own.</summary>
    Pills,

    /// <summary>A filled block that ends in an arrow.</summary>
    Arrows,
}

/// <summary>The look of a <see cref="StatusBar"/>. Make your own with <c>StatusBarStyles.Lines with { Line = '═' }</c>.</summary>
public sealed record StatusBarStyle
{
    /// <summary>How the facts look.</summary>
    public StatusBarShape Shape { get; init; }

    /// <summary>What stands between two facts.</summary>
    public string Between { get; init; } = " │ ";

    /// <summary>What stands before the text of a fact that is not filled.</summary>
    public string Before { get; init; } = string.Empty;

    /// <summary>What stands behind the text of a fact that is not filled.</summary>
    public string After { get; init; } = string.Empty;

    /// <summary>A character that fills the space between the two sides, or 0 for none.</summary>
    public char Line { get; init; }

    /// <summary>The line flows through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>The whole line has the quiet color of the theme behind it.</summary>
    public bool Band { get; init; }

    /// <summary>Facts without a tone are muted.</summary>
    public bool Quiet { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="StatusBar"/>.</summary>
public static class StatusBarStyles
{
    /// <summary>A filled band, and a block for what is important. The default.</summary>
    public static StatusBarStyle Band { get; } = new() { Shape = StatusBarShape.Blocks, Band = true, Between = "│", Before = " ", After = " " };

    /// <summary>Every fact is a small label.</summary>
    public static StatusBarStyle Pills { get; } = new() { Shape = StatusBarShape.Pills, Between = " " };

    /// <summary>Blocks that point to the middle.</summary>
    public static StatusBarStyle Arrows { get; } = new() { Shape = StatusBarShape.Arrows, Band = true, Between = "·", Before = " ", After = " " };

    /// <summary>The facts stand in a thin line.</summary>
    public static StatusBarStyle Lines { get; } = new() { Line = '─', Between = "──", Before = " ", After = " " };

    /// <summary>The facts stand in a line that flows through the gradient of the theme.</summary>
    public static StatusBarStyle Gradient { get; } = new() { Line = '━', Gradient = true, Between = "·", Before = " ", After = " " };

    /// <summary>Only quiet text with dots.</summary>
    public static StatusBarStyle Quiet { get; } = new() { Between = " · ", Quiet = true };

    /// <summary>ASCII characters only.</summary>
    public static StatusBarStyle Ascii { get; } = new() { Between = "|", Before = " ", After = " ", Line = '-', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<StatusBarStyle> All { get; } = [Band, Pills, Arrows, Lines, Gradient, Quiet, Ascii];
}
