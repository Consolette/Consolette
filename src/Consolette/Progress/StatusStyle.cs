namespace Consolette;

/// <summary>The look of a <see cref="StatusIndicator"/>: its signs and what is colored.</summary>
public sealed record StatusStyle
{
    /// <summary>The sign for a hint.</summary>
    public string Info { get; init; } = "●";

    /// <summary>The sign for something that went well.</summary>
    public string Success { get; init; } = "●";

    /// <summary>The sign for something that needs attention.</summary>
    public string Warning { get; init; } = "●";

    /// <summary>The sign for something that went wrong.</summary>
    public string Error { get; init; } = "●";

    /// <summary>The sign stands on a filled background.</summary>
    public bool Filled { get; init; }

    /// <summary>The message has the color of the sign.</summary>
    public bool ColorMessage { get; init; }

    /// <summary>Bold sign and message.</summary>
    public bool Bold { get; init; }

    /// <summary>The sign stands in front of every row of a long message.</summary>
    public bool Bar { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Built-in looks for a <see cref="StatusIndicator"/>.</summary>
public static class StatusStyles
{
    /// <summary>The default: a colored dot.</summary>
    public static StatusStyle Dots { get; } = new();

    /// <summary>Check mark, cross, warning sign and "i".</summary>
    public static StatusStyle Marks { get; } = new() { Info = "ℹ", Success = "✔", Warning = "⚠", Error = "✖" };

    /// <summary>A word on a filled background.</summary>
    public static StatusStyle Pills { get; } = new() { Info = " INFO ", Success = "  OK  ", Warning = " WARN ", Error = " FAIL ", Filled = true };

    /// <summary>A check mark or cross on a small filled square.</summary>
    public static StatusStyle Tiles { get; } = new() { Info = " i ", Success = " ✓ ", Warning = " ! ", Error = " ✗ ", Filled = true };

    /// <summary>A colored bar in front of the whole message.</summary>
    public static StatusStyle Bar { get; } = new() { Info = "▌", Success = "▌", Warning = "▌", Error = "▌", Bar = true };

    /// <summary>Simple letters.</summary>
    public static StatusStyle Letters { get; } = new() { Info = "i", Success = "✓", Warning = "!", Error = "✗" };

    /// <summary>Geometric signs: every level has its own form.</summary>
    public static StatusStyle Shapes { get; } = new() { Info = "◆", Success = "●", Warning = "▲", Error = "■" };

    /// <summary>Hollow signs, light and quiet.</summary>
    public static StatusStyle Hollow { get; } = new() { Info = "◇", Success = "○", Warning = "△", Error = "□" };

    /// <summary>The whole message is bold and colored.</summary>
    public static StatusStyle Loud { get; } = new() { Info = "»", Success = "»", Warning = "»", Error = "»", ColorMessage = true, Bold = true };

    /// <summary>ASCII characters only, like the start of a Linux computer.</summary>
    public static StatusStyle Ascii { get; } = new() { Info = "[info]", Success = "[ ok ]", Warning = "[warn]", Error = "[fail]", Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<StatusStyle> All { get; } =
        [Dots, Marks, Pills, Tiles, Bar, Letters, Shapes, Hollow, Loud, Ascii];
}
