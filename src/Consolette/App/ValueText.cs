using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>Turns words that people type into values, and values into words. Works without reflection on members (AOT).</summary>
internal static class ValueText
{
    /// <summary>What stands for the value in the help: <c>--count &lt;number&gt;</c>.</summary>
    public static string NameOf(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(int) || type == typeof(long) || type == typeof(double) || type == typeof(decimal) || type == typeof(float) || type == typeof(short) || type == typeof(byte)) return "number";
        if (type == typeof(bool)) return "yes|no";
        if (type == typeof(DateTime) || type == typeof(DateOnly) || type == typeof(DateTimeOffset)) return "date";
        if (type == typeof(TimeOnly)) return "time";
        if (type == typeof(TimeSpan)) return "duration";
        if (type == typeof(FileInfo)) return "file";
        if (type == typeof(DirectoryInfo)) return "folder";
        if (type == typeof(Uri)) return "address";
        if (type == typeof(char)) return "letter";
        if (type == typeof(Guid)) return "id";
        if (type == typeof(UiColor)) return "color";
        return "text";
    }

    /// <summary>What a wrong value should have been.</summary>
    public static string Expected(Type type)
    {
        if (UI.Values.Find(type)?.Expected is { } own) return own;
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(int) || type == typeof(long) || type == typeof(short)) return "a whole number";
        if (type == typeof(byte)) return "a whole number from 0 to 255";
        return NameOf(type) switch
        {
            "number" => "a number",
            "yes|no" => "yes or no",
            "date" => "a date like 2027-03-31",
            "time" => "a time like 18:30",
            "duration" => "a duration like 90s, 5m or 1h30m",
            "address" => "an address like https://example.com",
            "letter" => "one letter",
            "color" => "a color like orange or #ff8800",
            "id" => "an id like 3f2504e0-4f89-41d3-9a0c-0305e82c3301",
            _ => "another text",
        };
    }

    /// <summary>The names of an enum as they are written on a command line: <c>DarkBlue</c> is <c>dark-blue</c>.</summary>
    public static string[]? Choices(Type type)
    {
        if (UI.Values.Find(type) is { HasChoices: true } own) return [.. own.Choices().Select(Answers.Text)];
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsEnum ? [.. Enum.GetNames(type).Select(Kebab)] : null;
    }

    /// <summary>True for the types that <see cref="TryRead"/> knows.</summary>
    public static bool Knows(Type type)
    {
        if (UI.Values.Find(type) is { CanRead: true }) return true;
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(string) || type.IsEnum || NameOf(type) != "text";
    }

    /// <summary>Reads one word.</summary>
    public static bool TryRead(Type type, string text, out object? value)
    {
        if (UI.Values.Find(type) is { CanRead: true } own) return own.TryRead(text, out value, out _);
        type = Nullable.GetUnderlyingType(type) ?? type;
        CultureInfo plain = CultureInfo.InvariantCulture;
        string trimmed = text.Trim();
        value = null;
        if (type == typeof(string)) value = text;
        else if (type == typeof(int)) value = int.TryParse(trimmed, NumberStyles.Integer, plain, out int i) ? i : null;
        else if (type == typeof(long)) value = long.TryParse(trimmed, NumberStyles.Integer, plain, out long l) ? l : null;
        else if (type == typeof(short)) value = short.TryParse(trimmed, NumberStyles.Integer, plain, out short s) ? s : null;
        else if (type == typeof(byte)) value = byte.TryParse(trimmed, NumberStyles.Integer, plain, out byte b) ? b : null;
        else if (type == typeof(double)) value = double.TryParse(trimmed, NumberStyles.Float, plain, out double d) && double.IsFinite(d) ? d : null;
        else if (type == typeof(float)) value = float.TryParse(trimmed, NumberStyles.Float, plain, out float f) && float.IsFinite(f) ? f : null;
        else if (type == typeof(decimal)) value = decimal.TryParse(trimmed, NumberStyles.Float, plain, out decimal m) ? m : null;
        else if (type == typeof(bool)) value = YesNo(trimmed);
        else if (type == typeof(char)) value = text.Length == 1 ? text[0] : null;
        else if (type == typeof(DateTime)) value = DateTime.TryParse(trimmed, plain, DateTimeStyles.None, out DateTime date) ? date : null;
        else if (type == typeof(DateTimeOffset)) value = DateTimeOffset.TryParse(trimmed, plain, DateTimeStyles.AssumeLocal, out DateTimeOffset moment) ? moment : null;
        else if (type == typeof(DateOnly)) value = DateOnly.TryParse(trimmed, plain, out DateOnly day) ? day : null;
        else if (type == typeof(TimeOnly)) value = TimeOnly.TryParse(trimmed, plain, out TimeOnly time) ? time : null;
        else if (type == typeof(TimeSpan)) value = Duration(trimmed);
        else if (type == typeof(UiColor)) value = UiColor.TryParse(trimmed, out UiColor color) ? (object)color : null;
        else if (type == typeof(Guid)) value = Guid.TryParse(trimmed, out Guid id) ? id : null;
        else if (type == typeof(Uri)) value = Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? address) ? address : null;
        else if (type == typeof(FileInfo)) value = trimmed.Length > 0 ? new FileInfo(Home(text)) : null;
        else if (type == typeof(DirectoryInfo)) value = trimmed.Length > 0 ? new DirectoryInfo(Home(text)) : null;
        else if (type.IsEnum)
        {
            string? name = Enum.GetNames(type).FirstOrDefault(n => Kebab(n).Equals(trimmed, StringComparison.OrdinalIgnoreCase) || n.Equals(trimmed, StringComparison.OrdinalIgnoreCase)
                || EnumNames.Of((Enum)Enum.Parse(type, n)).Equals(trimmed, StringComparison.OrdinalIgnoreCase));
            value = name is null ? null : Enum.Parse(type, name);
        }

        return value is not null;
    }

    /// <summary>A number of times from the environment: "3", but also "yes" and "no".</summary>
    public static bool TryCount(string text, out int count)
    {
        text = text.Trim();
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count)) return true;
        if (YesNo(text) is not bool yes) return false;
        count = yes ? 1 : 0;
        return true;
    }

    /// <summary>True for a value from <paramref name="least"/> to <paramref name="most"/>. Of a list every item must be there: <c>Between([1], [5])</c>.</summary>
    public static bool IsBetween<T>(T value, T least, T most)
    {
        if (value is not Array items || least is not Array from || most is not Array to)
            return Comparer<T>.Default.Compare(value, least) >= 0 && Comparer<T>.Default.Compare(value, most) <= 0;

        System.Collections.Comparer order = System.Collections.Comparer.DefaultInvariant;
        foreach (object? item in items)
        {
            foreach (object? low in from) if (order.Compare(item, low) < 0) return false;
            foreach (object? high in to) if (order.Compare(item, high) > 0) return false;
        }

        return true;
    }

    /// <summary>The value as somebody would type it.</summary>
    public static string Write(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        _ when UI.Values.Of(value)?.Text(value) is { } own => own,
        bool yes => yes ? "yes" : "no",
        DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime date => date.ToString(date.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        TimeSpan span => WriteDuration(span),
        Enum name => Kebab(name.ToString()),
        System.Collections.IEnumerable many => string.Join(", ", many.Cast<object?>().Select(Write)),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary><c>DarkBlue</c> → <c>dark-blue</c>.</summary>
    public static string Kebab(string name)
    {
        var text = new StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            bool starts = i > 0 && char.IsUpper(name[i]) && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && char.IsLower(name[i + 1])));
            if (starts && text[^1] != '-') text.Append('-');
            text.Append(name[i] == '_' ? '-' : char.ToLowerInvariant(name[i]));
        }

        return text.ToString();
    }

    /// <summary>"~/x" also works when the shell did not replace it, for example in <c>--file=~/x</c>.</summary>
    public static string Home(string path) => path == "~" || path.StartsWith("~/", StringComparison.Ordinal)
        ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + path[1..]
        : path;

    private static object? YesNo(string text) => text.ToLowerInvariant() switch
    {
        "yes" or "y" or "true" or "on" or "1" => true,
        "no" or "n" or "false" or "off" or "0" => false,
        _ => null,
    };

    // "90s", "1h30m", "2d", "250ms", "00:05:00"; a number alone has no unit and is not clear.
    private static TimeSpan? Duration(string text)
    {
        if (text.Contains(':')) return TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out TimeSpan clock) ? clock : null;
        TimeSpan sum = TimeSpan.Zero;
        int at = 0;
        while (at < text.Length)
        {
            int start = at;
            while (at < text.Length && (char.IsAsciiDigit(text[at]) || text[at] == '.')) at++;
            if (!double.TryParse(text.AsSpan(start, at - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number)) return null;
            int unit = at;
            while (at < text.Length && char.IsAsciiLetter(text[at])) at++;
            double? seconds = text[unit..at].ToLowerInvariant() switch { "ms" => 0.001, "s" => 1, "m" or "min" => 60, "h" => 3600, "d" => 86400, _ => null };
            if (seconds is null || number * seconds.Value > 1e10) return null;
            sum += TimeSpan.FromSeconds(number * seconds.Value);
            while (at < text.Length && text[at] == ' ') at++;
        }

        return at > 0 ? sum : null;
    }

    private static string WriteDuration(TimeSpan span)
    {
        if (span < TimeSpan.Zero) return span.ToString("c", CultureInfo.InvariantCulture);
        var parts = new StringBuilder();
        if (span.Days > 0) parts.Append(span.Days).Append('d');
        if (span.Hours > 0) parts.Append(span.Hours).Append('h');
        if (span.Minutes > 0) parts.Append(span.Minutes).Append('m');
        if (span.Seconds > 0) parts.Append(span.Seconds).Append('s');
        if (span.Milliseconds > 0) parts.Append(span.Milliseconds).Append("ms");
        return parts.Length == 0 ? "0s" : parts.ToString();
    }
}
