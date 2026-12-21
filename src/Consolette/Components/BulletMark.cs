using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>Marks that count: "1." is 1. 2. 3., "a)" is a) b) c), "I." is I. II. III., and "1.1" has the numbers of all levels.</summary>
internal static class BulletMark
{
    private const string All = "1.1";

    /// <summary>True when the mark is another one for every item.</summary>
    public static bool Counts(string pattern) => Counter(pattern) >= 0;

    /// <summary>The mark of the item with this number. <paramref name="path"/> are the numbers of the levels above, "2.1.".</summary>
    public static string Text(string pattern, int number, string path)
    {
        int at = Counter(pattern);
        if (at < 0) return pattern;
        string digits = number.ToString(CultureInfo.InvariantCulture);
        if (pattern.AsSpan(at).StartsWith(All)) return pattern[..at] + path + digits + pattern[(at + All.Length)..];
        string text = pattern[at] switch
        {
            'a' => Letters(number, digits).ToLowerInvariant(),
            'A' => Letters(number, digits),
            'i' => Roman(number, digits).ToLowerInvariant(),
            'I' => Roman(number, digits),
            _ => digits,
        };
        return pattern[..at] + text + pattern[(at + 1)..];
    }

    /// <summary>The place that counts, or -1. A letter counts only when it stands alone, so "Tea" is only a word.</summary>
    private static int Counter(string pattern)
    {
        int digit = pattern.IndexOf('1');
        if (digit >= 0) return digit;
        int found = -1;
        for (int i = 0; i < pattern.Length; i++)
        {
            if (!char.IsLetterOrDigit(pattern[i])) continue;
            if (found >= 0 || pattern[i] is not ('a' or 'A' or 'i' or 'I')) return -1;
            found = i;
        }

        return found;
    }

    /// <summary>A to Z, then AA, AB and so on.</summary>
    private static string Letters(int number, string digits)
    {
        if (number < 1) return digits;
        string text = string.Empty;
        for (; number > 0; number = (number - 1) / 26) text = (char)('A' + (number - 1) % 26) + text;
        return text;
    }

    private static string Roman(int number, string digits)
    {
        if (number is < 1 or > 3999) return digits; // there are no signs for more
        ReadOnlySpan<int> values = [1000, 900, 500, 400, 100, 90, 50, 40, 10, 9, 5, 4, 1];
        string[] signs = ["M", "CM", "D", "CD", "C", "XC", "L", "XL", "X", "IX", "V", "IV", "I"];
        var text = new StringBuilder();
        for (int i = 0; i < values.Length; i++)
        {
            for (; number >= values[i]; number -= values[i]) text.Append(signs[i]);
        }

        return text.ToString();
    }
}
