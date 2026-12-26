using System.Numerics;

namespace Consolette;

// Questions that are answered with the arrows. "new DatePicker(...)", "new Slider(...)" and the others have more settings.
public static partial class UI
{
    /// <summary>Asks for a day with a calendar: <c>DateOnly day = UI.PickDate("Delivery");</c>. The cursor starts at today or at <paramref name="start"/>.</summary>
    public static DateOnly PickDate(StyledLine question, DateOnly? start = null, DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default) =>
        Day(new DatePicker(question), start, from, to).Ask(cancellationToken);

    /// <summary>Asks for a day without blocking the thread.</summary>
    public static Task<DateOnly> PickDateAsync(StyledLine question, DateOnly? start = null, DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default) =>
        Day(new DatePicker(question), start, from, to).AskAsync(cancellationToken);

    /// <summary>Asks for the first and the last day of something: <c>(DateOnly from, DateOnly to) = UI.PickDates("Trip");</c>.</summary>
    public static DateSpan PickDates(StyledLine question, DateOnly? start = null, DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default) =>
        Day(new DateSpanPicker(question), start, from, to).Ask(cancellationToken);

    /// <summary>Asks for the first and the last day without blocking the thread.</summary>
    public static Task<DateSpan> PickDatesAsync(StyledLine question, DateOnly? start = null, DateOnly? from = null, DateOnly? to = null, CancellationToken cancellationToken = default) =>
        Day(new DateSpanPicker(question), start, from, to).AskAsync(cancellationToken);

    /// <summary>Asks for a time: <c>TimeOnly at = UI.PickTime("Start", stepMinutes: 15);</c>. It starts at the time of now or at <paramref name="start"/>.</summary>
    public static TimeOnly PickTime(StyledLine question, TimeOnly? start = null, int stepMinutes = 1, CancellationToken cancellationToken = default) =>
        Clock(question, start, stepMinutes).Ask(cancellationToken);

    /// <summary>Asks for a time without blocking the thread.</summary>
    public static Task<TimeOnly> PickTimeAsync(StyledLine question, TimeOnly? start = null, int stepMinutes = 1, CancellationToken cancellationToken = default) =>
        Clock(question, start, stepMinutes).AskAsync(cancellationToken);

    /// <summary>Asks for a day and a time together: <c>DateTime start = UI.PickDateTime("Start");</c>.</summary>
    public static DateTime PickDateTime(StyledLine question, DateTime? start = null, int stepMinutes = 1, CancellationToken cancellationToken = default) =>
        Moment(question, start, stepMinutes).Ask(cancellationToken);

    /// <summary>Asks for a day and a time without blocking the thread.</summary>
    public static Task<DateTime> PickDateTimeAsync(StyledLine question, DateTime? start = null, int stepMinutes = 1, CancellationToken cancellationToken = default) =>
        Moment(question, start, stepMinutes).AskAsync(cancellationToken);

    /// <summary>Asks for a number with a line and a knob: <c>int volume = UI.Slide("Volume", 0, 100);</c>. It starts at the smallest value or at <paramref name="start"/>.</summary>
    public static T Slide<T>(StyledLine question, T smallest, T largest, T? start = null, T? step = null, StyledLine? unit = null, CancellationToken cancellationToken = default)
        where T : struct, INumber<T> => Knob(question, smallest, largest, start, step, unit).Ask(cancellationToken);

    /// <summary>Asks for a number with a line and a knob, without blocking the thread.</summary>
    public static Task<T> SlideAsync<T>(StyledLine question, T smallest, T largest, T? start = null, T? step = null, StyledLine? unit = null, CancellationToken cancellationToken = default)
        where T : struct, INumber<T> => Knob(question, smallest, largest, start, step, unit).AskAsync(cancellationToken);

    /// <summary>Asks for a smallest and a largest value with two knobs: <c>(int from, int to) = UI.SlideRange("Price", 0, 500);</c>.</summary>
    public static (T From, T To) SlideRange<T>(StyledLine question, T smallest, T largest, T? step = null, StyledLine? unit = null, CancellationToken cancellationToken = default)
        where T : struct, INumber<T>
    {
        RangeSlider<T> slider = new RangeSlider<T>(question).Range(smallest, largest).Unit(unit ?? string.Empty);
        return (step is { } by ? slider.Step(by) : slider).Ask(cancellationToken);
    }

    /// <summary>Asks for a setting with a switch: <c>bool dark = UI.Toggle("Dark mode", on: true);</c>.</summary>
    public static bool Toggle(StyledLine question, bool on = false, CancellationToken cancellationToken = default) => new Toggle(question).Default(on).Ask(cancellationToken);

    /// <summary>Asks for some stars, 1 to 5: <c>int stars = UI.Rate("How was it?");</c>.</summary>
    public static int Rate(StyledLine question, int max = 5, CancellationToken cancellationToken = default) => new Rating(question).Max(max).Ask(cancellationToken);

    /// <summary>Asks for a color and shows the real colors: <c>UiColor color = UI.PickColor("Label");</c>.</summary>
    public static UiColor PickColor(StyledLine question, UiColor? start = null, CancellationToken cancellationToken = default) =>
        (start is { } color ? new ColorPicker(question).Default(color) : new ColorPicker(question)).Ask(cancellationToken);

    private static TPicker Day<TPicker, TResult>(DatePrompt<TPicker, TResult> picker, DateOnly? start, DateOnly? from, DateOnly? to) where TPicker : DatePrompt<TPicker, TResult>
    {
        if (start is { } day) picker.Start(day);
        if (from is { } first) picker.Min(first);
        if (to is { } last) picker.Max(last);
        return (TPicker)picker;
    }

    private static TimePicker Clock(StyledLine question, TimeOnly? start, int step)
    {
        TimePicker picker = new TimePicker(question).Step(step);
        return start is { } time ? picker.Start(time) : picker;
    }

    private static DateTimePicker Moment(StyledLine question, DateTime? start, int step)
    {
        DateTimePicker picker = new DateTimePicker(question).Step(step);
        return start is { } moment ? picker.Start(moment) : picker;
    }

    private static Slider<T> Knob<T>(StyledLine question, T smallest, T largest, T? start, T? step, StyledLine? unit) where T : struct, INumber<T>
    {
        Slider<T> slider = new Slider<T>(question).Range(smallest, largest).Unit(unit ?? string.Empty);
        if (step is { } by) slider.Step(by);
        return start is { } value ? slider.Default(value) : slider;
    }
}
