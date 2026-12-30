using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>The names that values have in JSON.</summary>
internal static class DataNames
{
    /// <summary>
    /// A title for people as a name for programs: "Free space" is freeSpace, and "CPU" is cpu. What is such a name already stays: user_id.
    /// Empty when the title has no letters.
    /// </summary>
    public static string Of(string title)
    {
        if (title.Length > 0 && char.IsLower(title[0]) && title.All(c => char.IsLetterOrDigit(c) || c == '_')) return title;
        var name = new StringBuilder(title.Length);
        int first = 0; // the length of the first word
        bool begins = true, any = false;
        foreach (Rune sign in title.EnumerateRunes())
        {
            if (sign.Value is '\'' or '’') continue; // "Who's there" has two words
            bool mark = any && Rune.GetUnicodeCategory(sign) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;
            any = mark || Rune.IsLetterOrDigit(sign);
            if (!any)
            {
                if (first == 0) first = name.Length;
                begins = true;
                continue;
            }

            name.Append(begins && first > 0 ? Rune.ToUpperInvariant(sign) : sign);
            begins = false;
        }

        if (first == 0) first = name.Length;
        for (int i = 0; i < first && char.IsUpper(name[i]); i++)
        {
            if (i > 0 && i + 1 < first && char.IsLower(name[i + 1])) break; // "IPAddress" has two words: ipAddress
            name[i] = char.ToLowerInvariant(name[i]);
        }

        return name.ToString();
    }

    /// <summary>The key of a dictionary. It is data and no title, so it stays as it is.</summary>
    public static string OfKey(object key) => key switch
    {
        string text => text,
        DateTime or DateTimeOffset or DateOnly or TimeOnly => ((IFormattable)key).ToString("O", CultureInfo.InvariantCulture),
        IFormattable other => other.ToString(null, CultureInfo.InvariantCulture),
        _ => key.ToString() ?? string.Empty,
    };

    /// <summary>A name that nobody has yet: with a number behind it when it is taken, and <paramref name="other"/> when it is empty.</summary>
    public static string Free(string name, HashSet<string> taken, string other)
    {
        if (name.Length == 0) name = other;
        string free = name;
        for (int i = 2; !taken.Add(free); i++) free = name + i.ToString(CultureInfo.InvariantCulture);
        return free;
    }

    /// <summary>True for what JSON takes as a number: 41.5 and -3e8, and not 007, +3 or 1,000.</summary>
    public static bool IsNumber(string text)
    {
        int at = text.StartsWith('-') ? 1 : 0, first = at;
        if (Digits() is not (> 0 and var whole) || (whole > 1 && text[first] == '0')) return false;
        if (at < text.Length && text[at] == '.')
        {
            at++;
            if (Digits() == 0) return false;
        }

        if (at < text.Length && text[at] is 'e' or 'E')
        {
            at++;
            if (at < text.Length && text[at] is '+' or '-') at++;
            if (Digits() == 0) return false;
        }

        return at == text.Length;

        int Digits()
        {
            int from = at;
            while (at < text.Length && char.IsAsciiDigit(text[at])) at++;
            return at - from;
        }
    }
}
