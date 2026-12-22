using System.Globalization;

namespace Consolette;

/// <summary>The look of a <see cref="DiffView"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record DiffStyle
{
    /// <summary>The old text on the left, the new one on the right. A narrow window shows one column.</summary>
    public bool SideBySide { get; init; }

    /// <summary>Changed lines have a background over the whole width.</summary>
    public bool Filled { get; init; }

    /// <summary>Old and new words stand in one line: the old ones struck out, the new ones behind them.</summary>
    public bool Words { get; init; }

    /// <summary>How many numbers stand in front of a line: 0, 1, or 2 for the old and the new one.</summary>
    public int Numbers { get; init; } = 1;

    /// <summary>The line between numbers and text, or null.</summary>
    public char? NumberLine { get; init; }

    /// <summary>A frame around the changes, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="DiffView"/>.</summary>
public static class DiffStyles
{
    /// <summary>One column with a number and a sign for every line. The default.</summary>
    public static DiffStyle Unified { get; } = new();

    /// <summary>Old and new beside each other when the window is wide enough.</summary>
    public static DiffStyle SideBySide { get; } = new() { SideBySide = true, NumberLine = '│' };

    /// <summary>A colored background for every changed line.</summary>
    public static DiffStyle Filled { get; } = new() { Filled = true };

    /// <summary>Only the signs + and -.</summary>
    public static DiffStyle Signs { get; } = new() { Numbers = 0 };

    /// <summary>The old and the new number of every line.</summary>
    public static DiffStyle Numbers { get; } = new() { Numbers = 2, NumberLine = '│' };

    /// <summary>Old and new words in one line, good for sentences.</summary>
    public static DiffStyle Words { get; } = new() { Words = true };

    /// <summary>A rounded frame that counts the changes.</summary>
    public static DiffStyle Pane { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>ASCII characters only.</summary>
    public static DiffStyle Ascii { get; } = new() { Numbers = 2, NumberLine = '|', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<DiffStyle> All { get; } = [Unified, SideBySide, Filled, Signs, Numbers, Words, Pane, Ascii];
}
