namespace Consolette;

// What a question for a day needs from the calendar: days that cannot be chosen, and a page that does not jump.
public sealed partial class Calendar
{
    /// <summary>A calendar with a cursor. The day that <see cref="Today(DateOnly)"/> says is the one with the cursor.</summary>
    /// <param name="IsClosed">Says which days cannot be chosen.</param>
    /// <param name="Now">The day of today. It is only underlined, because the cursor is more important.</param>
    /// <param name="Tone">The color of the cursor.</param>
    /// <param name="IsActive">False when the keys go to something else.</param>
    /// <param name="Weeks">The month has at least so many rows, so what stands below it does not jump.</param>
    /// <param name="Part">The question that gets a click on a day, or null. The item is the number of the day.</param>
    internal sealed record Picking(Func<DateOnly, bool> IsClosed, DateOnly Now, Tone Tone, bool IsActive, int Weeks, IKeyTaker? Part = null);

    private Picking? _picking;

    /// <summary>Makes the calendar the picture of a question.</summary>
    internal Calendar Pick(Picking picking)
    {
        _picking = picking;
        return Legend(false);
    }

    /// <summary>How many months stand side by side in this width, at most <paramref name="most"/>.</summary>
    internal int MonthsIn(int width, int most) => Choose(width) is { } sizes ? Math.Clamp((width + BetweenMonths) / (sizes.Width + BetweenMonths), 1, most) : 1;

    /// <summary>The rows that a month needs.</summary>
    internal int WeeksFor(DateOnly day) => WeeksOf(new DateOnly(day.Year, day.Month, 1));

    /// <summary>The number of the week row in which this day stands, counted from 0.</summary>
    internal int WeekOf(DateOnly day) => (Before(new DateOnly(day.Year, day.Month, 1)) + day.Day - 1) / 7;

    /// <summary>The days of the week with this day, in the order of the calendar.</summary>
    internal DateOnly[] WeekWith(DateOnly day)
    {
        int first = day.DayNumber - ((int)day.DayOfWeek - (int)FirstDay + 7) % 7;
        return [.. Enumerable.Range(first, 7).Where(number => number >= 0 && number <= DateOnly.MaxValue.DayNumber).Select(DateOnly.FromDayNumber)];
    }

    /// <summary>The name of a day in two letters.</summary>
    internal string ShortDay(DateOnly day) => DayNames(2)[((int)day.DayOfWeek - (int)FirstDay + 7) % 7];

    /// <summary>The day as a text for people: "Fri, 15 Jan 2027", shorter when there are fewer columns.</summary>
    internal string DayText(DateOnly day, int width = int.MaxValue)
    {
        if (!HasOwnNames && Phrases.Now?.Dates is { } dates && ReferenceEquals(_format, dates))
        {
            // Every language has its own order and signs: "pon, 28. pro 2026.".
            foreach (string format in (ReadOnlySpan<string>)[Said("ddd, d MMM yyyy"), Said("d MMM yyyy"), Said("d MMM")])
            {
                if (day.ToString(format, dates) is var written && CharacterWidth.Width(written) <= width) return written;
            }

            return day.Day.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        bool own = _format is null || HasOwnNames;
        string name = own ? Letters(_dayNames[((int)day.DayOfWeek + 6) % 7], 3) : _format!.GetAbbreviatedDayName(day.DayOfWeek);
        string month = own ? MonthName(day, 3) : _format!.GetAbbreviatedMonthName(day.Month);
        string number = day.Day.ToString(System.Globalization.CultureInfo.InvariantCulture), year = day.Year.ToString("0000", System.Globalization.CultureInfo.InvariantCulture);
        string text = $"{name}, {number} {month} {year}";
        if (CharacterWidth.Width(text) > width) text = $"{number} {month} {year}";
        if (CharacterWidth.Width(text) > width) text = $"{number} {month}";
        return CharacterWidth.Width(text) > width ? number : text;
    }

    // A grid would get empty boxes.
    private int WeeksIn(CalendarStyle look) => _picking is null || look.Lines ? 0 : _picking.Weeks;

    /// <summary>The signs beside the name of the month say that it can be turned: "‹ January 2027 ›".</summary>
    private string Turned(string title, DateOnly month) => _picking is null ? title
        : _months == 1 ? $"‹ {title} ›"
        : month == _first ? $"‹ {title}"
        : month == _first.AddMonths(_months - 1) ? $"{title} ›"
        : title;

    private UiStyle StyleOf(DateOnly day, UiTheme theme)
    {
        bool closed = _picking?.IsClosed(day) == true;
        UiStyle style = closed ? theme.BorderStyle.Strike() : IsWeekend(day.DayOfWeek) ? theme.MutedStyle : theme.TextStyle;
        return day != _picking?.Now ? style : closed ? style.Underline() : theme.AccentStyle.Underline();
    }

    /// <summary>What was put into the row from this piece on belongs to the day.</summary>
    private void Clickable(Row row, int from, DateOnly? day)
    {
        if (day is { } date && _picking is { Part: { } part }) ClickMap.MarkFrom(row, from, part, date.DayNumber);
    }

    private UiStyle ChosenStyle(DateOnly day, UiTheme theme) =>
        !_picking!.IsActive ? theme.MutedStyle : _picking.IsClosed(day) ? theme.MutedStyle.Bold() : _picking.Tone.Style(theme).Bold();
}
