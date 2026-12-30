using System.Globalization;

namespace Consolette;

/// <summary>
/// Reads the codes that programs write between their texts: colors, links, moves of the cursor. The one place that knows
/// how long such a code is and what its numbers mean.
/// </summary>
internal static class EscapeCodes
{
    /// <summary>
    /// The number of characters of the code at the start of a text that begins with ESC. <paramref name="complete"/> is false
    /// when the text stops before the end of the code.
    /// </summary>
    public static int Length(ReadOnlySpan<char> text, out bool complete)
    {
        int last = 1;
        switch (text.Length > 1 ? text[1] : '0')
        {
            case '[': // colors, moves of the cursor: up to a letter
                last = 2;
                while (last < text.Length && text[last] is < '@' or > '~') last++;
                break;
            case ']' or 'P' or '_' or '^' or 'X': // titles, links, pictures: they end with a bell or with ESC \
                last = 2;
                while (last < text.Length && text[last] is not ('\a' or '\x1b')) last++;
                if (last < text.Length && text[last] == '\x1b') last++;
                break;
            case >= ' ' and <= '/': // a set of characters: some signs and one more
                while (last < text.Length && text[last] is >= ' ' and <= '/') last++;
                break;
            case < ' ' or > '~': // ESC alone
                last = 0;
                break;
        }

        complete = last < text.Length;
        return Math.Min(last + 1, text.Length);
    }

    /// <summary>The style behind a code. Only colors, effects and links change it.</summary>
    public static UiStyle Apply(UiStyle style, ReadOnlySpan<char> code)
    {
        if (code.StartsWith("\x1b[") && code[^1] == 'm') return code[2] is >= '<' and <= '?' ? style : Look(style, code[2..^1]); // ESC[>4;1m is about keys
        if (!code.StartsWith("\x1b]8;")) return style;
        ReadOnlySpan<char> address = code[4..];
        if (address.IndexOfAny('\a', '\x1b') is >= 0 and var end) address = address[..end];
        address = address[(address.IndexOf(';') + 1)..];
        return style.Link(address.IsEmpty ? null : address.ToString());
    }

    /// <summary>The style behind numbers such as <c>1;38;5;208</c> or <c>4:3</c>. A link stays.</summary>
    private static UiStyle Look(UiStyle style, ReadOnlySpan<char> numbers)
    {
        for (int at = 0; at <= numbers.Length;)
        {
            // Numbers with ":" between them belong together. An unknown one never becomes another code.
            ReadOnlySpan<char> part = Next(numbers, ref at, ';');
            int inside = 0, code = Number(part, ref inside, ':');
            bool more = inside <= part.Length;
            switch (code)
            {
                case 0: style = default(UiStyle).Link(style.LinkAddress); break;
                case 1: style = style.Bold(); break;
                case 2: style = style.Dim(); break;
                case 3: style = style.Italic(); break;
                case 4: style = style.Underline(!more || Number(part, ref inside, ':') != 0); break;
                case 5: style = style.Blink(); break;
                case 7: style = style.Reverse(); break;
                case 9: style = style.Strike(); break;
                case 22: style = style.Bold(false).Dim(false); break;
                case 23: style = style.Italic(false); break;
                case 24: style = style.Underline(false); break;
                case 25: style = style.Blink(false); break;
                case 27: style = style.Reverse(false); break;
                case 29: style = style.Strike(false); break;
                case 53: style = style.Overline(); break;
                case 55: style = style.Overline(false); break;
                case >= 30 and <= 37: style = style.Color(UiColor.Ansi16((byte)(code - 30))); break;
                case >= 90 and <= 97: style = style.Color(UiColor.Ansi16((byte)(code - 82))); break;
                case 39: style = style.Color(UiColor.None); break;
                case >= 40 and <= 47: style = style.On(UiColor.Ansi16((byte)(code - 40))); break;
                case >= 100 and <= 107: style = style.On(UiColor.Ansi16((byte)(code - 92))); break;
                case 49: style = style.On(UiColor.None); break;
                case 38 or 48 or 58: // 58 is the color of an underline, which a style does not have
                    UiColor? color = more ? Color(part, ref inside, ':') : Color(numbers, ref at, ';');
                    if (code != 58 && color is { } found) style = code == 38 ? style.Color(found) : style.On(found);
                    break;
            }
        }

        return style;
    }

    /// <summary>"5;208" or "2;255;136;0". Null when something is missing.</summary>
    private static UiColor? Color(ReadOnlySpan<char> text, ref int at, char separator)
    {
        int kind = Number(text, ref at, separator);
        int left = 0;
        // Nobody needs more than four. To count all of them for every color would make a very long code slow.
        for (int next = at; left < 4 && next <= text.Length; left++) Next(text, ref next, separator);
        if (kind == 5 && left > 0) return UiColor.Ansi256(Byte(text, ref at, separator));
        if (kind == 2 && left > 2)
        {
            if (separator == ':' && left > 3) Number(text, ref at, separator); // the name of a color space
            return UiColor.Rgb(Byte(text, ref at, separator), Byte(text, ref at, separator), Byte(text, ref at, separator));
        }

        if (kind is 2 or 5) at = text.Length + 1; // a broken color: its rest is no code
        return null;
    }

    private static byte Byte(ReadOnlySpan<char> text, ref int at, char separator) => (byte)Math.Clamp(Number(text, ref at, separator), 0, 255);

    /// <summary>The next number. An empty place is 0, and -1 is something that is no number.</summary>
    private static int Number(ReadOnlySpan<char> text, ref int at, char separator)
    {
        ReadOnlySpan<char> part = Next(text, ref at, separator);
        return part.IsEmpty ? 0 : int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : -1;
    }

    /// <summary>The text up to the separator. Behind the last one <paramref name="at"/> is longer than the text.</summary>
    private static ReadOnlySpan<char> Next(ReadOnlySpan<char> text, ref int at, char separator)
    {
        if (at > text.Length) return default;
        ReadOnlySpan<char> rest = text[at..];
        int length = rest.IndexOf(separator);
        if (length < 0) length = rest.Length;
        at += length + 1;
        return rest[..length];
    }
}
