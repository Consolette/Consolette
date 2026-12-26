using System.Globalization;

namespace Consolette;

/// <summary>Asks for a text: <c>new TextBox("Name").Placeholder("Ann").Ask()</c>. The short way is <c>UI.Ask("Name")</c>.</summary>
public sealed class TextBox : WordPrompt<TextBox, string>
{
    private string? _required;

    /// <summary>Creates the question.</summary>
    public TextBox(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a text field that reads from <paramref name="reader"/>.</summary>
    public TextBox(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>The user has to type something.</summary>
    public TextBox Required(StyledLine? message = null)
    {
        _required = message.Or(Said("Please type something"));
        return this;
    }

    /// <summary>Shows the text in the colors of a language while it is typed: <c>.Language("sql")</c>. <see cref="CodeLanguages.All"/> has the names.</summary>
    public TextBox Language(string name)
    {
        Colors = new TypedColors(name);
        return this;
    }

    /// <summary>
    /// The text has a fixed form: # is a digit, ? a letter and * both. The user types only these, the field shows the rest:
    /// <c>.Pattern("+353 ## ### ####")</c>. A \ before one of the three signs makes it a normal one.
    /// </summary>
    public TextBox Pattern(string pattern)
    {
        Shape = new TypedPattern(pattern);
        Editor.Allows = Shape.Allows;
        return StartWith(Given.Start);
    }

    private protected override string Clean(string text) => Shape?.Typed(text) ?? text;

    private protected override string HowTo => Shape is null ? base.HowTo : Said($"Like {Shape.Example}.");

    private protected override bool TryParse(string text, out string answer, out string problem)
    {
        answer = text;
        problem = _required is not null && string.IsNullOrWhiteSpace(text) ? Said(_required)
            : text.Length > 0 && Shape is { } shape && !shape.IsWhole(Editor.Text) ? Said($"Please type all of it, like {shape.Example}") : string.Empty;
        return problem.Length == 0;
    }

    private protected override bool TryEmpty(out string answer, out string problem) => TryParse(string.Empty, out answer, out problem);

    private protected override string TextOf(string answer) => answer ?? string.Empty;
}

/// <summary>
/// Asks for a value that can be written as a text: a number, a date, a time, a GUID, an address or your own type with
/// <see cref="IParsable{TSelf}"/>. The short way is <c>UI.Ask&lt;int&gt;("Port")</c>.
/// </summary>
public sealed class TextBox<T> : WordPrompt<TextBox<T>, T> where T : IParsable<T>
{
    private string? _message;

    /// <summary>Creates the question.</summary>
    public TextBox(StyledLine? label = null, IInputReader? reader = null) : base(label, reader) => Editor.Break = " | "; // two pasted values are never one

    /// <summary>Creates a field that reads from <paramref name="reader"/>.</summary>
    public TextBox(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>Sets the message for a text that is not such a value. Without it the library finds simple words for the known types.</summary>
    public TextBox<T> WrongText(StyledLine message)
    {
        _message = message.Plain();
        return this;
    }

    private protected override bool TryParse(string text, out T answer, out string problem)
    {
        if (Answers.TryParse(text, out answer, out problem)) return true;
        problem = _message ?? problem;
        return false;
    }

    private protected override bool TryEmpty(out T answer, out string problem)
    {
        answer = default!;
        problem = _message ?? Answers.Wanted(typeof(T));
        return false;
    }

    private protected override string TextOf(T answer) => Answers.Text(answer);

    private protected override string QuietText => base.QuietText.Length > 0 || HasDefault ? base.QuietText : DateText.OrderOf(typeof(T));
}

/// <summary>Reads typed values and finds simple words for what is wrong.</summary>
internal static class Answers
{
    /// <summary>The names of the chosen things: "ham, corn", or the first three "and 4 more".</summary>
    public static Row Names(IEnumerable<string> names, int count, UiTheme theme)
    {
        if (count == 0) return RowKit.Of(Said("(nothing)"), theme.MutedStyle);
        int shown = count > 5 ? 3 : count;
        Row row = RowKit.Of(RowKit.Clean(string.Join(", ", names.Take(shown))), theme.AccentStyle.Bold(false));
        return shown == count ? row : row.Put(" " + Said($"and {count - shown:N0} more"), theme.MutedStyle);
    }

    /// <summary>Reads a value. Numbers and dates are read the same way in every question.</summary>
    public static bool TryParse<T>(string text, out T answer, out string problem) where T : IParsable<T>
    {
        if (UI.Values.Find(typeof(T)) is { CanRead: true }) return TryReadKnown(text, out answer, out problem);
        bool decimals = IsDecimal(typeof(T));
        if (decimals || IsWhole(typeof(T))) return NumberText.TryRead(text, decimals, IsPositive(typeof(T)), out answer, out problem);
        text = text.Trim();
        problem = string.Empty;
        CultureInfo own = CultureInfo.CurrentCulture, all = CultureInfo.InvariantCulture;
        if (DateText.Knows(typeof(T)))
        {
            if (DateText.TryRead(typeof(T), text, out object? moment)) return Is((T)moment, out answer);
            (answer, problem) = (default!, DateText.TwoDays(text) ?? Wanted(typeof(T)));
            return false;
        }

        if (typeof(T) == typeof(TimeSpan) && TryDuration(text, out TimeSpan time)) return Is((T)(object)time, out answer);
        if (typeof(T) == typeof(bool) && YesOrNo(text) is { } yes) return Is((T)(object)yes, out answer);
        if (T.TryParse(text, own, out answer!) || T.TryParse(text, all, out answer!)) return true;
        problem = Wanted(typeof(T));
        return false;

        static bool Is(T value, out T result)
        {
            result = value;
            return true;
        }
    }

    /// <summary>Reads a type that <c>UI.Values</c> or the command line knows. An empty problem means: no words for it.</summary>
    public static bool TryReadKnown<T>(string text, out T answer, out string problem)
    {
        answer = default!;
        problem = string.Empty;
        if (UI.Values.Find(typeof(T)) is { CanRead: true } kind)
        {
            if (!kind.TryRead(text, out object? own, out problem)) return Wrong(kind, ref problem);
            answer = (T)own!;
            return true;
        }

        if (!ValueText.Knows(typeof(T)))
            throw new InvalidOperationException($"Nobody said how a text becomes a {typeof(T).Name}. Use UI.Values.For<{typeof(T).Name}>().Read(text => …), or .Read(…) on the question.");
        if (!ValueText.TryRead(typeof(T), text, out object? value))
        {
            problem = Said($"Please type {ValueText.Expected(typeof(T))}");
            return false;
        }

        answer = (T)value!;
        return true;

        // The words of the program are better than those of an exception.
        static bool Wrong(ValueKind kind, ref string problem)
        {
            if (kind.Expected is { } expected) problem = Said($"Please type {expected}");
            return false;
        }
    }

    /// <summary>True for a type that <see cref="TryReadKnown"/> can read.</summary>
    public static bool CanRead<T>() => UI.Values.Find(typeof(T)) is { CanRead: true } || ValueText.Knows(typeof(T));

    /// <summary>All values of a type when they are known: of an enum, or of a type with <c>UI.Values.For&lt;T&gt;().OneOf(…)</c>.</summary>
    public static T[]? AllOf<T>()
    {
        if (UI.Values.Find(typeof(T)) is { HasChoices: true } kind) return [.. kind.Choices().Cast<T>()];
        Type type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        return type.IsEnum ? [.. EnumChoices.Named(type).Cast<T>()] : null;
    }

    /// <summary>"28.12.2026 14:30", "tomorrow 9:00" or only the day.</summary>
    private static bool TryMoment(string text, out DateTime moment)
    {
        int gap = text.IndexOf(' ');
        TimeOnly time = default;
        bool good = DateText.TryWhole(gap < 0 ? text : text[..gap], out DateOnly day) && (gap < 0 || DateText.TryTime(text[gap..], out time));
        moment = good ? day.ToDateTime(time) : default;
        return good;
    }

    /// <summary>Reads with a function of the program.</summary>
    public static bool TryReadWith<T>(Func<string, T> read, string text, out T answer, out string problem)
    {
        try
        {
            (answer, problem) = (read(text), string.Empty);
            return true;
        }
        catch (Exception e) when (e is FormatException or ArgumentException or OverflowException or KeyNotFoundException)
        {
            (answer, problem) = (default!, e.Message);
            return false;
        }
    }

    /// <summary>The value as people write it, so that it can be read again.</summary>
    public static string Text(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        _ when UI.Values.Of(value)?.Text(value) is { } own => own,
        bool yes => yes ? Said("yes") : Said("no"),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        DateTime time => time.ToString(time.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        TimeOnly time => time.ToString(time.Second == 0 ? "HH:mm" : "HH:mm:ss", CultureInfo.InvariantCulture),
        Enum name => EnumNames.Of(name),
        double or float or decimal or Half => NumberText.Write((IFormattable)value),
        IFormattable other => other.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>What the user should type for this type.</summary>
    public static string Wanted(Type type) =>
        UI.Values.Find(type)?.Expected is { } own ? Said($"Please type {own}")
        : IsWhole(type) ? Said("Please type a whole number")
        : IsDecimal(type) ? Said("Please type a number")
        : type == typeof(DateOnly) || type == typeof(DateTime) || type == typeof(DateTimeOffset) ? Said("Please type a date like 2026-12-28")
        : type == typeof(TimeOnly) ? Said("Please type a time like 14:30")
        : type == typeof(TimeSpan) ? Said("Please type a duration like 90s, 15m or 1h 30m")
        : type == typeof(bool) ? Said("Please type yes or no")
        : type == typeof(char) ? Said("Please type one character")
        : type == typeof(Guid) ? Said("Please type an ID like 0f8fad5b-d9cb-469f-a165-70867728950e")
        : type == typeof(string) ? Said("Please type something")
        : type.Name == "IPAddress" ? Said("Please type an IP address like 192.168.1.10")
        : Said($"Please type a value of the kind {type.Name}");

    /// <summary>"yes", "y", "true", "on" and "1", or the opposite of them. The words of <see cref="UI.Language"/> count too.</summary>
    public static bool? YesOrNo(string text) => text.Trim().ToLowerInvariant() switch
    {
        "y" or "yes" or "true" or "on" or "1" => true,
        "n" or "no" or "false" or "off" or "0" => false,
        var word when Phrases.Now is null || word.Length == 0 => null,
        var word when Is(word, Said("yes")) || word.Equals(Said("on"), StringComparison.OrdinalIgnoreCase) => true,
        var word when Is(word, Said("no")) || word.Equals(Said("off"), StringComparison.OrdinalIgnoreCase) => false,
        _ => null,
    };

    /// <summary>The whole word, or its first letter: "yes" and "y".</summary>
    private static bool Is(string typed, string word) =>
        typed.Equals(word, StringComparison.OrdinalIgnoreCase) || (typed.Length == 1 && word.StartsWith(typed, StringComparison.OrdinalIgnoreCase));

    private static bool IsWhole(Type type) => type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(sbyte)
        || type == typeof(Int128) || type == typeof(System.Numerics.BigInteger) || IsPositive(type);

    private static bool IsPositive(Type type) => type == typeof(byte) || type == typeof(ushort) || type == typeof(uint) || type == typeof(ulong) || type == typeof(UInt128);

    private static bool IsDecimal(Type type) => type == typeof(decimal) || type == typeof(double) || type == typeof(float) || type == typeof(Half);

    /// <summary>"90s", "15m", "1h 30m", "2d": one or more numbers with a unit.</summary>
    private static bool TryDuration(string text, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        int at = 0, parts = 0;
        while (at < text.Length)
        {
            while (at < text.Length && text[at] == ' ') at++;
            int start = at;
            while (at < text.Length && (char.IsAsciiDigit(text[at]) || text[at] is '.' or ',')) at++;
            if (!double.TryParse(text[start..at].Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number)) return false;
            while (at < text.Length && text[at] == ' ') at++;
            start = at;
            while (at < text.Length && char.IsAsciiLetter(text[at])) at++;
            double seconds = text[start..at].ToLowerInvariant() switch
            {
                "ms" => 0.001,
                "s" or "sec" or "second" or "seconds" => 1,
                "m" or "min" or "minute" or "minutes" => 60,
                "h" or "hour" or "hours" => 3600,
                "d" or "day" or "days" => 86400,
                _ => 0,
            };
            if (seconds == 0 || number * seconds > 1e11) return false;
            time += TimeSpan.FromSeconds(number * seconds);
            parts++;
        }

        return parts > 0;
    }
}
