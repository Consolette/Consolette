namespace Consolette;

/// <summary>How <see cref="Steps"/> are arranged.</summary>
public enum StepsShape
{
    /// <summary>Signs on a line, the names centered below.</summary>
    Line,

    /// <summary>Signs, names and lines in one row.</summary>
    Inline,

    /// <summary>A band with arrows between the steps.</summary>
    Arrows,

    /// <summary>A bar with one part for every step.</summary>
    Bar,

    /// <summary>One small dot for every step and the name of the current one.</summary>
    Dots,

    /// <summary>A frame around every step.</summary>
    Boxes,

    /// <summary>Always below each other.</summary>
    Vertical,
}

/// <summary>The look of <see cref="Steps"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record StepsStyle
{
    /// <summary>How the steps are arranged.</summary>
    public StepsShape Shape { get; init; }

    /// <summary>Numbers on a filled background instead of signs.</summary>
    public bool Numbers { get; init; }

    /// <summary>The sign of a step that is done.</summary>
    public string DoneSign { get; init; } = "✓";

    /// <summary>The sign of the step that runs now.</summary>
    public string CurrentSign { get; init; } = "●";

    /// <summary>The sign of a step that comes later.</summary>
    public string WaitingSign { get; init; } = "○";

    /// <summary>The sign of a step that went wrong.</summary>
    public string FailedSign { get; init; } = "✗";

    /// <summary>The sign of a step that was left out.</summary>
    public string SkippedSign { get; init; } = "–";

    /// <summary>The sign between two steps of a band.</summary>
    public char Arrow { get; init; } = '❯';

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for <see cref="Steps"/>.</summary>
public static class StepsStyles
{
    /// <summary>Signs on a line, the names below. The default.</summary>
    public static StepsStyle Line { get; } = new();

    /// <summary>A band with arrows, the current step is filled.</summary>
    public static StepsStyle Arrows { get; } = new() { Shape = StepsShape.Arrows };

    /// <summary>Filled numbers in one row.</summary>
    public static StepsStyle Numbers { get; } = new() { Shape = StepsShape.Inline, Numbers = true };

    /// <summary>Always below each other.</summary>
    public static StepsStyle Vertical { get; } = new() { Shape = StepsShape.Vertical };

    /// <summary>A bar with one part for every step.</summary>
    public static StepsStyle Bar { get; } = new() { Shape = StepsShape.Bar };

    /// <summary>Only dots and the name of the current step.</summary>
    public static StepsStyle Dots { get; } = new() { Shape = StepsShape.Dots };

    /// <summary>A frame around every step, joined by lines.</summary>
    public static StepsStyle Boxes { get; } = new() { Shape = StepsShape.Boxes };

    /// <summary>ASCII characters only.</summary>
    public static StepsStyle Ascii { get; } = new()
    {
        Shape = StepsShape.Inline,
        DoneSign = "[x]",
        CurrentSign = "[>]",
        WaitingSign = "[ ]",
        FailedSign = "[!]",
        SkippedSign = "[-]",
        Arrow = '>',
        Ascii = true,
    };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<StepsStyle> All { get; } = [Line, Arrows, Numbers, Vertical, Bar, Dots, Boxes, Ascii];
}
