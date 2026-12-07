using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Months with marked days.</summary>
public static class CalendarExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Calendar", "One month", "A year and a month, nothing else.",
            () => new Calendar(2027, 1)),
        Example.Of("Calendar", "Marked days", "A day, a color and a text. The list below the days comes by itself.",
            () => new Calendar(2027, 1)
                .Mark(15, Tone.Success, "Release 2.0")
                .Mark(29, Tone.Warning, "Certificate ends")
                .Range(20, 26, Tone.Info, "Team holiday")
                .Today(new DateOnly(2027, 1, 11))),
        Example.Of("Calendar", "Three months", "They stand beside each other as long as the window is wide enough.",
            () => new Calendar(2027, 1)
                .Months(3)
                .Range(new DateOnly(2027, 1, 28), new DateOnly(2027, 2, 9), Tone.Warning, "Tests with customers")
                .Mark(new DateOnly(2027, 3, 1), Tone.Success, "Start")
                .Style(CalendarStyles.Compact)),
        Example.Of("Calendar", "From a list", "One mark for every item. The calendar begins with the month of the first one.",
            () => Calendar.From(["2027-02-03", "2027-02-10", "2027-02-17"], day => DateOnly.Parse(day), day => "Backup")
                .Title("Backups")),
        Example.Of("Calendar", "Your own names", "Twelve months and seven days, from Monday to Sunday.",
            () => new Calendar(2027, 5)
                .Names(
                    ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"],
                    ["lunes", "martes", "miércoles", "jueves", "viernes", "sábado", "domingo"])
                .Mark(1, Tone.Success, "Día del Trabajo")
                .Style(CalendarStyles.Boxed)),
        Example.Of("Calendar", "Weeks and first day", "Numbers of the weeks, and a week that starts on Sunday.",
            () => new Calendar(2027, 8).WeekNumbers().StartsOn(DayOfWeek.Sunday).Style(CalendarStyles.Lined)),
        .. Presets.Examples<CalendarStyle>("Calendar", typeof(CalendarStyles),
            style => new Calendar(2027, 1)
                .Mark(5, Tone.Success, "Release")
                .Mark(15, Tone.Error, "Audit")
                .Range(20, 26, Tone.Warning, "Team holiday")
                .Today(new DateOnly(2027, 1, 11))
                .Style(style)),
    ];
}

/// <summary>What happened and when.</summary>
public static class TimelineExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Timeline", "Times and titles", "One Add for every entry.",
            () => new Timeline()
                .Add("09:12", "Build started")
                .Add("09:14", "Tests passed")
                .Add("09:20", "Version 2.0 is online")),
        Example.Of("Timeline", "Colors and details", "A tone says how it went. Details stand below the title.",
            () => new Timeline()
                .Add("09:12", "Build started")
                .Add("09:14", "Tests passed", "334 tests in 2.1 s", Tone.Success)
                .Add("09:20", "Deploy failed", "db-2 does not answer. The old version is still online.", Tone.Error)
                .Add("09:31", "Try again", Tone.Warning)),
        Example.Of("Timeline", "From a list", "Say where the time and the title are.",
            () => Timeline.From(servers, s => $"{s.Cpu:0} %", s => s.Name, s => s.Region, s => s.Cpu > 75 ? Tone.Error : Tone.Success)
                .Style(TimelineStyles.Compact)),
        Example.Of("Timeline", "Components as details", "Details can be a chart, a table or anything else.",
            () => new Timeline()
                .Add("10:00", "Copy started", new ProgressBar("Files", 100))
                .Add("10:05", "Load goes up", new Sparkline(12, 18, 25, 41, 38, 52, 70, 93), Tone.Warning)
                .Add("10:09", "Two servers are slow", new KeyValueList().Add("api-2", "93.1 %").Add("db-1", "78.4 %"), Tone.Error)),
        Example.Of("Timeline", "From left to right", "Horizontal works with every look. In a narrow window the entries go below each other.",
            () => new Timeline()
                .Add("2024", "First version")
                .Add("2025", "100 users", Tone.Info)
                .Add("2026", "10,000 users", Tone.Success)
                .Horizontal()
                .Style(TimelineStyles.Heavy)),
        .. Presets.Examples<TimelineStyle>("Timeline", typeof(TimelineStyles),
            style => new Timeline()
                .Add("09:12", "Build started")
                .Add("09:14", "Tests passed", "334 tests", Tone.Success)
                .Add("09:20", "Deploy failed", "No answer from db-2", Tone.Error)
                .Style(style)),
    ];
}

/// <summary>The steps of a longer way.</summary>
public static class StepsExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Steps", "Where you are", "Current is counted from 0. The steps before it are done.",
            () => new Steps("Order", "Payment", "Delivery").Current(1)),
        Example.Of("Steps", "Short notes", "Add takes a name and a note.",
            () => new Steps()
                .Add("Order", "10:41")
                .Add("Payment", "by card")
                .Add("Delivery", "tomorrow")
                .Current("Delivery")
                .Style(StepsStyles.Numbers)),
        Example.Of("Steps", "Something went wrong", "A step can also be left out.",
            () => new Steps("Build", "Test", "Sign", "Deploy").Skipped("Sign").Failed("Deploy").Style(StepsStyles.Boxes)),
        Example.Of("Steps", "All done", "Done finishes every step.",
            () => new Steps("Download", "Unpack", "Install").Done()),
        Example.Of("Steps", "Components as notes", "The note can be any component, here a progress bar.",
            () => new Steps()
                .Add("Download", "214 MB")
                .Add("Install", new ProgressBar("Files", 62))
                .Add("Clean up")
                .Current(1)
                .Style(StepsStyles.Vertical)),
        .. Presets.Examples<StepsStyle>("Steps", typeof(StepsStyles),
            style => new Steps("Order", "Payment", "Packing", "Delivery").Current(2).Style(style)),
    ];
}
