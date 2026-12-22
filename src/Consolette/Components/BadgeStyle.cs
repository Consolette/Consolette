namespace Consolette;

/// <summary>The look of a <see cref="Badge"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record BadgeStyle
{
    /// <summary>Text on a filled background. The other settings are then not used.</summary>
    public bool Filled { get; init; }

    /// <summary>The text before the badge.</summary>
    public string Open { get; init; } = string.Empty;

    /// <summary>The text between the name and the value.</summary>
    public string Between { get; init; } = " ";

    /// <summary>The text after the badge.</summary>
    public string Close { get; init; } = string.Empty;

    /// <summary>Open and Close have the color of the value.</summary>
    public bool ColoredEdge { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Badge"/>.</summary>
public static class BadgeStyles
{
    /// <summary>Filled with the color of the value. The default.</summary>
    public static BadgeStyle Solid { get; } = new() { Filled = true };

    /// <summary>Between square brackets.</summary>
    public static BadgeStyle Bracket { get; } = new() { Open = "[", Between = ": ", Close = "]" };

    /// <summary>Between round brackets.</summary>
    public static BadgeStyle Round { get; } = new() { Open = "(", Close = ")", ColoredEdge = true };

    /// <summary>A dot in front.</summary>
    public static BadgeStyle Dot { get; } = new() { Open = "● ", Close = " ", ColoredEdge = true };

    /// <summary>A bar in front.</summary>
    public static BadgeStyle Bar { get; } = new() { Open = "▌", Close = " ", ColoredEdge = true };

    /// <summary>Between thin lines.</summary>
    public static BadgeStyle Outline { get; } = new() { Open = "│ ", Between = " │ ", Close = " │" };

    /// <summary>ASCII characters only.</summary>
    public static BadgeStyle Ascii { get; } = new() { Open = "<", Between = "=", Close = ">", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<BadgeStyle> All { get; } = [Solid, Bracket, Round, Dot, Bar, Outline, Ascii];
}
