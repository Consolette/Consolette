using System.Globalization;

namespace Consolette;

/// <summary>The look of a <see cref="Calendar"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record CalendarStyle
{
    /// <summary>A frame around every month with the name in its line, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>The name of the month is a filled row inside the frame.</summary>
    public bool Band { get; init; }

    /// <summary>Lines between all days.</summary>
    public bool Lines { get; init; }

    /// <summary>One row for the names of the days is separated by a line.</summary>
    public bool HeaderLine { get; init; }

    /// <summary>The days fill the window and show the texts of their marks.</summary>
    public bool Planner { get; init; }

    /// <summary>Less space between the days.</summary>
    public bool Tight { get; init; }

    /// <summary>The numbers of the weeks on the left side.</summary>
    public bool Weeks { get; init; }

    /// <summary>Where the name of the month stands.</summary>
    public TextAlignment TitleAlignment { get; init; } = TextAlignment.Center;

    /// <summary>The two characters around today.</summary>
    public string Today { get; init; } = "▐▌";

    /// <summary>Today has a filled background.</summary>
    public bool TodayFilled { get; init; } = true;

    /// <summary>The two characters around a marked day.</summary>
    public string Mark { get; init; } = " •";

    /// <summary>Marked days have a filled background.</summary>
    public bool MarkFilled { get; init; }

    /// <summary>The line between the days of a range.</summary>
    public char Between { get; init; } = '─';

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Calendar"/>.</summary>
public static class CalendarStyles
{
    /// <summary>Only the days, without lines. The default.</summary>
    public static CalendarStyle Simple { get; } = new();

    /// <summary>A rounded frame with the name of the month in it.</summary>
    public static CalendarStyle Boxed { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>Lines between all days, like a calendar on the wall.</summary>
    public static CalendarStyle Lined { get; } = new() { Lines = true };

    /// <summary>As small as possible.</summary>
    public static CalendarStyle Compact { get; } = new() { Tight = true, TitleAlignment = TextAlignment.Left };

    /// <summary>A thick frame, the month as a filled row, marked days filled.</summary>
    public static CalendarStyle Heavy { get; } = new()
    {
        Frame = PaneStyles.Heavy,
        Band = true,
        Mark = "▐▌",
        MarkFilled = true,
        Today = "[]",
        TodayFilled = false,
        Between = '━',
    };

    /// <summary>The numbers of the weeks on the left side of a line.</summary>
    public static CalendarStyle Weeks { get; } = new() { Weeks = true, HeaderLine = true, TitleAlignment = TextAlignment.Left };

    /// <summary>Wide days with the texts of the marks in them. It needs a window of 64 columns.</summary>
    public static CalendarStyle Planner { get; } = new() { Planner = true, Lines = true };

    /// <summary>ASCII characters only.</summary>
    public static CalendarStyle Ascii { get; } = new()
    {
        Frame = PaneStyles.Ascii,
        HeaderLine = true,
        Today = "[]",
        TodayFilled = false,
        Mark = " *",
        Between = '-',
        Ascii = true,
    };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<CalendarStyle> All { get; } = [Simple, Boxed, Lined, Compact, Heavy, Weeks, Planner, Ascii];
}
