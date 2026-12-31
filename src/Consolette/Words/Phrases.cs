using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>The words of one language, ready for use. It never changes, a new word makes a new one.</summary>
internal sealed class Phrases(string language, Dictionary<string, string> words, Func<long, int> form)
{
    private static volatile Phrases? _now;

    private DateTimeFormatInfo? _dates;

    /// <summary>The words of <see cref="UI.Language"/>, or null when everything is English as it stands in the source.</summary>
    public static Phrases? Now
    {
        get => Visitor.Now is { HasWords: true } person ? UI.Words.Of(person) : _now;
        set => _now = value;
    }

    /// <summary>The number of the last change that is in here.</summary>
    public int Change { get; init; }

    /// <summary>True when only some words of the English texts are other ones.</summary>
    public bool IsEnglish { get; } = language.Split('-')[0] == "en";

    /// <summary>The translation of a text, or null.</summary>
    public string? Find(string text) => words.TryGetValue(text, out string? said) ? said : null;

    /// <summary>
    /// Puts the values into a translation. {0} is a value, and {0|row|rows} is the word that fits to this number, in the
    /// order of the forms of the language.
    /// </summary>
    public string Fill(string text, SaidValue[] values)
    {
        var filled = new StringBuilder(text.Length + values.Length * 8);
        int at = 0;
        while (at < text.Length)
        {
            int open = text.IndexOf('{', at);
            int end = open < 0 ? -1 : text.IndexOf('}', open);
            if (end < 0) break;
            filled.Append(text, at, open - at);
            ReadOnlySpan<char> hole = text.AsSpan(open + 1, end - open - 1);
            int bar = hole.IndexOf('|');
            if (int.TryParse(bar < 0 ? hole : hole[..bar], NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number < values.Length)
            {
                if (bar < 0) filled.Append(values[number].Text);
                else filled.Append(Form(hole[(bar + 1)..], form(values[number].Amount)));
            }
            else
            {
                filled.Append(text, open, end - open + 1);
            }

            at = end + 1;
        }

        return filled.Append(text, at, text.Length - at).ToString();
    }

    /// <summary>The form with this number. A text with fewer forms than the language has uses its last one.</summary>
    private static ReadOnlySpan<char> Form(ReadOnlySpan<char> forms, int wanted)
    {
        for (int bar = forms.IndexOf('|'); bar >= 0 && wanted > 0; bar = forms.IndexOf('|'), wanted--) forms = forms[(bar + 1)..];
        int next = forms.IndexOf('|');
        return next < 0 ? forms : forms[..next];
    }

    /// <summary>"Ctrl+S" and "PgUp PgDn" with the names that stand on the keys of the language.</summary>
    public string KeyName(string key)
    {
        if (Find(key) is { } whole) return whole;
        if (key.AsSpan().IndexOfAny("+ /") < 0) return key;
        var name = new StringBuilder(key.Length + 6);
        int start = 0;
        for (int i = 0; i <= key.Length; i++)
        {
            if (i < key.Length && key[i] is not ('+' or ' ' or '/')) continue;
            string part = key[start..i];
            name.Append(Find(part) ?? part);
            if (i < key.Length) name.Append(key[i]);
            start = i + 1;
        }

        return name.ToString();
    }

    /// <summary>
    /// The names of the months and days. The languages bring their own ones, because a program with InvariantGlobalization
    /// knows only English.
    /// </summary>
    public DateTimeFormatInfo Dates => _dates ??= DateWords.Of(this);
}
