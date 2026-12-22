namespace Consolette;

/// <summary>The look of a <see cref="KeyHelp"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record KeyHelpStyle
{
    /// <summary>The text before a key.</summary>
    public string Open { get; init; } = string.Empty;

    /// <summary>The text behind a key.</summary>
    public string Close { get; init; } = string.Empty;

    /// <summary>The text between a key and what it does.</summary>
    public string AfterKey { get; init; } = " ";

    /// <summary>The text between two keys.</summary>
    public string Between { get; init; } = "   ";

    /// <summary>Keys on a filled background, like on a keyboard.</summary>
    public bool KeyFilled { get; init; }

    /// <summary>A filled band over the whole width.</summary>
    public bool Band { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="KeyHelp"/>.</summary>
public static class KeyHelpStyles
{
    /// <summary>Colored keys and quiet texts. The default.</summary>
    public static KeyHelpStyle Plain { get; } = new();

    /// <summary>Dots between the keys.</summary>
    public static KeyHelpStyle Dots { get; } = new() { Between = "  ·  " };

    /// <summary>Lines between the keys.</summary>
    public static KeyHelpStyle Lines { get; } = new() { Between = "  │  " };

    /// <summary>Filled keys, like on a keyboard.</summary>
    public static KeyHelpStyle Caps { get; } = new() { KeyFilled = true };

    /// <summary>Keys between square brackets.</summary>
    public static KeyHelpStyle Brackets { get; } = new() { Open = "[", Close = "]", Between = "  " };

    /// <summary>A filled band over the whole width, for the last row of a screen.</summary>
    public static KeyHelpStyle Band { get; } = new() { Band = true };

    /// <summary>ASCII characters only.</summary>
    public static KeyHelpStyle Ascii { get; } = new() { Open = "<", Close = ">", Between = " | ", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<KeyHelpStyle> All { get; } = [Plain, Dots, Lines, Caps, Brackets, Band, Ascii];
}
