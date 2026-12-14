namespace Consolette;

/// <summary>
/// The look of a switch. The two pictures should have the same width. Presets are in <see cref="ToggleStyles"/>.
/// </summary>
public sealed record ToggleStyle
{
    /// <summary>The picture of a switch that is on.</summary>
    public string On { get; init; } = "━━●";

    /// <summary>The picture of a switch that is off.</summary>
    public string Off { get; init; } = "●──";

    /// <summary>The picture of a group in <see cref="Toggles"/> with some switches on.</summary>
    public string Some { get; init; } = "─●─";

    /// <summary>The picture is a filled field.</summary>
    public bool Filled { get; init; }

    /// <summary>Both words stand beside each other, and the chosen one is a button.</summary>
    public bool Buttons { get; init; }

    /// <summary>Shows the word of the answer behind the switch.</summary>
    public bool Words { get; init; } = true;

    /// <summary>The color of a switch that is on.</summary>
    public Tone Tone { get; init; } = Tone.Success;

    /// <summary>The color of a switch that is off.</summary>
    public Tone OffTone { get; init; } = Tone.Muted;

    /// <summary>The look of the question. Null: the one of all questions.</summary>
    public PromptStyle? Question { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for switches.</summary>
public static class ToggleStyles
{
    /// <summary>A knob on a line. The default.</summary>
    public static ToggleStyle Line { get; } = new();

    /// <summary>A filled switch, like on a phone.</summary>
    public static ToggleStyle Pill { get; } = new() { On = "  ● ", Off = " ●  ", Some = " ●● ", Filled = true };

    /// <summary>A square with a check mark.</summary>
    public static ToggleStyle Check { get; } = new() { On = "[✓]", Off = "[ ]", Some = "[–]", Words = false, Tone = Tone.Accent };

    /// <summary>A small lamp.</summary>
    public static ToggleStyle Lamp { get; } = new() { On = "●", Off = "○", Some = "◐" };

    /// <summary>Two halves, the filled one shows the side.</summary>
    public static ToggleStyle Block { get; } = new() { On = "░░██", Off = "██░░", Some = "░██░", Tone = Tone.Accent };

    /// <summary>The two words beside each other, the chosen one is a button.</summary>
    public static ToggleStyle Buttons { get; } = new() { On = "✓", Off = "·", Some = "–", Buttons = true };

    /// <summary>The switch stands in a frame, the question in its line.</summary>
    public static ToggleStyle Boxed { get; } = new() { On = "══◉", Off = "◉══", Some = "═◉═", Question = PromptStyles.Boxed };

    /// <summary>ASCII characters only.</summary>
    public static ToggleStyle Ascii { get; } = new() { On = "[--O]", Off = "[O--]", Some = "[-O-]", Question = PromptStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ToggleStyle> All { get; } = [Line, Pill, Check, Lamp, Block, Buttons, Boxed, Ascii];
}
