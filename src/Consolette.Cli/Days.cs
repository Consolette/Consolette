using System.Globalization;

namespace Consolette.Cli;

/// <summary>Days as they are written on the command line.</summary>
internal static class Days
{
    public const string Format = "yyyy-MM-dd";

    /// <summary>A day like 2026-12-24, else null.</summary>
    public static DateOnly? Find(string? text) =>
        DateOnly.TryParseExact(text?.Trim(), Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day) ? day : null;

    /// <summary>A day for an option: 2026-12-24, "today", or "+7" for in a week.</summary>
    public static DateOnly Read(string text)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        if (text.Equals("today", StringComparison.OrdinalIgnoreCase)) return today;
        if (text is ['+' or '-', .. { Length: > 0 and < 7 }] && int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int days)) return today.AddDays(days);
        return Find(text) ?? throw new FormatException("write 2026-12-24, today, or +7 for in a week");
    }

    public static string Write(DateOnly day, string format) => day.ToString(format, CultureInfo.InvariantCulture);
}
