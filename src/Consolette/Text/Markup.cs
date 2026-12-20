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

        /// <summary>This look on top of an outer one. A tone or a color takes the place of the color outside.</summary>
        public Paint On(Paint outer)
        {
            bool colored = Tone != Tone.Default || Style.Foreground.Kind != ColorKind.None;
            UiStyle under = Tone != Tone.Default ? outer.Style.Color(UiColor.None) : outer.Style;
            return new Paint(Tone != Tone.Default ? Tone : outer.Tone, Style.Over(under), Gradient ?? (colored ? null : outer.Gradient));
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

    /// <summary>A value that was put into the text. It is never read as a tag. A color, a tone or a style has a look.</summary>
    internal readonly record struct Literal(int Start, int End, Paint? Look);

    /// <summary>Reads the tags. <paramref name="values"/> are the places of the values, or null.</summary>
    public static List<Piece> Parse(string text, List<Literal>? values = null)
    {
        var pieces = new List<Piece>();
        var open = new Stack<Paint>();
        var plain = new StringBuilder();
        Paint paint = default;
        int next = 0, count = values?.Count ?? 0; // the next value
        int emoji = -1; // behind the last picture

        void Flush()
        {
            if (plain.Length == 0) return;
            pieces.Add(new Piece(plain.ToString(), paint));
            plain.Clear();
        }

        for (int i = 0; i < text.Length;)
        {
            while (next < count && values![next].End <= i) next++;
            if (next < count && values![next].Start <= i)
            {
                plain.Append(text, i, values[next].End - i);
                i = values[next].End;
                continue;
            }

            char c = text[i];
            int stop = next < count ? values![next].Start : text.Length; // where the next value begins
            // ":rocket:" is a picture. It never goes over a value that was put into the text.
            if (c == ':' && UI.Emoji && Emoji.At(text, i, stop, emoji) is { } found)
            {
                plain.Append(found.Picture);
                emoji = i += found.Length;
                continue;
            }

            // "\\<" is a "<". The first sign of a value has no such meaning.
            if (c == '\\' && i + 1 < stop && (text[i + 1] is '<' or '\\' || (UI.Emoji && Emoji.At(text, i + 1, stop) is not null)))
            {
                plain.Append(text[i + 1]);
                i += 2;
                continue;
            }

            if (c == '<' && Tag.At(text, i, values, next) is { } tag)
            {
                if (tag.IsEnd)
                {
                    if (open.Count > 0 && (tag.IsEmpty || tag.TryRead(default, out _)))
                    {
                        Flush();
                        paint = open.Pop();
                        i = tag.After;
                        continue;
                    }
                }
                else if (tag.TryRead(paint, out Paint inner))
                {
                    Flush();
                    open.Push(paint);
                    paint = inner;
                    i = tag.After;
                    continue;
                }
            }

            plain.Append(c);
            i++;
        }

        Flush();
        return pieces;
    }

    /// <summary>Reads words such as "bold success", for <see cref="TagNames"/>.</summary>
    public static bool TryWords(string words, out Paint paint) => new Tag(words, 0, words.Length, null, 0).TryRead(default, out paint);

    /// <summary>What stands between "&lt;" and "&gt;". Values can stand in it: a color, a tone or a style, and the address of a link.</summary>
    private readonly record struct Tag(string Text, int Start, int End, List<Literal>? Values, int Next)
    {
        public bool IsEnd { get; private init; }

        public bool IsEmpty => Start == End;

        public int After => End + 1;

        /// <summary>
        /// The tag that begins here, or null. "a &lt; b &gt; c" has none: a tag begins directly behind "&lt;" and ends directly before "&gt;".
        /// </summary>
        public static Tag? At(string text, int at, List<Literal>? values, int next)
        {
            int start = at + 1, count = values?.Count ?? 0;
            bool value = next < count && values![next].Start == start;
            if (start >= text.Length || (!value && !char.IsAsciiLetterOrDigit(text[start]) && text[start] is not ('/' or '#'))) return null;
            int end = start, seen = next;
            bool blank = false;
            while (end < text.Length)
            {
                if (seen < count && values![seen].Start == end)
                {
                    end = values[seen++].End;
                    blank = false;
                    continue;
                }

                char c = text[end];
                if (c == '>') break;
                if (c == '<') return null;
                blank = c == ' ';
                end++;
            }

            if (end == text.Length || blank) return null;
            bool isEnd = !value && text[start] == '/';
            return new Tag(text, isEnd ? start + 1 : start, end, values, next) { IsEnd = isEnd };
        }

        /// <summary>Reads "bold red on blue". False when one word is unknown: then it is not a tag.</summary>
        public bool TryRead(Paint outer, out Paint paint) => TryRead(Start, Next, outer, false, out paint);

        private bool TryRead(int at, int next, Paint outer, bool background, out Paint paint)
        {
            paint = outer;
            int count = Values?.Count ?? 0, words = 0;
            while (at < End)
            {
                if (Text[at] == ' ')
                {
                    at++;
                    continue;
                }

                words++;
                int from = at;
                bool value = next < count && Values![next].Start == at;
                while (at < End && Text[at] != ' ' && !(next < count && Values![next].Start == at)) at++;
                if (value || (next < count && at < End && Values![next].Start == at))
                {
                    // A value is a whole word, or all of the address behind "link=".
                    Literal found = Values![next++];
                    if (found.End < End && Text[found.End] != ' ') return false;
                    at = found.End;
                    if (value && found.Look is { } look)
                    {
                        if (background && look.Style.Foreground.Kind == ColorKind.None) return false; // only a color can be behind a text
                        paint = background ? paint with { Style = paint.Style.On(look.Style.Foreground) } : look.On(paint);
                    }
                    else if (!value && !background && IsLink(Text.AsSpan(from, found.Start - from))) paint = Linked(paint, Text[found.Start..found.End]);
                    else return false;
                    background = false;
                    continue;
                }

                string word = Text[from..at];
                if (!background && word.Length > 5 && IsLink(word.AsSpan(0, 5)))
                {
                    // A web address has no blanks, so more words can follow. In the path of a file blanks belong to it.
                    if (at < End && LinkAddress.IsWeb(word.AsSpan(5)) && TryRead(at, next, Linked(paint, word[5..]), false, out Paint more))
                    {
                        paint = more;
                        return true;
                    }

                    if (next < count && Values![next].Start < End) return false;
                    paint = Linked(paint, Text[(from + 5)..End]);
                    return true;
                }

                if (background)
                {
                    if (!UiColor.TryParse(word.ToLowerInvariant(), out UiColor back)) return false;
                    paint = paint with { Style = paint.Style.On(back) };
                    background = false;
                }
                else if (word.Equals("on", StringComparison.OrdinalIgnoreCase)) background = true;
                else if (words == 1 && at == End && word.Equals("link", StringComparison.OrdinalIgnoreCase)) return TryLinkText(ref paint);
                // A number alone is a color only next to other words: "<5>" is text.
                else if ((words == 1 && at == End && char.IsAsciiDigit(word[0])) || !TryWord(word, ref paint)) return false;
            }

            return words > 0 && !background;
        }

        /// <summary>"&lt;link&gt;https://example.com&lt;/&gt;": the text is the address.</summary>
        private bool TryLinkText(ref Paint paint)
        {
            if (IsEnd) return true;
            int end = After, next = Next, count = Values?.Count ?? 0;
            while (end < Text.Length)
            {
                if (next < count && Values![next].Start == end) end = Values[next++].End;
                else if (Text[end] == '<') break;
                else end++;
            }

            if (end == After || (end < Text.Length && (end + 1 == Text.Length || Text[end + 1] != '/'))) return false;
            paint = Linked(paint, Text[After..end]);
            return true;
        }

        private static bool IsLink(ReadOnlySpan<char> word) => word.Equals("link=", StringComparison.OrdinalIgnoreCase);

        private static Paint Linked(Paint paint, string address) => paint with { Style = paint.Style.Link(address).Underline() };
    }

    /// <summary>One word of a tag: a name of the user, a tone, an effect, a gradient or a color.</summary>
    private static bool TryWord(string word, ref Paint paint)
    {
        if (UI.Tags.Find(word) is { } own)
        {
            paint = own.On(paint);
            return true;
        }

        string name = word.ToLowerInvariant();
        if (name == "gradient") paint = paint with { Gradient = string.Empty };
        else if (name.StartsWith("gradient=", StringComparison.Ordinal) && Gradients.ContainsKey(name[9..])) paint = paint with { Gradient = name[9..] };
        else if (ToneOf(name) is { } meaning) paint = new Paint(meaning, default, null).On(paint);
        else if (Effect(name, paint.Style) is { } changed) paint = paint with { Style = changed };
        else if (UiColor.TryParse(name, out UiColor color)) paint = paint with { Style = paint.Style.Color(color), Gradient = null };
        else return false;
        return true;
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
    private readonly List<Markup.Literal> _values;

    /// <summary>Used by the compiler for <c>$"…"</c>.</summary>
    public MarkupText(int literalLength, int formattedCount)
    {
        _text = new StringBuilder(literalLength + formattedCount * 12);
        _values = new List<Markup.Literal>(formattedCount);
    }

    /// <summary>Used by the compiler: the text between the values.</summary>
    public readonly void AppendLiteral(string text) => _text.Append(RowKit.Clean(text));

    /// <summary>Used by the compiler: a value in the text. Tags in it stay normal text, and a color or a tone is a tag.</summary>
    public readonly void AppendFormatted<T>(T value) => Append(RowKit.Text(value), LookOf(value));

    /// <summary>Used by the compiler: a value with a format.</summary>
    public readonly void AppendFormatted<T>(T value, string? format) => Append(RowKit.Text(value, format), null);

    /// <summary>Used by the compiler: a value with a width and a format.</summary>
    public readonly void AppendFormatted<T>(T value, int alignment, string? format = null)
    {
        string text = RowKit.Text(value, format);
        string space = RowKit.Space(Math.Abs(alignment) - CharacterWidth.Width(text));
        Append(alignment < 0 ? text + space : space + text, null);
    }

    /// <summary>A color, a tone and a style can stand in a tag: <c>$"&lt;{color}&gt;hot&lt;/&gt;"</c>. A text never does.</summary>
    private static Markup.Paint? LookOf<T>(T value) => value switch
    {
        UiColor color => new Markup.Paint(Tone.Default, color, null),
        Tone tone => new Markup.Paint(tone, default, null),
        UiStyle style => new Markup.Paint(Tone.Default, style, null),
        _ => null,
    };

    private readonly void Append(string value, Markup.Paint? look)
    {
        int start = _text.Length;
        _text.Append(RowKit.Clean(value));
        if (_text.Length > start) _values.Add(new Markup.Literal(start, _text.Length, look));
    }

    internal readonly List<Markup.Piece> Pieces() => Markup.Parse(_text.ToString(), _values);
}
