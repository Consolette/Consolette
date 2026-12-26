using System.Globalization;

namespace Consolette.Cli;

/// <summary>The commands that ask for a day, a time, a color, a number on a line, switches and stars.</summary>
internal static class ValueCommands
{
    /// <summary>What the two commands for days have in common.</summary>
    private sealed record Calendar(DateOnly? Min, DateOnly? Max, bool Weeks, bool Sunday, string? Format, DatePickerStyle? Style)
    {
        public static UiOptions<Calendar> Options(UiCommand command) => command
            .Option<DateOnly?>("min", "The first day that can be chosen: 2026-12-24, today or +7", null).ParseWith(day => Days.Read(day)).Called("day")
            .Option<DateOnly?>("max", "The last day that can be chosen", null).ParseWith(day => Days.Read(day)).Called("day")
            .Flag("weeks", "Also the numbers of the weeks")
            .Flag("sunday", "Weeks begin on Sunday")
            .Option<string?>("format", "How the answer is written, else 2026-12-24", null).Called("dd.MM.yyyy")
            .Option<DatePickerStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<DatePickerStyle>(typeof(DatePickerStyles))).Called("name")
            .As((min, max, weeks, sunday, format, style) => new Calendar(min, max, weeks, sunday, format, style));

        public TPicker Fill<TPicker, TResult>(DatePrompt<TPicker, TResult> picker) where TPicker : DatePrompt<TPicker, TResult> => picker
            .WeekNumbers(Weeks).StartsOn(Sunday ? DayOfWeek.Sunday : DayOfWeek.Monday)
            .If(Min, (days, day) => days.Min(day)).If(Max, (days, day) => days.Max(day)).If(Style, (days, look) => days.Style(look));

        public string Write(IFormattable day, string normal)
        {
            try
            {
                return day.ToString(Format ?? normal, CultureInfo.InvariantCulture);
            }
            catch (FormatException)
            {
                throw new UiAppException($"\"{Format}\" is not a way to write it. Use letters like dd.MM.yyyy.", 2);
            }
        }
    }

    public static void Add(UiCommand cui)
    {
        cui.AddCommand("date", "Asks for a day with a calendar", c => c
            .Argument<string>("question", "The question")
            .Option<DateOnly?>("default|d", "The day at the beginning: 2026-12-24, today or +7", null).ParseWith(day => Days.Read(day)).Called("day")
            .Option<TimeOnly?>("time", "Also ask for a time; --time=08:30 begins there", null).Alone(TimeOnly.FromDateTime(DateTime.Now)).Called("08:30")
            .Group("Calendar", Calendar.Options)
            .Do(Date)
            .Example("day=$(cui date \"Delivery\" --min today --max +30)", "In the next 30 days")
            .Example("cui date \"Start\" --time=08:00", "Prints 2026-12-24T08:00")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("dates", "Asks for the first and the last day of something", c => c
            .Argument<string>("question", "The question")
            .Option<DateSpan?>("default|d", "The days at the beginning", null).ParseWith(days => Span(days)).Called("day,day")
            .Option<int?>("least", "At least so many days", null).Check(d => d > 0, "must be more than 0").Called("days")
            .Option<int?>("most", "At most so many days", null).Check(d => d > 0, "must be more than 0").Called("days")
            .Group("Calendar", Calendar.Options)
            .Do(Dates)
            .Example("set -- $(cui dates \"Holiday\" --most 14); echo \"from $1 to $2\"", "Two lines, the first and the last day")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("time", "Asks for a time", c => c
            .Argument<string>("question", "The question")
            .Option<TimeOnly?>("default|d", "The time at the beginning", null).Called("08:30")
            .Option<TimeOnly?>("min", "The first time that can be chosen", null).Called("08:00")
            .Option<TimeOnly?>("max", "The last time that can be chosen", null).Called("17:00")
            .Option("step", "The minutes go in steps of so many", 1).Range(1, 60).Called("minutes")
            .Flag("seconds", "Also seconds")
            .Option<TimePickerStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<TimePickerStyle>(typeof(TimePickerStyles))).Called("name")
            .Do(Time)
            .Example("at=$(cui time \"Backup at\" --default 22:00 --step 15)", "Prints 22:15")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("color", "Asks for a color and prints it like #ff8800", c => c
            .Argument<string>("question", "The question")
            .Option<UiColor?>("default|d", "The color at the beginning", null).Called("color")
            .Option<ColorPickerStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<ColorPickerStyle>(typeof(ColorPickerStyles))).Called("name")
            .Do(Color)
            .Example("accent=$(cui color \"Accent\" --default teal)", "Names and hues, or type a value")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("slide", "Asks for a number on a line", c => c
            .Argument<string>("question", "The question")
            .Option("min", "The lowest value", 0m)
            .Option("max", "The highest value", 100m)
            .Option<string?>("default|d", "The value at the beginning, with --range two of them", null).Called("20,60")
            .Option<decimal?>("step", "The arrows move so much", null).Check(s => s > 0, "must be more than 0")
            .Option<string?>("unit", "A unit after the number", null).Called("GB")
            .Flag("range", "Two numbers, from and to, one line for each")
            .Option<SliderStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<SliderStyle>(typeof(SliderStyles))).Called("name")
            .Do(Slide)
            .Example("volume=$(cui slide Volume --default 40 --step 5 --unit %)", "Prints 40")
            .Example("cui slide \"Price\" --max 500 --range --default 50,200", "From and to")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("toggle", "Shows switches and prints on or off", c => c
            .Argument<string>("question", "The question")
            .Arguments<string>("switches", "Several switches, like dark sounds=on; without them it is one")
            .Flag("on", "The one switch is on at the beginning")
            .Option<ToggleStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<ToggleStyle>(typeof(ToggleStyles))).Called("name")
            .Do(Toggle)
            .Example("[ \"$(cui toggle \"Dark mode\" --on)\" = on ] && echo dark", "One switch")
            .Example("cui toggle Settings dark=on sounds backup=on", "Prints dark=on, sounds=off, backup=on")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));

        cui.AddCommand("rate", "Asks for stars and prints how many", c => c
            .Argument<string>("question", "The question")
            .Option("max", "How many stars there are", 5).Range(1, 10)
            .Option<int?>("default|d", "The stars at the beginning", null).Called("stars")
            .Option<string?>("words", "What the stars mean, from the lowest", null).Called("bad,good,great")
            .Option<RatingStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<RatingStyle>(typeof(RatingStyles))).Called("name")
            .Do(Rate)
            .Example("stars=$(cui rate \"How was it?\")", "Prints 4")
            .ExitCode(Questions.CancelledCode, Questions.Cancelled));
    }

    // ------------------------------------------------------------------ days and times

    private static void Date(string question, DateOnly? start, TimeOnly? time, Calendar calendar)
    {
        if (time is not { } clock)
        {
            Program.Raw(calendar.Write(calendar.Fill<DatePicker, DateOnly>(new DatePicker(question)).If(start, (days, day) => days.Default(day)).Answer(), Days.Format));
            return;
        }

        DateTime moment = (start ?? DateOnly.FromDateTime(DateTime.Now)).ToDateTime(new TimeOnly(clock.Hour, clock.Minute));
        DateTimePicker picker = calendar.Fill<DateTimePicker, DateTime>(new DateTimePicker(question));
        Program.Raw(calendar.Write((start is null ? picker.Start(moment) : picker.Default(moment)).Answer(), "yyyy-MM-ddTHH:mm"));
    }

    private static DateSpan Span(string days) => days.Split(',') is [var from, var to] ? new DateSpan(Days.Read(from), Days.Read(to)) : throw new FormatException("write two days: 2026-12-24,2026-12-31");

    private static void Dates(string question, DateSpan? start, int? least, int? most, Calendar calendar)
    {
        if (least > most) throw new UiAppException("--least must not be more than --most.", 2);
        DateSpan days = calendar.Fill<DateSpanPicker, DateSpan>(new DateSpanPicker(question))
            .If(least, (picker, n) => picker.MinDays(n)).If(most, (picker, n) => picker.MaxDays(n)).If(start, (picker, span) => picker.Default(span)).Answer();
        Program.Raw(calendar.Write(days.From, Days.Format));
        Program.Raw(calendar.Write(days.To, Days.Format));
    }

    private static void Time(string question, TimeOnly? start, TimeOnly? min, TimeOnly? max, int step, bool seconds, TimePickerStyle? style)
    {
        TimePicker picker = new TimePicker(question).Step(step).Seconds(seconds);
        if (min is not null || max is not null) picker.Range(min ?? TimeOnly.MinValue, max ?? new TimeOnly(23, 59, 59));
        TimeOnly time = picker.If(start, (clock, at) => clock.Default(at)).If(style, (clock, look) => clock.Style(look)).Answer();
        Program.Raw(time.ToString(seconds ? "HH:mm:ss" : "HH:mm", CultureInfo.InvariantCulture));
    }

    // ------------------------------------------------------------------ colors, numbers, switches and stars

    private static void Color(string question, UiColor? start, ColorPickerStyle? style) =>
        Program.Raw(new ColorPicker(question).If(start, (picker, color) => picker.Default(color)).If(style, (picker, look) => picker.Style(look)).Answer().ToString());

    private static void Slide(string question, decimal min, decimal max, string? start, decimal? step, string? unit, bool range, SliderStyle? style)
    {
        if (min >= max) throw new UiAppException("--max must be more than --min.", 2);
        decimal[] first = [.. Source.Parts(start).Select(part => decimal.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number)
            ? number : throw new UiAppException($"\"{part}\" is not a number.", 2))];
        if (first.Length > 0 && first.Length != (range ? 2 : 1)) throw new UiAppException(range ? "--range needs two numbers: --default 20,60" : "--default needs one number, or --range.", 2);
        foreach (decimal number in first) if (number < min || number > max) throw new UiAppException($"--default: {Text(number)} is not between {Text(min)} and {Text(max)}.", 2);
        if (range)
        {
            var span = Set(new RangeSlider<decimal>(question));
            if (first.Length > 0) span.Default(first[0], first[1]);
            var (from, to) = span.Answer();
            Print(from);
            Print(to);
            return;
        }

        var slider = Set(new Slider<decimal>(question));
        if (first.Length > 0) slider.Default(first[0]);
        Print(slider.Answer());

        TSlider Set<TSlider, TResult>(SliderPrompt<TSlider, decimal, TResult> line) where TSlider : SliderPrompt<TSlider, decimal, TResult> =>
            line.Range(min, max).Unit(unit ?? "").If(step, (one, size) => one.Step(size)).If(style, (one, look) => one.Style(look));

        // 40.0 and 40 are the same number.
        static string Text(decimal number) => number.ToString("0.############", CultureInfo.InvariantCulture);

        static void Print(decimal number) => Program.Raw(Text(number));
    }

    private static void Toggle(string question, string[] switches, bool on, ToggleStyle? style)
    {
        if (switches.Length == 0)
        {
            Program.Raw(OnOff(new Toggle(question).Default(on).If(style, (one, look) => one.Style(look)).Answer()));
            return;
        }

        Toggles all = new Toggles(question).If(style, (many, look) => many.Style(look));
        var names = new List<string>();
        foreach (string word in switches)
        {
            string[] parts = word.Split('=', 2);
            if (names.Contains(parts[0])) throw new UiAppException($"There are two switches \"{parts[0]}\".", 2);
            names.Add(parts[0]);
            all.Add(parts[0], parts.Length > 1 && (IsOn(parts[1]) ?? throw new UiAppException($"\"{word}\": a switch is on or off.", 2)));
        }

        IReadOnlyDictionary<string, bool> answer = all.Answer();
        foreach (string name in names) Program.Raw($"{name}={OnOff(answer[name])}");
    }

    private static string OnOff(bool on) => on ? "on" : "off";

    /// <summary>What people write for yes and no. Null for something else.</summary>
    public static bool? IsOn(string word) => word.ToLowerInvariant() switch
    {
        "on" or "yes" or "true" or "1" => true,
        "off" or "no" or "false" or "0" => false,
        _ => null,
    };

    private static void Rate(string question, int max, int? start, string? words, RatingStyle? style)
    {
        if (start < 1 || start > max) throw new UiAppException($"--default must be from 1 to {max}.", 2);
        Rating rating = new Rating(question).Max(max).If(start, (stars, n) => stars.Default(n)).If(style, (stars, look) => stars.Style(look));
        if (words is not null) rating.Words(Source.Parts(words));
        Program.Raw(rating.Answer().ToString(CultureInfo.InvariantCulture));
    }
}
