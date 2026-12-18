using System.Runtime.CompilerServices;
using System.Text;

namespace Consolette;

/// <summary>
/// Text with tags: <c>&lt;b&gt;bold&lt;/&gt;</c>, <c>&lt;red&gt;</c>, <c>&lt;bold #ff8800 on black&gt;</c>, <c>&lt;success&gt;</c>,
/// <c>&lt;link=https://example.com&gt;</c>, <c>&lt;gradient&gt;</c>. <c>&lt;/&gt;</c> ends the last tag.
/// What is not a known tag stays as it is, so a text like "List&lt;string&gt;" or "a &lt; b" never breaks anything.
/// <c>:rocket:</c> is a picture, see <see cref="Emoji"/>; <c>\:rocket:</c> is the text.
/// </summary>
internal static class Markup
{
    /// <summary>A piece of text and how it is painted. The colors are chosen when it is drawn, so a new theme changes them.</summary>
    internal readonly record struct Piece(string Text, Paint Paint);

    /// <summary>A tone of the theme, a fixed style on top of it, and perhaps a gradient.</summary>
    internal readonly record struct Paint(Tone Tone, UiStyle Style, string? Gradient)
    {
        public Row Row(string text, UiTheme theme, UiStyle under)
        {
            UiStyle style = Resolve(theme, under);
            if (Gradient is null) return RowKit.Of(text, style);
            return RowKit.Paint(text, Gradients.TryGetValue(Gradient, out Gradient? own) ? own : theme.Gradient, style);
        }

        public UiStyle Resolve(UiTheme theme, UiStyle under) =>
            Style.Over(Tone == Tone.Default ? under : Tone.Style(theme)).Over(under);
    }

    private static readonly Dictionary<string, Gradient> Gradients = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sunset"] = Consolette.Gradient.Sunset,
        ["ocean"] = Consolette.Gradient.Ocean,
        ["neon"] = Consolette.Gradient.Neon,
        ["forest"] = Consolette.Gradient.Forest,
        ["fire"] = Consolette.Gradient.Fire,
        ["rainbow"] = Consolette.Gradient.Rainbow,
        ["traffic"] = Consolette.Gradient.Traffic,
    };

    /// <summary>Reads the tags. <paramref name="literal"/> marks characters that are never part of a tag, or is null.</summary>
    public static List<Piece> Parse(string text, List<Range>? literal = null)
    {
        var pieces = new List<Piece>();
        var open = new Stack<Paint>();
        var plain = new StringBuilder();
        Paint paint = default;
        int next = 0; // the next literal range

        void Flush()
        {
            if (plain.Length == 0) return;
            pieces.Add(new Piece(plain.ToString(), paint));
            plain.Clear();
        }

        for (int i = 0; i < text.Length;)
        {
            while (literal is not null && next < literal.Count && literal[next].End.Value <= i) next++;
            if (literal is not null && next < literal.Count && literal[next].Start.Value <= i)
            {
                plain.Append(text, i, literal[next].End.Value - i);
                i = literal[next].End.Value;
                continue;
            }

            char c = text[i];
            // ":rocket:" is a picture. It never goes over a value that was put into the text.
            if (c == ':' && UI.Emoji && Emoji.At(text, i, literal is not null && next < literal.Count ? literal[next].Start.Value : text.Length) is { } emoji)
            {
                plain.Append(emoji.Picture);
                i += emoji.Length;
                continue;
            }

            if (c == '\\' && i + 1 < text.Length && (text[i + 1] is '<' or '\\' || (UI.Emoji && Emoji.At(text, i + 1, text.Length) is not null)))
            {
                plain.Append(text[i + 1]);
                i += 2;
                continue;
            }

            int end = c == '<' ? text.IndexOf('>', i + 1) : -1;
            // A tag never goes over a value that was put into the text.
            if (end > 0 && literal is not null && next < literal.Count && literal[next].Start.Value < end) end = -1;
            if (end > 0)
            {
                string tag = text[(i + 1)..end].Trim();
                if (tag.StartsWith('/') && open.Count > 0 && (tag.Length == 1 || TryTag(tag[1..].Trim(), default, out _)))
                {
                    Flush();
                    paint = open.Pop();
                    i = end + 1;
                    continue;
                }

                if (TryTag(tag, paint, out Paint inner))
                {
                    Flush();
                    open.Push(paint);
                    paint = inner;
                    i = end + 1;
                    continue;
                }
            }

            plain.Append(c);
            i++;
        }

        Flush();
        return pieces;
    }

    /// <summary>Reads "bold red on blue". False when one word is unknown: then it is not a tag.</summary>
    private static bool TryTag(string tag, Paint outer, out Paint paint)
    {
        paint = outer;
        if (tag.Length == 0) return false;
        Tone tone = outer.Tone;
        UiStyle style = outer.Style;
        string? gradient = outer.Gradient;
        bool background = false;
        foreach (string word in tag.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            string name = word.ToLowerInvariant();
            if (background)
            {
                if (!UiColor.TryParse(name, out UiColor back)) return false;
                style = style.On(back);
                background = false;
            }
            else if (name == "on") background = true;
            else if (name.StartsWith("link=", StringComparison.Ordinal)) style = style.Link(word[5..]).Underline();
            else if (name == "gradient") gradient = string.Empty;
            else if (name.StartsWith("gradient=", StringComparison.Ordinal) && Gradients.ContainsKey(name[9..])) gradient = name[9..];
            else if (ToneOf(name) is { } meaning) (tone, style, gradient) = (meaning, style.Color(UiColor.None), null);
            else if (Effect(name, style) is { } changed) style = changed;
            // A number alone is a color only next to other words: "<5>" is text.
            else if ((!char.IsAsciiDigit(name[0]) || tag.Contains(' ')) && UiColor.TryParse(name, out UiColor color)) (style, gradient) = (style.Color(color), null);
            else return false;
        }

        paint = new Paint(tone, style, gradient);
        return !background;
    }

    private static Tone? ToneOf(string name) => name switch
    {
        "accent" => Tone.Accent,
        "muted" => Tone.Muted,
        "success" or "ok" => Tone.Success,
        "warning" or "warn" => Tone.Warning,
        "error" => Tone.Error,
        "info" => Tone.Info,
        _ => null,
    };

    private static UiStyle? Effect(string name, UiStyle style) => name switch
    {
        "b" or "bold" => style.Bold(),
        "i" or "italic" => style.Italic(),
        "u" or "underline" => style.Underline(),
        "s" or "strike" => style.Strike(),
        "dim" => style.Dim(),
        "reverse" => style.Reverse(),
        "blink" => style.WithBlink(),
        _ => null,
    };
}

/// <summary>
/// Collects <c>$"&lt;b&gt;{name}&lt;/&gt; is ready"</c>: the tags of the text count, a value never does. A name such as
/// "&lt;red&gt;" is shown literally, so nothing has to be escaped.
/// </summary>
[InterpolatedStringHandler]
public ref struct MarkupText
{
    private readonly StringBuilder _text;
    private readonly List<Range> _values;

    /// <summary>Used by the compiler for <c>$"…"</c>.</summary>
    public MarkupText(int literalLength, int formattedCount)
    {
        _text = new StringBuilder(literalLength + formattedCount * 12);
        _values = new List<Range>(formattedCount);
    }

    /// <summary>Used by the compiler: the text between the values.</summary>
    public readonly void AppendLiteral(string text) => _text.Append(text);

    /// <summary>Used by the compiler: a value in the text. Tags in it stay normal text.</summary>
    public readonly void AppendFormatted<T>(T value) => Append(RowKit.Text(value));

    /// <summary>Used by the compiler: a value with a format.</summary>
    public readonly void AppendFormatted<T>(T value, string? format) => Append(
        value is IFormattable number && format is not null
            ? number.ToString(format, System.Globalization.CultureInfo.InvariantCulture)
            : RowKit.Text(value));

    /// <summary>Used by the compiler: a value with a width and a format.</summary>
    public readonly void AppendFormatted<T>(T value, int alignment, string? format = null)
    {
        string text = value is IFormattable number && format is not null
            ? number.ToString(format, System.Globalization.CultureInfo.InvariantCulture)
            : RowKit.Text(value);
        string space = RowKit.Space(Math.Abs(alignment) - CharacterWidth.Width(text));
        Append(alignment < 0 ? text + space : space + text);
    }

    private readonly void Append(string value)
    {
        int start = _text.Length;
        _text.Append(value);
        if (value.Length > 0) _values.Add(start.._text.Length);
    }

    internal readonly List<Markup.Piece> Pieces() => Markup.Parse(_text.ToString(), _values);
}
