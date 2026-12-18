using System.Globalization;

namespace Consolette;

/// <summary>
/// One or more months with marked days: <c>new Calendar(2027, 1).Mark(15, Tone.Success, "Release")</c>. The marked
/// days with a text are listed below. In a narrow window the calendar becomes simpler.
/// </summary>
public sealed partial class Calendar : UiBlock<Calendar>
{
    private readonly record struct Entry(DateOnly From, DateOnly To, Tone Tone, string Text)
    {
        public bool IsRange => From != To;
        public bool Has(DateOnly day) => From <= day && day <= To;
    }

    private static readonly string[] EnglishMonths =
        ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"];

    private static readonly string[] EnglishDays = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];

    private readonly DateOnly _first;
    private readonly List<Entry> _entries = [];
    private CalendarStyle _style { get => UI.Plain ? PlainLooks.Calendar : field; set; } = CalendarStyles.Simple;
    private int _months = 1;
    private DateOnly? _today;
    private bool _weeks, _hideLegend;
    private DayOfWeek? _start;
    private DateTimeFormatInfo? _format;
    private string[] _monthNames = EnglishMonths, _dayNames = EnglishDays;

    /// <summary>A month of a year. January is 1.</summary>
    public Calendar(int year, int month)
    {
        if (year is < 1 or > 9999) throw new ArgumentOutOfRangeException(nameof(year), year, "A year is a number from 1 to 9999.");
        if (month is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(month), month, "A month is a number from 1 to 12.");
        _first = new DateOnly(year, month, 1);
        if (!UI.Culture.Equals(CultureInfo.InvariantCulture)) Culture(UI.Culture);
    }

    /// <summary>This month. Today stands out.</summary>
    public Calendar() : this(DateOnly.FromDateTime(UI.Output.Clock.GetLocalNow().DateTime))
    {
    }

    /// <summary>The month of this day. The day stands out as today.</summary>
    public Calendar(DateOnly today) : this(today.Year, today.Month) => _today = today;

    /// <summary>The month of this day. The day stands out as today.</summary>
    public Calendar(DateTime today) : this(DateOnly.FromDateTime(today))
    {
    }

    /// <summary>
    /// A calendar of your items: <c>Calendar.From(releases, r => r.Day, r => r.Name)</c>. It begins with the month of
    /// the first item and has as many months as the items need, at most twelve.
    /// </summary>
    public static Calendar From<T>(IEnumerable<T> items, Func<T, DateOnly> day, Func<T, string>? text = null, Func<T, Tone>? tone = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(day);
        List<Entry> entries = [.. items.Select(item => (Item: item, Day: day(item)))
            .Select(x => new Entry(x.Day, x.Day, tone?.Invoke(x.Item) ?? Tone.Accent, text?.Invoke(x.Item) ?? string.Empty))];
        if (entries.Count == 0) throw new ArgumentException("A calendar needs at least one item to know its month.", nameof(items));
        DateOnly first = entries.Min(e => e.From), last = entries.Max(e => e.To);
        var calendar = new Calendar(first.Year, first.Month).Months(Math.Min(12, (last.Year - first.Year) * 12 + last.Month - first.Month + 1));
        calendar._entries.AddRange(entries);
        return calendar;
    }

    /// <summary>A calendar of your items, for items with a time.</summary>
    public static Calendar From<T>(IEnumerable<T> items, Func<T, DateTime> day, Func<T, string>? text = null, Func<T, Tone>? tone = null)
    {
        ArgumentNullException.ThrowIfNull(day);
        return From(items, item => DateOnly.FromDateTime(day(item)), text, tone);
    }

    /// <summary>Marks a day. With a text it is also in the list below the calendar.</summary>
    public Calendar Mark(DateOnly day, Tone tone = Tone.Accent, string text = "") => Add(day, day, tone, text);

    /// <summary>Marks a day. With a text it is also in the list below the calendar.</summary>
    public Calendar Mark(DateTime day, Tone tone = Tone.Accent, string text = "") => Mark(DateOnly.FromDateTime(day), tone, text);

    /// <summary>Marks a day of the first month: <c>.Mark(15, Tone.Success, "Release")</c>.</summary>
    public Calendar Mark(int day, Tone tone = Tone.Accent, string text = "") => Mark(DayOf(day), tone, text);

    /// <summary>Marks several days that belong together.</summary>
    public Calendar Mark(IEnumerable<DateOnly> days, Tone tone = Tone.Accent, string text = "")
    {
        ArgumentNullException.ThrowIfNull(days);
        foreach (DateOnly day in days) Add(day, day, tone, text);
        return this;
    }

    /// <summary>Marks all days from one to another, for example a holiday.</summary>
    public Calendar Range(DateOnly from, DateOnly to, Tone tone = Tone.Accent, string text = "") =>
        from <= to ? Add(from, to, tone, text) : Add(to, from, tone, text);

    /// <summary>Marks all days from one to another in the first month.</summary>
    public Calendar Range(int from, int to, Tone tone = Tone.Accent, string text = "") => Range(DayOf(from), DayOf(to), tone, text);

    /// <summary>Sets the day that stands out as today. Only <c>new Calendar()</c> reads the clock.</summary>
    public Calendar Today(DateOnly day)
    {
        _today = day;
        return this;
    }

    /// <summary>Sets the day that stands out as today.</summary>
    public Calendar Today(DateTime day) => Today(DateOnly.FromDateTime(day));

    /// <summary>Sets the number of months. They stand side by side as long as the window is wide enough.</summary>
    public Calendar Months(int count)
    {
        _months = Math.Clamp(count, 1, 13 - _first.Month + (9999 - _first.Year) * 12);
        return this;
    }

    /// <summary>Shows the number of every week, counted by the rule of ISO 8601.</summary>
    public Calendar WeekNumbers(bool show = true)
    {
        _weeks = show;
        return this;
    }

    /// <summary>Sets the first day of a week. The default is Monday.</summary>
    public Calendar StartsOn(DayOfWeek day)
    {
        _start = day;
        return this;
    }

    /// <summary>
    /// Takes the names and the first day of the week from a language, instead of from <see cref="UI.Culture"/>. A program with InvariantGlobalization knows only
    /// English, there <see cref="Names"/> helps.
    /// </summary>
    public Calendar Culture(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var format = (DateTimeFormatInfo)culture.DateTimeFormat.Clone();
        if (!format.IsReadOnly && format.Calendar is not GregorianCalendar && culture.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault() is { } gregorian)
            format.Calendar = gregorian;
        _format = format;
        return this;
    }

    /// <summary>Sets your own names: the twelve months, and the seven days from Monday to Sunday.</summary>
    public Calendar Names(IEnumerable<string> months, IEnumerable<string> days)
    {
        ArgumentNullException.ThrowIfNull(months);
        ArgumentNullException.ThrowIfNull(days);
        (string[] twelve, string[] seven) = ([.. months], [.. days]);
        if (twelve.Length != 12) throw new ArgumentException($"There are 12 months, but {twelve.Length} names.", nameof(months));
        if (seven.Length != 7) throw new ArgumentException($"There are 7 days, but {seven.Length} names.", nameof(days));
        (_monthNames, _dayNames) = (twelve, seven);
        return this;
    }

    /// <summary>Hides the list of the marked days below the calendar.</summary>
    public Calendar HideLegend()
    {
        _hideLegend = true;
        return this;
    }

    /// <summary>Applies a preset from <see cref="CalendarStyles"/>.</summary>
    public Calendar Style(CalendarStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private Calendar Add(DateOnly from, DateOnly to, Tone tone, string text)
    {
        _entries.Add(new Entry(from, to, tone, text ?? string.Empty));
        return this;
    }

    private DateOnly DayOf(int day)
    {
        int days = DateTime.DaysInMonth(_first.Year, _first.Month);
        return day >= 1 && day <= days ? new DateOnly(_first.Year, _first.Month, day)
            : throw new ArgumentOutOfRangeException(nameof(day), day, $"{MonthName(_first, 0)} {_first.Year} has the days 1 to {days}.");
    }

    private DayOfWeek FirstDay => _start ?? _format?.FirstDayOfWeek ?? DayOfWeek.Monday;

    private bool HasOwnNames => !ReferenceEquals(_monthNames, EnglishMonths);

    /// <summary>The name of a month. With <paramref name="letters"/> only so many of its letters.</summary>
    private string MonthName(DateOnly month, int letters)
    {
        string name = _format is null || HasOwnNames ? _monthNames[month.Month - 1] : _format.GetMonthName(month.Month);
        return letters == 0 ? name : Letters(name, letters);
    }

    /// <summary>The names of the seven days in their order, all of them whole or all of them short.</summary>
    private string[] DayNames(int width)
    {
        DayOfWeek[] days = [.. Enumerable.Range(0, 7).Select(DayAt)];
        bool own = _format is null || HasOwnNames;
        string[] whole = [.. days.Select(d => own ? _dayNames[((int)d + 6) % 7] : _format!.GetDayName(d))];
        if (whole.All(n => CharacterWidth.Width(n) <= width)) return whole;
        int letters = width < 3 ? 2 : 3;
        return [.. (own ? whole : days.Select(d => letters == 2 ? _format!.GetShortestDayName(d) : _format!.GetAbbreviatedDayName(d))).Select(n => Letters(n, letters, width))];
    }

    private static string Letters(string text, int count, int width = int.MaxValue)
    {
        int end = 0, used = 0;
        for (int i = 0; i < count && end < text.Length; i++)
        {
            int length = CharacterWidth.NextCluster(text.AsSpan(end), out int columns);
            if (used + columns > width) break;
            used += columns;
            end += length;
        }

        return text[..end];
    }

    /// <summary>The name of a month and its year, shorter when there is not enough place.</summary>
    private string MonthTitle(DateOnly month, int width)
    {
        string year = month.Year.ToString(CultureInfo.InvariantCulture);
        string whole = _format is null || HasOwnNames || _format.Calendar is not GregorianCalendar || _format.YearMonthPattern.StartsWith("yyyy MMMM", StringComparison.Ordinal)
            ? MonthName(month, 0) + " " + year
            : month.ToString(_format.YearMonthPattern, _format);
        if (CharacterWidth.Width(whole) <= width) return whole;
        string small = MonthName(month, 3) + " " + year;
        return CharacterWidth.Width(small) <= width ? small : Letters(small, 3, width);
    }
}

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
