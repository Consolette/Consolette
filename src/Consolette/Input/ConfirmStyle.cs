namespace Consolette;

/// <summary>How the two answers of a yes/no question are shown.</summary>
public enum ConfirmShape
{
    /// <summary>The letters behind the question: [Y/n].</summary>
    Letters,

    /// <summary>Two buttons.</summary>
    Buttons,

    /// <summary>A switch between the two answers.</summary>
    Toggle,

    /// <summary>Two round signs.</summary>
    Radio,

    /// <summary>Two rows below the question.</summary>
    Rows,
}

/// <summary>The look of a yes/no question. Presets are in <see cref="ConfirmStyles"/>.</summary>
public sealed record ConfirmStyle
{
    /// <summary>How the two answers are shown.</summary>
    public ConfirmShape Shape { get; init; }

    /// <summary>The color of the answer yes.</summary>
    public Tone YesTone { get; init; } = Tone.Accent;

    /// <summary>The color of the answer no.</summary>
    public Tone NoTone { get; init; } = Tone.Accent;

    /// <summary>
    /// For something that cannot be undone: yes is never marked at the start, also not with <c>Default(true)</c>, and keys that were pressed
    /// before the question was there do not count.
    /// </summary>
    public bool Careful { get; init; }

    /// <summary>The look of the question. Null: the one of all questions.</summary>
    public PromptStyle? Question { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for yes/no questions.</summary>
public static class ConfirmStyles
{
    /// <summary>The letters behind the question. The default.</summary>
    public static ConfirmStyle Simple { get; } = new();

    /// <summary>Two buttons.</summary>
    public static ConfirmStyle Buttons { get; } = new() { Shape = ConfirmShape.Buttons };

    /// <summary>A switch.</summary>
    public static ConfirmStyle Toggle { get; } = new() { Shape = ConfirmShape.Toggle, YesTone = Tone.Success };

    /// <summary>Two round signs.</summary>
    public static ConfirmStyle Radio { get; } = new() { Shape = ConfirmShape.Radio };

    /// <summary>Two rows, for long answers.</summary>
    public static ConfirmStyle Rows { get; } = new() { Shape = ConfirmShape.Rows };

    /// <summary>Two buttons in a frame.</summary>
    public static ConfirmStyle Boxed { get; } = new() { Shape = ConfirmShape.Buttons, Question = PromptStyles.Boxed };

    /// <summary>For something that cannot be undone: a frame, a red yes, and no is marked at the start.</summary>
    public static ConfirmStyle Danger { get; } = new()
    {
        Shape = ConfirmShape.Buttons,
        YesTone = Tone.Error,
        NoTone = Tone.Default,
        Careful = true,
        Question = PromptStyles.Boxed with { Tone = Tone.Error, Frame = PaneStyles.Heavy },
    };

    /// <summary>ASCII characters only.</summary>
    public static ConfirmStyle Ascii { get; } = new() { Question = PromptStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ConfirmStyle> All { get; } = [Simple, Buttons, Toggle, Radio, Rows, Boxed, Danger, Ascii];
}
