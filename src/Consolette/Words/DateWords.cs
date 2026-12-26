using System.Globalization;

namespace Consolette;

/// <summary>The names of months and days in the language of the library.</summary>
internal static class DateWords
{
    /// <summary>
    /// A date with names in it, such as "3 Jan": in the way of <see cref="UI.Culture"/> when the program has set one, else in the
    /// language of the library. The format is a text too, because the order can be another one: "MMM d" or "d. MMM".
    /// </summary>
    public static string Text(DateTime time, string format) => Phrases.Now is { } words && UI.Culture.Name.Length == 0
        ? time.ToString(words.Find(format) ?? format, words.Dates)
        : time.ToString(format, UI.Culture);

    /// <summary>"Mon".</summary>
    public static string Short(DayOfWeek day) => Phrases.Now is { } words && UI.Culture.Name.Length == 0 ? words.Dates.GetAbbreviatedDayName(day) : day.ToString()[..3];

    /// <summary>All names of the language. What it does not have stays English.</summary>
    public static DateTimeFormatInfo Of(Phrases words)
    {
        var dates = (DateTimeFormatInfo)CultureInfo.InvariantCulture.DateTimeFormat.Clone();
        dates.MonthNames = Months(Said("January, February, March, April, May, June, July, August, September, October, November, December"));
        dates.MonthGenitiveNames = words.Find(OfMonths) is { } genitives ? Months(genitives) : dates.MonthNames;
        dates.AbbreviatedMonthNames = dates.AbbreviatedMonthGenitiveNames = Months(Said("Jan, Feb, Mar, Apr, May, Jun, Jul, Aug, Sep, Oct, Nov, Dec"));
        dates.DayNames = Days(Said("Monday, Tuesday, Wednesday, Thursday, Friday, Saturday, Sunday"));
        dates.AbbreviatedDayNames = Days(Said("Mon, Tue, Wed, Thu, Fri, Sat, Sun"));
        dates.ShortestDayNames = Days(Said("Mo, Tu, We, Th, Fr, Sa, Su"));
        dates.FirstDayOfWeek = DayOfWeek.Monday;
        dates.YearMonthPattern = Said("MMMM yyyy");
        return dates;

        string Said(string text) => words.Find(text) ?? text;
    }

    /// <summary>The months as they stand after a day. Many languages have an own form for it, English has none.</summary>
    private const string OfMonths = "of January, of February, of March, of April, of May, of June, of July, of August, of September, of October, of November, of December";

    // .NET wants an empty thirteenth month, and its weeks begin with Sunday.
    private static string[] Months(string names) => [.. names.Split(", "), string.Empty];

    private static string[] Days(string names) => names.Split(", ") is [.. var days, var sunday] ? [sunday, .. days] : [];
}
