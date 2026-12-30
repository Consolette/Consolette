using System.Globalization;

namespace Consolette.Cli;

/// <summary>How long something takes, as it is written on the command line.</summary>
internal static class Times
{
    /// <summary>90s, 5m or 1h30m. 1:30 is a minute and a half as on a kitchen timer, 1:30:00 has hours, and 90 are seconds as for "sleep".</summary>
    public static TimeSpan Read(string text)
    {
        text = text.Trim().ToLowerInvariant();
        string[] clock = text.Split(':');
        double? seconds = 0;
        if (clock.Length > 3) seconds = null;
        else if (clock.Length == 1 && Number(text) is null) seconds = WithUnits(text);
        else foreach (string part in clock) seconds = seconds * 60 + Number(part);
        return seconds is >= 0 and <= 1e10 ? TimeSpan.FromSeconds(seconds.Value) : throw new FormatException("write 90s, 5m, 1h30m or 1:30");
    }

    private static double? Number(ReadOnlySpan<char> text) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number) ? number : null;

    private static double? WithUnits(ReadOnlySpan<char> text)
    {
        double? seconds = text.Length > 0 ? 0 : null;
        while (text.Length > 0 && seconds is not null)
        {
            int unit = Math.Max(0, text.IndexOfAnyExceptInRange('.', '9'));
            int end = text[unit..].IndexOfAnyExceptInRange('a', 'z') is >= 0 and int more ? unit + more : text.Length;
            double? size = text[unit..end] switch { "ms" => 0.001, "s" => 1, "m" or "min" => 60, "h" => 3600, "d" => 86400, _ => null };
            seconds += Number(text[..unit]) * size;
            text = text[end..].TrimStart();
        }

        return seconds;
    }
}
