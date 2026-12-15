using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Text with the colors of another program (ANSI codes), as a component: <c>UI.Ansi(output).InPane("git log")</c>.
/// Colors, bold and other effects and links are kept. Codes that move the cursor or clear the screen are left out.
/// </summary>
public sealed class AnsiText : UiBlock<AnsiText>
{
    private readonly Row _runs;

    /// <summary>Reads a text with ANSI codes.</summary>
    public AnsiText(string text) => _runs = Read(text ?? throw new ArgumentNullException(nameof(text)));

    /// <summary>The text with its styles, before it is broken into rows.</summary>
    internal Row Runs => _runs;

    private protected override List<Row> Layout(int width, UiTheme theme) => TextLayout.Wrap(_runs, width);

    private static Row Read(string text)
    {
        text = text.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n');
        var runs = new Row();
        UiStyle style = default;
        int start = 0, i = 0;

        void Flush(int end)
        {
            if (end > start) runs.Add(new TextSegment(Printable(text[start..end]), style));
        }

        while (i < text.Length)
        {
            if (text[i] != '\x1b')
            {
                i++;
                continue;
            }

            Flush(i);
            char kind = i + 1 < text.Length ? text[i + 1] : '\0';
            i += 2;
            if (kind == '[')
            {
                int from = i;
                while (i < text.Length && text[i] is < '@' or > '~') i++;
                if (i < text.Length && text[i] == 'm') style = Apply(style, text.AsSpan(from, i - from));
                i++;
            }
            else if (kind is ']' or 'P' or '_' or '^')
            {
                int from = i;
                while (i < text.Length && text[i] != '\a' && text[i] != '\x1b') i++;
                if (kind == ']' && text.AsSpan(from, i - from).StartsWith("8;"))
                {
                    string address = text[from..i][2..];
                    address = address[(address.IndexOf(';') + 1)..];
                    style = style.Link(address.Length == 0 ? null : address);
                }

                i += i < text.Length && text[i] == '\x1b' ? 2 : 1;
            }

            i = Math.Min(i, text.Length);
            start = i;
        }

        Flush(text.Length);
        return runs;
    }

    // Other control characters would move the cursor. A "\r" starts the row again: only the last text counts.
    private static string Printable(string text) =>
        text.AsSpan().ContainsAnyInRange('\0', '\x1f')
            ? string.Concat(text.Split('\n').Select((line, i) => (i > 0 ? "\n" : "")
                + string.Concat(line[(line.TrimEnd('\r').LastIndexOf('\r') + 1)..].Where(c => c >= ' ' || c == '\t'))))
            : text;

    private static UiStyle Apply(UiStyle style, ReadOnlySpan<char> codes)
    {
        Span<int> numbers = stackalloc int[32];
        int count = 0;
        foreach (Range part in codes.SplitAny(';', ':'))
        {
            if (count == numbers.Length) break;
            numbers[count++] = int.TryParse(codes[part], out int number) ? number : 0;
        }

        for (int i = 0; i < count; i++)
        {
            switch (numbers[i])
            {
                case 0: style = default(UiStyle).Link(style.LinkAddress); break;
                case 1: style = style.Bold(); break;
                case 2: style = style.Dim(); break;
                case 3: style = style.Italic(); break;
                case 4: style = style.Underline(); break;
                case 5: style = style.WithBlink(); break;
                case 7: style = style.Reverse(); break;
                case 9: style = style.Strike(); break;
                case 22: style = style.WithBold(false).WithDim(false); break;
                case 23: style = style.WithItalic(false); break;
                case 24: style = style.WithUnderline(false); break;
                case 25: style = style.WithBlink(false); break;
                case 27: style = style.WithReverse(false); break;
                case 29: style = style.WithStrike(false); break;
                case 53: style = style.WithOverline(); break;
                case 55: style = style.WithOverline(false); break;
                case >= 30 and <= 37: style = style.Color(UiColor.Ansi16((byte)(numbers[i] - 30))); break;
                case >= 90 and <= 97: style = style.Color(UiColor.Ansi16((byte)(numbers[i] - 82))); break;
                case 39: style = style.Color(UiColor.None); break;
                case >= 40 and <= 47: style = style.On(UiColor.Ansi16((byte)(numbers[i] - 40))); break;
                case >= 100 and <= 107: style = style.On(UiColor.Ansi16((byte)(numbers[i] - 92))); break;
                case 49: style = style.On(UiColor.None); break;
                case 38 or 48:
                    bool back = numbers[i] == 48;
                    UiColor color = UiColor.None;
                    if (i + 2 < count && numbers[i + 1] == 5)
                    {
                        color = UiColor.Ansi256((byte)numbers[i + 2]);
                        i += 2;
                    }
                    else if (i + 4 < count && numbers[i + 1] == 2)
                    {
                        color = UiColor.Rgb((byte)numbers[i + 2], (byte)numbers[i + 3], (byte)numbers[i + 4]);
                        i += 4;
                    }

                    style = back ? style.On(color) : style.Color(color);
                    break;
            }
        }

        return style;
    }
}
