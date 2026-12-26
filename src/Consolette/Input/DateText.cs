using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Consolette;

/// <summary>Reads days and times the way people type them.</summary>
internal static class DateText
{
    /// <summary>What to say when the text is not a day.</summary>
    public static string Wanted => Said("Please type a date like 2026-12-28, or +3 for three days later");

    /// <summary>True for the types that <see cref="TryRead"/> reads.</summary>
    public static bool Knows(Type type) => type == typeof(DateOnly) || type == typeof(DateTime) || type == typeof(DateTimeOffset) || type == typeof(TimeOnly);

    /// <summary>The order that a field for this type expects, as a quiet example, or an empty text.</summary>
    public static string OrderOf(Type type) => type == typeof(DateOnly) ? Said("year-month-day") : type == typeof(DateTime) || type == typeof(DateTimeOffset) ? Said("year-month-day hour:minute") : string.Empty;

    /// <summary>
    /// Reads a day, a moment or a time. This is the only place that does it, so the same text is the same day in a text field, in a calendar, in a form, in a
    /// pipe and on the command line.
    /// </summary>
    public static bool TryRead(Type type, string text, [NotNullWhen(true)] out object? value)
    {
        text = text.Trim();
        value = null;
        if (type == typeof(TimeOnly))
        {
            if (TryTime(text, out TimeOnly time) || TimeOnly.TryParse(text, CultureInfo.InvariantCulture, out time)) value = time;
            return value is not null;
        }

        DateOnly today = DateOnly.FromDateTime(UI.Output.Clock.GetLocalNow().DateTime);
        DateTime moment = default;
        if (type == typeof(DateOnly))
        {
            if (TryDay(text, today, today, out DateOnly day)) value = day;
        }
        else if (TryMoment(text, today, today, out moment))
        {
            if (type == typeof(DateTime)) value = moment;
            else text = moment.ToString("s", CultureInfo.InvariantCulture); // the zone of this computer is added below
        }

        // Names of months and exact forms such as 2026-12-28T14:30:00Z. Numbers in another order are not guessed.
        if (value is null && HasClearOrder(text))
        {
            foreach (CultureInfo culture in (ReadOnlySpan<CultureInfo>)[CultureInfo.CurrentCulture, CultureInfo.InvariantCulture])
            {
                if (type == typeof(DateOnly) && DateOnly.TryParse(text, culture, out DateOnly day)) value = day;
                else if (type == typeof(DateTime) && DateTime.TryParse(text, culture, out moment)) value = moment;
                else if (type == typeof(DateTimeOffset) && DateTimeOffset.TryParse(text, culture, DateTimeStyles.AssumeLocal, out DateTimeOffset offset)) value = offset;
                if (value is not null) break;
            }
        }

        return value is not null;
    }

    /// <summary>Reads a day with or without a time behind it: "28.12.2026 14:30". A time alone belongs to the day <paramref name="from"/>.</summary>
    public static bool TryMoment(string text, DateOnly from, DateOnly today, out DateTime moment)
    {
        text = text.Trim();
        TimeOnly time = default;
        bool good = TryDay(text, from, today, out DateOnly day);
        // The day itself can have blanks: "28. 12. 2026 14:30".
        for (int gap = text.Length; !good && gap > 0 && (gap = text.LastIndexOfAny([' ', 'T'], gap - 1)) > 0;)
        {
            // "28 12" is not the 28th at twelve.
            good = (gap > 2 || text.Contains(':')) && TryTime(text[(gap + 1)..], out time) && TryDay(text[..gap], from, today, out day);
        }

        if (!good && text.Contains(':') && TryTime(text, out time)) (good, day) = (true, from);
        moment = good ? day.ToDateTime(time) : default;
        return good;
    }

    /// <summary>True when a month has a name, or when the year stands first.</summary>
    private static bool HasClearOrder(string text)
    {
        if (text.Length > 7 && text[4] == '-' && text.IndexOf('-', 5) > 0 && !text.AsSpan(0, 4).ContainsAnyExceptInRange('0', '9')) return true;
        int numbers = 0;
        while (numbers < text.Length && (char.IsAsciiDigit(text[numbers]) || text[numbers] is '.' or '/' or '-')) numbers++;
        if (text.AsSpan(0, numbers).TrimEnd('.').ContainsAny('.', '/', '-')) return false;
        int letters = 0;
        foreach (char c in text)
        {
            letters = char.IsLetter(c) ? letters + 1 : 0;
            if (letters == 3 || (letters > 0 && c > 0x7f)) return true;
        }

        return false;
    }

    /// <summary>What to say about "3/4/2026", which is one day in America and another one in Europe. Null for every other text.</summary>
    public static string? TwoDays(string text, DateOnly? from = null)
    {
        string day = text.Trim().Split(' ')[0];
        string[] parts = day.Split('/');
        if (parts.Length is not (2 or 3) || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int first) || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int second)
            || first is < 1 or > 12 || second is < 1 or > 12) return null;
        int year = from?.Year ?? UI.Output.Clock.GetLocalNow().Year;
        if (parts.Length == 3 && (parts[2].Length != 4 || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out year))) return null;
        string one = string.Create(CultureInfo.InvariantCulture, $"{year:0000}-{first:00}-{second:00}"), other = string.Create(CultureInfo.InvariantCulture, $"{year:0000}-{second:00}-{first:00}");
        return Said($"\"{day}\" can be two days. Please type {one} or {other}");
    }

    /// <summary>
    /// Reads "2026-12-28", "28.12.2026", "12-28", "28", "+3", "-2w", "+1m", "today" or "tomorrow". What is left out comes
    /// from <paramref name="from"/>. A text that can mean two different days, such as "3/4", is not read.
    /// </summary>
    public static bool TryDay(string text, DateOnly from, DateOnly today, out DateOnly day)
    {
        text = text.Trim().ToLowerInvariant();
        day = from;
        if (text.Length == 0) return false;
        int? away = text == "today" || text == Said("today") ? 0 : text == "tomorrow" || text == Said("tomorrow") ? 1 : text == "yesterday" || text == Said("yesterday") ? -1 : null;
        if (away is { } days)
        {
            day = Moved(today, days);
            return true;
        }

        if (text[0] is '+' or '-') return TryStep(text, from, out day);
        char sign = text.Contains('.') ? '.' : text.Contains('/') ? '/' : '-';
        string[] parts = text.Split(sign);
        if (sign == '.' && parts[^1].Length == 0) parts = parts[..^1]; // "28.12."
        if (parts.Length > 3) return false;
        var numbers = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Trim() is not { Length: > 0 and <= 8 } part || !int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i])) return false;
        }

        if (parts.Length == 1) return text.Length == 8 ? Is(numbers[0] / 10000, numbers[0] / 100 % 100, numbers[0] % 100, out day) : text.Length <= 2 && Is(from.Year, from.Month, numbers[0], out day);
        if (parts.Length == 3 && parts[0].Trim().Length == 4) return Is(numbers[0], numbers[1], numbers[2], out day);
        // "28.12.26" is clear, because the day stands first there. In "03-04-05" and "3/4/26" nobody knows it.
        if (parts.Length == 3 && sign == '.' && parts[2].Trim().Length == 2) numbers[2] = CultureInfo.InvariantCulture.Calendar.ToFourDigitYear(numbers[2]);
        else if (parts.Length == 3 && parts[2].Trim().Length != 4) return false;
        int year = parts.Length == 3 ? numbers[2] : from.Year;
        (int first, int second) = (numbers[0], numbers[1]);
        if (sign == '.') return Is(year, second, first, out day);
        // Without a year at the end it is the end of "2026-12-28".
        if (sign == '-' && parts.Length == 2) return parts[0].Trim().Length <= 2 && Is(year, first, second, out day);
        if (first > 12 || first == second) return Is(year, second, first, out day);
        return second > 12 && Is(year, first, second, out day);
    }

    private static bool Is(int year, int month, int number, out DateOnly day)
    {
        bool good = year is >= 1 and <= 9999 && month is >= 1 and <= 12 && number >= 1 && number <= DateTime.DaysInMonth(year, month);
        day = good ? new DateOnly(year, month, number) : default;
        return good;
    }

    /// <summary>"+3" are three days, "+2w" two weeks, "-1m" is one month back and "+1y" one year.</summary>
    private static bool TryStep(string text, DateOnly from, out DateOnly day)
    {
        day = from;
        char unit = text[^1];
        string digits = char.IsAsciiLetter(unit) ? text[1..^1] : text[1..];
        if (digits.Length > 5 || !int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out int count)) return false;
        if (text[0] == '-') count = -count;
        switch (unit)
        {
            case 'w': day = Moved(from, count * 7); return true;
            case 'm': day = Turned(from, count); return true;
            case 'y': day = Turned(from, count * 12); return true;
            default: day = Moved(from, count); return unit == 'd' || char.IsAsciiDigit(unit);
        }
    }

    /// <summary>So many days later. The calendar ends in the years 1 and 9999.</summary>
    public static DateOnly Moved(DateOnly day, int days) => DateOnly.FromDayNumber((int)Math.Clamp((long)day.DayNumber + days, 0, DateOnly.MaxValue.DayNumber));

    /// <summary>So many months later. The 31st becomes the last day of a shorter month.</summary>
    public static DateOnly Turned(DateOnly day, int months)
    {
        long at = Math.Clamp((day.Year - 1) * 12L + day.Month - 1 + months, 0, 9999 * 12 - 1);
        int year = (int)(at / 12) + 1, month = (int)(at % 12) + 1;
        return new DateOnly(year, month, Math.Min(day.Day, DateTime.DaysInMonth(year, month)));
    }

    /// <summary>" to " in the language of the library: " do ".</summary>
    private static string Between => Said("{0} to {1}").Replace("{0}", " ").Replace("{1}", " ").Replace("  ", " ");

    /// <summary>True for a day that is written completely, "28.12.2026" or "today", not only a part of it such as "28".</summary>
    public static bool TryWhole(string text, out DateOnly day)
    {
        DateOnly today = DateOnly.FromDateTime(UI.Output.Clock.GetLocalNow().DateTime);
        return TryDay(text, today, today, out day) && (char.IsLetter(text.Trim()[0]) || text.AsSpan().CountAny('.', '-', '/') >= 2);
    }

    /// <summary>Reads two days: "2027-01-11 2027-01-15", "2027-01-11..2027-01-15", "11 to 15" or "2027-01-11 +4".</summary>
    public static bool TryDays(string text, DateOnly from, DateOnly today, out DateOnly first, out DateOnly last)
    {
        string[] parts = text.ToLowerInvariant().Replace("..", " ").Replace(" to ", " ").Replace(Between, " ").Replace('–', ' ').Replace(" - ", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        first = last = from;
        if (parts.Length is 0 or > 2 || !TryDay(parts[0], from, today, out first)) return false;
        last = first;
        return parts.Length == 1 || TryDay(parts[1], first, today, out last);
    }

    /// <summary>Reads "14:30", "2:30 pm", "1430", "9" or "14:30:15".</summary>
    public static bool TryTime(string text, out TimeOnly time)
    {
        time = default;
        text = text.Trim().ToLowerInvariant();
        bool pm = text.EndsWith('p') || text.EndsWith("pm"), am = text.EndsWith('a') || text.EndsWith("am");
        if (pm || am) text = text.TrimEnd('m', 'p', 'a').TrimEnd();
        string[] parts = text.Split(':', '.');
        if (parts.Length == 1 && text.Length is 3 or 4 && !text.Contains(':') && !text.Contains('.')) parts = [text[..^2], text[^2..]];
        if (parts.Length is 0 or > 3) return false;
        var numbers = new int[3];
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length is 0 or > 2 || (i > 0 && parts[i].Length != 2) || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i])) return false;
        }

        if ((pm || am) && numbers[0] is < 1 or > 12) return false;
        if (pm || am) numbers[0] = numbers[0] % 12 + (pm ? 12 : 0);
        if (numbers[0] > 23 || numbers[1] > 59 || numbers[2] > 59) return false;
        time = new TimeOnly(numbers[0], numbers[1], numbers[2]);
        return true;
    }
}
