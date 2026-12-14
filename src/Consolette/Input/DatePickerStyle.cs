namespace Consolette;

/// <summary>How the days of a <see cref="DatePicker"/> are shown.</summary>
public enum DatePickerShape
{
    /// <summary>A calendar below the question.</summary>
    Month,

    /// <summary>Only the week of the chosen day, in one line.</summary>
    Week,

    /// <summary>Only the chosen day, between two arrows.</summary>
    Line,
}

/// <summary>The look of a question for a day. Presets are in <see cref="DatePickerStyles"/>.</summary>
public sealed record DatePickerStyle
{
    /// <summary>How the days are shown.</summary>
    public DatePickerShape Shape { get; init; }

    /// <summary>The look of the calendar.</summary>
    public CalendarStyle Calendar { get; init; } = CalendarStyles.Simple;

    /// <summary>The months that stand side by side when the window is wide enough.</summary>
    public int Months { get; init; } = 1;

    /// <summary>The color of the chosen day.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>The look of the question. Null: the one of all questions.</summary>
    public PromptStyle? Question { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for the questions for a day.</summary>
public static class DatePickerStyles
{
    /// <summary>A calendar without lines. The default.</summary>
    public static DatePickerStyle Simple { get; } = new();

    /// <summary>The calendar stands in a frame, the question in its line.</summary>
    public static DatePickerStyle Boxed { get; } = new() { Question = PromptStyles.Boxed };

    /// <summary>Lines between all days, like a calendar on the wall.</summary>
    public static DatePickerStyle Lined { get; } = new() { Calendar = CalendarStyles.Lined };

    /// <summary>The month is a filled row in a thick frame.</summary>
    public static DatePickerStyle Heavy { get; } = new() { Calendar = CalendarStyles.Heavy with { Today = "▐▌", TodayFilled = true, Mark = " •", MarkFilled = false } };

    /// <summary>The numbers of the weeks stand on the left side.</summary>
    public static DatePickerStyle Weeks { get; } = new() { Calendar = CalendarStyles.Weeks };

    /// <summary>Two months side by side, good for a trip.</summary>
    public static DatePickerStyle Twin { get; } = new() { Calendar = CalendarStyles.Boxed, Months = 2 };

    /// <summary>Only one week, in one line.</summary>
    public static DatePickerStyle Week { get; } = new() { Shape = DatePickerShape.Week };

    /// <summary>Only the chosen day, for a small form.</summary>
    public static DatePickerStyle Line { get; } = new() { Shape = DatePickerShape.Line };

    /// <summary>ASCII characters only.</summary>
    public static DatePickerStyle Ascii { get; } = new() { Calendar = CalendarStyles.Ascii with { Frame = null, HeaderLine = false }, Question = PromptStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<DatePickerStyle> All { get; } = [Simple, Boxed, Lined, Heavy, Weeks, Twin, Week, Line, Ascii];
}
