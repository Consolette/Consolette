namespace Consolette.Showcase.Catalog;

/// <summary>A day, some days, or a day with a time. No example depends on the day of today.</summary>
public static class DatePickerExamples
{
    // Two days that the examples use again and again.
    private static readonly DateOnly Today = new(2027, 1, 11), Friday = new(2027, 1, 15);

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("DatePicker", "One line of code", "The arrows go through the calendar, t goes to today, and one line stays after Enter.",
            () => Asked.Both(new DatePicker("Delivery").Today(Today).Start(Friday), new DatePicker("Delivery").Today(Today).Start(Friday).Press(ConsoleKey.Enter)),
            code: "DateOnly day = UI.PickDate(\"Delivery\");"),
        Asked.Of("DatePicker", "Which days are possible", "A day that is not possible is crossed out, and the question says why.", "DateOnly day",
            () => new DatePicker("Delivery")
                .Today(new DateOnly(2027, 1, 11))
                .Range(new DateOnly(2027, 1, 12), new DateOnly(2027, 2, 26))
                .Disable(DayOfWeek.Sunday)
                .Disable(day => day == new DateOnly(2027, 1, 15) ? "the truck is full" : null)
                .Start(new DateOnly(2027, 1, 15))),
        Asked.Of("DatePicker", "Marks", "The text of a mark is shown when the cursor is on its day.", "DateOnly day",
            () => new DatePicker("Day off")
                .Today(new DateOnly(2027, 1, 11))
                .Mark(new DateOnly(2027, 1, 6), Tone.Warning, "Epiphany")
                .Mark(new DateOnly(2027, 1, 20), new DateOnly(2027, 1, 22), Tone.Info, "Ann is away")
                .Start(new DateOnly(2027, 1, 21))),
        Asked.Of("DatePicker", "Type the day", "2026-12-28, 28.12.2026, tomorrow or +3: the calendar follows while you type.", "DateOnly day",
            () => new DatePicker("Reminder").Today(new DateOnly(2027, 1, 11)),
            x => x.Type("+3")),
        Asked.Of("DatePicker", "From one day to another", "The first Enter takes the first day, the second one the last day.", "DateSpan trip",
            () => new DateSpanPicker("Trip").Today(new DateOnly(2027, 1, 11)).MaxDays(14),
            x => x.Press(ConsoleKey.Enter).Press(ConsoleKey.DownArrow).Press(ConsoleKey.RightArrow).Press(ConsoleKey.RightArrow)),
        Asked.Of("DatePicker", "Day and time", "Tab or Enter goes from the day to the time.", "DateTime start",
            () => new DateTimePicker("Meeting").Today(new DateOnly(2027, 1, 11)).Start(new DateTime(2027, 1, 15, 14, 30, 0)).Step(15).Style(TimePickerStyles.Wheel),
            x => x.Press(ConsoleKey.Tab)),
        Asked.Of("DatePicker", "Your language", "Your own names and your own format.", "DateOnly day",
            () => new DatePicker("Entrega")
                .Today(new DateOnly(2027, 1, 11))
                .Names(["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"],
                    ["lu", "ma", "mi", "ju", "vi", "sá", "do"])
                .Format("d/M/yyyy")),
        .. Presets.Examples<DatePickerStyle>("DatePicker", typeof(DatePickerStyles),
            style => new DatePicker("Delivery").Today(new DateOnly(2027, 1, 11)).Mark(new DateOnly(2027, 1, 6)).Start(new DateOnly(2027, 1, 15)).Style(style)),
    ];
}

/// <summary>Hours and minutes.</summary>
public static class TimePickerExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("TimePicker", "One line of code", "Up and down change the hour or the minutes, left and right go to the other part, and digits type the time.",
            () => Asked.Both(new TimePicker("Start").Start(new TimeOnly(14, 30)), new TimePicker("Start").Start(new TimeOnly(14, 30)).Press(ConsoleKey.Enter)),
            code: "TimeOnly at = UI.PickTime(\"Start\");"),
        Asked.Of("TimePicker", "Steps", "Only every quarter of an hour, and only in the working hours.", "TimeOnly at",
            () => new TimePicker("Meeting").Start(new TimeOnly(9, 0)).Step(15).Range(new TimeOnly(8, 0), new TimeOnly(17, 0)),
            x => x.Type("0920").Press(ConsoleKey.Enter)),
        Asked.Of("TimePicker", "AM and PM", "Hours from 1 to 12. The keys a and p change the half of the day.", "TimeOnly at",
            () => new TimePicker("Dinner").Start(new TimeOnly(19, 30)).AmPm()),
        Asked.Of("TimePicker", "With seconds", "For recipes, races and rockets.", "TimeOnly at",
            () => new TimePicker("Launch").Start(new TimeOnly(6, 45, 10)).Seconds().Style(TimePickerStyles.Boxes),
            x => x.Press(ConsoleKey.RightArrow).Press(ConsoleKey.RightArrow)),
        Asked.Of("TimePicker", "Over midnight", "From 22:00 to 6:00 is one night. The thin part of the line is not possible.", "TimeOnly at",
            () => new TimePicker("Backup").Start(new TimeOnly(23, 0)).Range(new TimeOnly(22, 0), new TimeOnly(6, 0)).Style(TimePickerStyles.Day)),
        .. Presets.Examples<TimePickerStyle>("TimePicker", typeof(TimePickerStyles),
            style => new TimePicker("Start").Start(new TimeOnly(10, 15)).Step(15).Style(style)),
    ];
}

/// <summary>A number with a line and a knob.</summary>
public static class SliderExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Slider", "One line of code", "The arrows move the knob, with Shift ten steps at once, and digits type the value.",
            () => Asked.Both(new Slider("Volume").Default(60), new Slider("Volume").Default(60).Press(ConsoleKey.Enter)),
            code: "int volume = UI.Slide(\"Volume\", 0, 100);"),
        Asked.Of("Slider", "Steps and a unit", "Only every fifth value is possible, also for a typed number.", "int size",
            () => new Slider("Disk").Range(10, 200).Step(5).Unit("GB").Default(80),
            x => x.Type("83").Press(ConsoleKey.Enter)),
        Asked.Of("Slider", "Zones", "The color says at once if a value is good.", "int load",
            () => new Slider("Speed").Range(0, 200).Unit("km/h").Zones((90, Tone.Warning), (130, Tone.Error)).Default(110)),
        Asked.Of("Slider", "Words", "Words at the ends of the line, and your own text for a value.", "int minutes",
            () => new Slider("Save every").Range(0, 60).Step(5).Ends("never", "hour").Show(x => x == 0 ? "off" : $"{x} min").Default(15)),
        Asked.Of("Slider", "Every type of number", "Values between two whole numbers.", "decimal price",
            () => new Slider<decimal>("Price").Range(0, 10).Step(0.25m).Unit("€").Default(2.5m).Style(SliderStyles.Scale)),
        Asked.Of("Slider", "Two ends", "Tab goes to the other knob.", "(int from, int to)",
            () => new RangeSlider("Price").Range(0, 500).Step(10).Unit("€").Default(120, 340)),
        Asked.Of("Slider", "Like a progress bar", "Every look of a ProgressBar works.", "int charge",
            () => new Slider("Charge").Unit("%").Default(70).Style(ProgressBarStyles.Beads)),
        Asked.Of("Slider", "Like a gauge", "Every look of a Gauge works too.", "int degrees",
            () => new Slider("Heating").Range(10, 30).Unit("°C").Default(21).Style(GaugeStyles.Thermometer)),
        .. Presets.Examples<SliderStyle>("Slider", typeof(SliderStyles),
            style => new Slider("Volume").Unit("%").Default(60).Style(style)),
    ];
}

/// <summary>One switch, or a list of them.</summary>
public static class ToggleExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Toggle", "One line of code", "Space turns the switch, and one line stays after Enter.",
            () => Asked.Both(new Toggle("Dark mode").Default(true), new Toggle("Dark mode").Default(true).Press(ConsoleKey.Enter)),
            code: "bool dark = UI.Toggle(\"Dark mode\");"),
        Asked.Of("Toggle", "Your own words", "The first letters of the words are keys too.", "bool dark",
            () => new Toggle("Theme").Words("dark", "light").Default(true).Style(ToggleStyles.Buttons)),
        Asked.Of("Toggle", "Many switches", "All settings on one screen. The answer says for every name if it is on.", "var settings",
            () => new Toggles("Settings").Add("Dark mode", true).Add("Sounds").Add("Updates", true, "every night at 3 o'clock")),
        Asked.Of("Toggle", "Groups", "On the name of a group Space turns all of its switches.", "var settings",
            () => new Toggles("Messages")
                .Group("E-mail", g => g.Add("Orders", true).Add("News"))
                .Group("Phone", g => g.Add("Alarms", true).Add("Calls", true))),
        Asked.Of("Toggle", "A switch that is locked", "The reason stands behind it.", "var settings",
            () => new Toggles("Privacy").Add("Statistics").Add("Cookies", true).Disable(x => x == "Cookies" ? "needed for the login" : null)),
        .. Presets.Examples<ToggleStyle>("Toggle", typeof(ToggleStyles),
            style => new Stack(new Toggle("Dark mode").Default(true).ShowKeys(false).Style(style), new Toggle("Sounds").ShowKeys(false).Style(style))),
        .. Presets.Examples<ToggleStyle>("Toggle", typeof(ToggleStyles),
            style => new Toggles("Settings").Add("Dark mode", true).Add("Sounds").Add("Updates", true).ShowKeys(false).Style(style), prefix: "Toggles "),
    ];
}

/// <summary>Stars.</summary>
public static class RatingExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Rating", "One line of code", "The arrows or a digit choose.",
            () => Asked.Both(new Rating("How was it?").Type("4"), new Rating("How was it?").Type("4").Press(ConsoleKey.Enter)),
            code: "int stars = UI.Rate(\"How was it?\");"),
        Asked.Of("Rating", "Words", "A word for every star.", "int stars",
            () => new Rating("How was it?").Words("bad", "poor", "okay", "good", "great"),
            x => x.Type("5")),
        Asked.Of("Rating", "Up to ten", "Numbers are easier to read than ten stars.", "int points",
            () => new Rating("Would you tell a friend?").Max(10).Style(RatingStyles.Numbers),
            x => x.Type("8")),
        Asked.Of("Rating", "The user has to choose", "Nothing is chosen at the start, so nobody gives stars by accident.", "int stars",
            () => new Rating("Your opinion"),
            x => x.Press(ConsoleKey.Enter)),
        Asked.Of("Rating", "No answer", "With Optional the answer can be 0.", "int stars",
            () => new Rating("Your opinion").Optional(),
            x => x.Press(ConsoleKey.Enter)),
        .. Presets.Examples<RatingStyle>("Rating", typeof(RatingStyles),
            style => new Rating("How was it?").Words("bad", "poor", "okay", "good", "great").Default(4).Style(style)),
    ];
}

/// <summary>Real colors.</summary>
public static class ColorPickerExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("ColorPicker", "One line of code", "The colors with a name, the colors of the theme and all hues. Tab goes to the next page.",
            () => Asked.Both(new ColorPicker("Label").Default("orange"), new ColorPicker("Label").Default("orange").Press(ConsoleKey.Enter)),
            code: "UiColor color = UI.PickColor(\"Label\");"),
        Asked.Of("ColorPicker", "Every hue", "From light to dark, and a row of grays at the end.", "UiColor color",
            () => new ColorPicker("Background").Hues().Default("#2563eb")),
        Asked.Of("ColorPicker", "Type a color", "The beginning of a name or a hex value.", "UiColor color",
            () => new ColorPicker("Label").Names(),
            x => x.Type("vio")),
        Asked.Of("ColorPicker", "Your own colors", "The colors of your company with their names.", "UiColor color",
            () => new ColorPicker("Brand color").Palette("Brand", [("sea", "#0f766e"), ("sand", "#eab676"), ("coal", "#334155"), ("sun", "#f59e0b")]).Style(ColorPickerStyles.List)),
        Asked.Of("ColorPicker", "The colors of the theme", "The picture changes with the theme, and the program gets the color that is seen.", "UiColor color",
            () => new ColorPicker("Chart").Theme().Style(ColorPickerStyles.Chips)),
        .. Presets.Examples<ColorPickerStyle>("ColorPicker", typeof(ColorPickerStyles),
            style => new ColorPicker("Label").Names().Default("orange").Style(style)),
    ];
}
