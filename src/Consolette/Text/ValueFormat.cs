using System.Globalization;

namespace Consolette;

/// <summary>
/// How numbers, dates, sizes and times become text. This is the only place that decides it, so a value looks the same
/// in a sentence, a table and a chart. The signs come from <see cref="UI.Culture"/>.
/// </summary>
internal static class ValueFormat
{
    /// <summary>More decimals than this say nothing to a reader. A smaller number is written like "1.2e-7".</summary>
    public const int MostDecimals = 6;

    private const string Tiny = "0.##e0";

    /// <summary>"#,0.0" with 0 to 6 decimals that are always there.</summary>
    private static readonly string[] Grouped = ["#,0", "#,0.0", "#,0.00", "#,0.000", "#,0.0000", "#,0.00000", "#,0.000000"];

    /// <summary>The same without the sign for thousands: numbers of a column stand below each other, that is enough.</summary>
    private static readonly string[] Fixed = ["0", "0.0", "0.00", "0.000", "0.0000", "0.00000", "0.000000"];

    private static CultureInfo Culture => UI.Culture;

    /// <summary>True when nobody chose a culture: then dates are written as 2027-03-31.</summary>
    private static bool IsNeutral => Culture.Name.Length == 0;

    // ------------------------------------------------------------------ numbers

    /// <summary>A number in a sentence: 12480 is "12,480", 41.5 is "41.5". Below 1 three real digits stay: 0.0042.</summary>
    public static string Number(double value)
    {
        double size = Math.Abs(value);
        if (!(size > 0 && size < 1)) return (value + 0.0).ToString("#,0.##", Culture);
        int decimals = 2 - Exponent(size);
        return decimals > MostDecimals ? value.ToString(Tiny, Culture) : value.ToString("0." + new string('#', decimals), Culture);
    }

    /// <summary>An exact number keeps up to two decimals as they were written: 12.50m is "12.50".</summary>
    public static string Number(decimal value)
    {
        int written = Math.Min((int)value.Scale, 2);
        if (value == 0 || Math.Abs(value) >= 1) return value.ToString(Grouped[written], Culture);
        string text = Number((double)value);
        int point = text.IndexOf(Culture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal);
        return point >= 0 && text.Length - point - 1 < written ? value.ToString(Grouped[written], Culture) : text;
    }

    /// <summary>
    /// The decimals that a number needs beside others in a column or a chart: one, and below 1 so many that two real
    /// digits stay. A whole column takes the largest answer.
    /// </summary>
    public static int Decimals(double value)
    {
        double size = Math.Abs(value);
        if (!(size > 0 && size < 1)) return 1;
        int decimals = 1 - Exponent(size);
        if (decimals > MostDecimals) return 1; // it is written like "1.2e-7" and must not make the others long
        while (decimals > 1 && Same(Math.Round(value, decimals - 1), value)) decimals--;
        return decimals;
    }

    /// <summary>The same for an exact number. 12.50m has two decimals, 4m has none.</summary>
    public static int Decimals(decimal value)
    {
        int written = Math.Min((int)value.Scale, 2);
        if (value == 0 || Math.Abs(value) >= 1) return written;
        return Math.Max(written, Decimals((double)value));
    }

    /// <summary>
    /// The decimals of a whole column. Beside large numbers a very small one is written alone with all its digits:
    /// 1234.00 and 0.0012, because 1234.0000 says more than anybody knows.
    /// </summary>
    public static int Together(int decimals, double largest) => decimals > 2 && largest >= 100 ? 2 : decimals;

    /// <summary>A number with this many decimals, or with more when it would lose its value.</summary>
    public static string Aligned(double value, int decimals, bool grouped = false)
    {
        double size = Math.Abs(value);
        if (size is > 0 and < 1 && Decimals(value) > decimals) return Number(value);
        if (size > 0 && size < 0.5 * Math.Pow(10, -decimals)) return value.ToString(Tiny, Culture);
        return (value + 0.0).ToString((grouped ? Grouped : Fixed)[decimals], Culture);
    }

    public static string Aligned(decimal value, int decimals) =>
        value is > -1 and < 1 && Decimals(value) > decimals ? Number(value) : value != 0 && Math.Round(value, decimals) == 0 ? ((double)value).ToString(Tiny, Culture) : value.ToString(Fixed[decimals], Culture);

    /// <summary>A share of 100: "12%", "0.4%". A very small part is "&lt;0.1%", never 0.</summary>
    public static string Percent(double part, double total, int decimals)
    {
        double value = Math.Max(0, part) / total * 100, least = Math.Pow(10, -decimals);
        return value > 0 && value < least / 2 ? "<" + least.ToString(Fixed[decimals], Culture) + "%" : value.ToString(Fixed[decimals], Culture) + "%";
    }

    /// <summary>The place of the first real digit: 0.0042 is -3.</summary>
    private static int Exponent(double size) => (int)Math.Floor(Math.Log10(size));

    // A float such as 0.1f is 0.10000000149 as a double.
    private static bool Same(double rounded, double value) => Math.Abs(rounded - value) <= Math.Abs(value) * 1e-6;

    // ------------------------------------------------------------------ dates and times

    /// <summary>2027-03-31, or the way of <see cref="UI.Culture"/>.</summary>
    public static string Day(DateOnly day) => day.ToString(IsNeutral ? "yyyy-MM-dd" : "d", Culture);

    /// <summary>2027-03-31 18:30, or the way of <see cref="UI.Culture"/>.</summary>
    public static string Minute(DateTime time) => time.ToString(IsNeutral ? "yyyy-MM-dd HH:mm" : "g", Culture);

    /// <summary>How long something takes, for reading: "34 ms", "4.2 s", "1 min 23 s", "2 h 5 min", "3 days 4 h".</summary>
    public static string Duration(TimeSpan time)
    {
        if (time < TimeSpan.Zero) return time == TimeSpan.MinValue ? "-" + Duration(TimeSpan.MaxValue) : "-" + Duration(-time);
        double seconds = time.TotalSeconds;
        if (seconds == 0) return "0 s";
        if (seconds < 0.001) return Number(time.TotalMicroseconds) + " µs";
        if (seconds < 0.9995) return time.TotalMilliseconds.ToString(seconds < 0.00995 ? "0.#" : "0", Culture) + " ms";
        if (seconds < 59.95) return seconds.ToString(seconds < 9.995 ? "0.##" : "0.#", Culture) + " s";
        long whole = (long)Math.Round(seconds);
        return whole switch
        {
            < 3600 => Two(whole / 60, "min", whole % 60, "s"),
            < 86400 => Two(whole / 3600, "h", whole % 3600 / 60, "min"),
            _ => Two(whole / 86400, whole < 2 * 86400 ? "day" : "days", whole % 86400 / 3600, "h"),
        };
    }

    private static string Two(long large, string largeUnit, long small, string smallUnit) =>
        small == 0 ? $"{large.ToString("#,0", Culture)} {largeUnit}" : $"{large.ToString("#,0", Culture)} {largeUnit} {small} {smallUnit}";

    // ------------------------------------------------------------------ amounts

    /// <summary>A large number for reading: 950, "12.4k", "3.1M".</summary>
    public static string Short(double value)
    {
        double size = Math.Abs(value);
        if (!double.IsFinite(value) || size < 999.95) return size < 1 ? Number(value) : value.ToString("0.#", Culture);
        ReadOnlySpan<string> signs = ["k", "M", "G", "T"];
        int unit = -1;
        while (size >= 999.95 && unit < signs.Length - 1)
        {
            size /= 1000;
            value /= 1000;
            unit++;
        }

        return value.ToString(size < 99.95 ? "0.#" : "#,0", Culture) + signs[unit];
    }

    /// <summary>
    /// An amount of money: "1,234.50 €", "$1,234.50". Signs such as $ and £ stand before the number, everything else behind.
    /// Without a sign the culture decides, and the neutral one writes only the number.
    /// </summary>
    public static string Money(decimal value, string sign)
    {
        sign = sign.Trim();
        if (sign.Length == 0) return value.ToString(IsNeutral ? "#,0.00" : "C", Culture);
        string number = Math.Abs(value).ToString("#,0.00", Culture), minus = value < 0 ? Culture.NumberFormat.NegativeSign : string.Empty;
        return sign is "$" or "£" or "¥" ? minus + sign + number : $"{minus}{number} {sign}";
    }

    // ------------------------------------------------------------------ formats

    /// <summary>
    /// A value in a format of .NET, or in one of our own: "bytes", "duration", "short", "money" and "money €".
    /// Null when the value has no formats.
    /// </summary>
    public static string? Of(object value, string format)
    {
        if (Own(value, format) is { } own) return own;
        return value is IFormattable known ? known.ToString(format, Culture) : null;
    }

    private static string? Own(object value, string format)
    {
        if (format.Length < 5 || !char.IsAsciiLetterLower(format[1])) return null; // "0.00", "N2" and "yyyy-MM-dd" are formats of .NET
        if (format == "duration") return value is TimeSpan time ? Duration(time) : value is IConvertible seconds && IsNumber(value) ? Duration(Seconds(seconds.ToDouble(null))) : null;
        if (!IsNumber(value)) return null;
        if (format == "bytes") return WorkText.Size(((IConvertible)value).ToDouble(null));
        if (format == "short") return Short(((IConvertible)value).ToDouble(null));
        if (!format.StartsWith("money", StringComparison.Ordinal) || (format.Length > 5 && format[5] != ' ')) return null;
        double amount = value is decimal ? 0 : ((IConvertible)value).ToDouble(null);
        return Math.Abs(amount) < 1e27 ? Money(value is decimal exact ? exact : (decimal)amount, format[5..]) : Number(amount);
    }

    private static TimeSpan Seconds(double seconds) =>
        !(Math.Abs(seconds) < TimeSpan.MaxValue.TotalSeconds) ? seconds < 0 ? TimeSpan.MinValue : TimeSpan.MaxValue : TimeSpan.FromSeconds(seconds);

    public static bool IsNumber(object? value) => value is double or float or decimal or int or long or short or byte or uint or ulong or ushort or sbyte;
}
