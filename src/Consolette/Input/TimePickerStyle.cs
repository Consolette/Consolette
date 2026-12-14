namespace Consolette;

/// <summary>How the time of a <see cref="TimePicker"/> is shown.</summary>
public enum TimePickerShape
{
    /// <summary>Hours and minutes in one line.</summary>
    Line,

    /// <summary>Every part stands in a box of its own.</summary>
    Boxes,

    /// <summary>The times before and after stand above and below, like on a wheel.</summary>
    Wheel,

    /// <summary>Large digits.</summary>
    Big,

    /// <summary>A round clock with two hands.</summary>
    Dial,

    /// <summary>The whole day as a line from 0 to 24.</summary>
    Day,
}

/// <summary>The look of a question for a time. Presets are in <see cref="TimePickerStyles"/>.</summary>
public sealed record TimePickerStyle
{
    /// <summary>How the time is shown.</summary>
    public TimePickerShape Shape { get; init; }

    /// <summary>The color of the part that the keys change.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>The look of the question. Null: the one of all questions.</summary>
    public PromptStyle? Question { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for the questions for a time.</summary>
public static class TimePickerStyles
{
    /// <summary>Hours and minutes in one line. The default.</summary>
    public static TimePickerStyle Simple { get; } = new();

    /// <summary>Every part stands in a box of its own.</summary>
    public static TimePickerStyle Boxes { get; } = new() { Shape = TimePickerShape.Boxes };

    /// <summary>The times before and after stand above and below, like on a wheel.</summary>
    public static TimePickerStyle Wheel { get; } = new() { Shape = TimePickerShape.Wheel };

    /// <summary>Large digits, like on an alarm clock.</summary>
    public static TimePickerStyle Big { get; } = new() { Shape = TimePickerShape.Big };

    /// <summary>A round clock with two hands.</summary>
    public static TimePickerStyle Dial { get; } = new() { Shape = TimePickerShape.Dial };

    /// <summary>The whole day as a line, light in the middle and dark at night.</summary>
    public static TimePickerStyle Day { get; } = new() { Shape = TimePickerShape.Day };

    /// <summary>The wheel stands in a frame, the question in its line.</summary>
    public static TimePickerStyle Boxed { get; } = new() { Shape = TimePickerShape.Wheel, Tone = Tone.Info, Question = PromptStyles.Boxed };

    /// <summary>ASCII characters only.</summary>
    public static TimePickerStyle Ascii { get; } = new() { Question = PromptStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<TimePickerStyle> All { get; } = [Simple, Boxes, Wheel, Big, Dial, Day, Boxed, Ascii];
}
