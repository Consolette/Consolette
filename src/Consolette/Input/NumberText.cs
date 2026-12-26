using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>
/// Reads numbers the way people write them and paste them: "1,234.50", "1.234,50", "1 234,5" and "1e3". A text that is not clear is refused, so
/// no number is ever changed in silence.
/// </summary>
internal static class NumberText
{
    /// <summary>With more signs than this a very large or very small number keeps its exponent.</summary>
    private const int Longest = 40;

    /// <summary>The sign before the decimal places that the library writes.</summary>
    private static char Point => UI.Culture.NumberFormat.NumberDecimalSeparator == "," ? ',' : '.';

    /// <summary>True for everything that can stand in a number.</summary>
    public static bool IsPart(char c, bool decimals) => char.IsAsciiDigit(c) || c is '.' or ',' or '+' || IsMinus(c) || IsGap(c) || (decimals && c is 'e' or 'E');

    private static bool IsMinus(char c) => c is '-' or '\u2212';

    /// <summary>Stands only between thousands: a blank of any width, or the apostrophe of Switzerland.</summary>
    private static bool IsGap(char c) => c is ' ' or '\u00a0' or '\u2009' or '\u202f' or '\'' or '\u2019';

    /// <summary>Reads a number of any type.</summary>
    /// <param name="text">The typed text.</param>
    /// <param name="decimals">The type has decimal places.</param>
    /// <param name="positive">The type has no numbers below 0.</param>
    /// <param name="number">The number.</param>
    /// <param name="problem">What to say when it is none.</param>
    public static bool TryRead<T>(string text, bool decimals, bool positive, out T number, out string problem) where T : IParsable<T>
    {
        number = default!;
        if (!TryPlain(text, decimals, out string plain, out problem)) return false;
        bool good = T.TryParse(plain, CultureInfo.InvariantCulture, out number!) && IsFinite(number);
        if (!good && positive && plain[0] == '-') problem = Said("Please type a number that is not below 0");
        else if (decimals && plain.AsSpan().ContainsAnyInRange('1', '9') && (!good ? plain.Contains("E-") : IsZero(number))) problem = Said("This number is too small");
        else if (!good) problem = Said("This number is too big");
        else return true;
        return false;
    }

    private static bool IsFinite<T>(T number) => number switch
    {
        double one => double.IsFinite(one),
        float one => float.IsFinite(one),
        Half one => Half.IsFinite(one),
        _ => true,
    };

    private static bool IsZero<T>(T number) => number switch
    {
        double one => one == 0,
        float one => one == 0,
        decimal one => one == 0,
        Half one => one == Half.Zero,
        _ => false,
    };

    /// <summary>Brings a number into the form that every type can read: "-1234.5".</summary>
    public static bool TryPlain(string text, bool decimals, out string plain, out string problem)
    {
        (plain, problem) = (string.Empty, decimals ? Said("Please type a number") : Said("Please type a whole number"));
        ReadOnlySpan<char> rest = text.AsSpan().Trim();
        bool minus = rest.Length > 0 && IsMinus(rest[0]);
        if (minus || rest.StartsWith("+")) rest = rest[1..];

        int power = 0, e = decimals ? rest.IndexOfAny('e', 'E') : -1;
        if (e >= 0)
        {
            if (rest.Length - e > 6 || !int.TryParse(rest[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out power)) return false;
            rest = rest[..e];
        }

        if (!TryPoint(rest, decimals, out int point, ref problem)) return false;
        ReadOnlySpan<char> whole = point < 0 ? rest : rest[..point], places = point < 0 ? [] : rest[(point + 1)..];
        var digits = new StringBuilder(text.Length + 2);
        if (minus) digits.Append('-');
        if (!TryWhole(whole, digits) || whole.Length + places.Length == 0 || places.ContainsAnyExceptInRange('0', '9')) return false;
        if (!decimals && places.ContainsAnyExcept('0')) return false;
        if (whole.Length == 0) digits.Append('0');
        if (decimals && places.Length > 0) digits.Append('.').Append(places);
        plain = power == 0 ? digits.ToString() : Shifted(digits.ToString(), power);
        return true;
    }

    /// <summary>
    /// Finds the sign before the decimal places, or -1. With two kinds of signs it is the last one. A sign that comes more than once stands between
    /// thousands. Only "1,234" can be both. There <see cref="UI.Culture"/> decides, and when the computer of the user has another way it is refused.
    /// </summary>
    private static bool TryPoint(ReadOnlySpan<char> text, bool decimals, out int point, ref string problem)
    {
        point = text.LastIndexOfAny('.', ',');
        if (point < 0) return true;
        char sign = text[point];
        int first = text.IndexOfAny('.', ',');
        if (first != point)
        {
            if (text[first] == sign) point = -1; // "1.234.567", and when there is another sign between them no group has three digits
            return true;
        }

        if (!CanBeTwo(text, point)) return true;
        if (!IsGroup(sign, UI.Culture) && !IsGroup(sign, CultureInfo.CurrentCulture)) return true;
        if (!decimals || (!IsPoint(sign, UI.Culture) && !IsPoint(sign, CultureInfo.CurrentCulture)))
        {
            point = -1;
            return true;
        }

        ReadOnlySpan<char> whole = text[..point], places = text[(point + 1)..];
        problem = Said($"\"{text.ToString()}\" can be two numbers. Please type {$"{whole}{places}"} or {$"{whole}{Point}{places}0"}");
        return false;
    }

    private static bool CanBeTwo(ReadOnlySpan<char> text, int point) =>
        point is > 0 and <= 3 && text[0] != '0' && text.Length - point == 4 && !text[..point].ContainsAnyExceptInRange('0', '9');

    private static bool IsGroup(char sign, CultureInfo culture) => culture.NumberFormat.NumberGroupSeparator is [var one] && one == sign;

    private static bool IsPoint(char sign, CultureInfo culture) => culture.NumberFormat.NumberDecimalSeparator is [var one] && one == sign;

    /// <summary>Takes the digits before the decimal places. The signs between them must be the same ones and stand between thousands.</summary>
    private static bool TryWhole(ReadOnlySpan<char> text, StringBuilder digits)
    {
        int sign = text.IndexOfAnyExceptInRange('0', '9');
        if (sign < 0)
        {
            digits.Append(text);
            return true;
        }

        char between = text[sign];
        if (sign is 0 or > 3 || (between is not ('.' or ',') && !IsGap(between))) return false;
        // In India there are two digits between the signs, and three only at the end.
        int size = CultureInfo.CurrentCulture.NumberFormat.NumberGroupSizes is [3, 2, ..] || UI.Culture.NumberFormat.NumberGroupSizes is [3, 2, ..] ? 2 : 3;
        digits.Append(text[..sign]);
        for (int at = sign; at < text.Length;)
        {
            int next = text[(at + 1)..].IndexOf(between), count = next < 0 ? text.Length - at - 1 : next;
            ReadOnlySpan<char> group = text.Slice(at + 1, count);
            if ((count != 3 && (count != size || next < 0)) || group.ContainsAnyExceptInRange('0', '9')) return false;
            digits.Append(group);
            at += count + 1;
        }

        return true;
    }

    /// <summary>The number as text without an exponent, with the sign of <see cref="UI.Culture"/>.</summary>
    public static string Write(IFormattable number)
    {
        string text = number.ToString(null, CultureInfo.InvariantCulture);
        int e = text.IndexOf('E');
        if (e > 0 && int.TryParse(text.AsSpan(e + 1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int power)) text = Shifted(text[..e], power);
        return Point == ',' ? text.Replace('.', ',') : text;
    }

    /// <summary>The same for a field, so that <see cref="TryRead"/> gives this number again. One more 0 makes clear that 1.2340 is not 1234.</summary>
    public static string WriteForField(IFormattable number)
    {
        string text = Write(number);
        string problem = string.Empty;
        return TryPoint(text.AsSpan().TrimStart('-'), decimals: true, out _, ref problem) ? text : text + "0";
    }

    /// <summary>"1.5" and -3 is "0.0015". A number that gets too long keeps its exponent: "1.5E-300".</summary>
    private static string Shifted(string number, int power)
    {
        string sign = number.StartsWith('-') ? "-" : string.Empty, digits = number[sign.Length..];
        int point = digits.IndexOf('.');
        if (point < 0) point = digits.Length;
        else digits = digits.Remove(point, 1);
        point += power;
        if (point < -Longest || point > Longest) return string.Create(CultureInfo.InvariantCulture, $"{number}E{power}");
        if (point <= 0) return $"{sign}0.{new string('0', -point)}{digits}";
        return point >= digits.Length ? sign + digits.PadRight(point, '0') : $"{sign}{digits[..point]}.{digits[point..]}";
    }
}
