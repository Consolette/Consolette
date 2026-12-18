using System.Globalization;
using static Consolette.Grammar;

namespace Consolette;

/// <summary>
/// Gives code its colors. Every language is read once from left to right, without regular expressions. Code that is
/// not complete or not correct is no problem: what is not understood keeps the normal text color.
/// </summary>
internal sealed partial class Highlighter
{
    private const int DeepestHole = 12;

    private readonly string _text;
    private readonly CodePaint _paint;
    private readonly List<Row> _rows = [];
    private Row _row = [];
    private int _from, _to; // the part that is not written yet
    private CodePart _part;
    private int _lineFrom, _lineTo = -1; // the line that was looked at last

    private Highlighter(string text, CodePaint paint)
    {
        _text = text;
        _paint = paint;
    }

    /// <summary>One row for every line. The text must come from <see cref="CodeText.Clean"/>.</summary>
    public static List<Row> Rows(string text, CodeLanguage.Kind language, CodePaint paint)
    {
        if (text.Length == 0) return [];
        if (text[^1] == '\n') text = text[..^1];
        var reader = new Highlighter(text, paint);
        int end = text.Length;
        switch (language.Reader)
        {
            case CodeLanguage.Reader.Code: reader.Code(0, end, language.Words); break;
            case CodeLanguage.Reader.Shell: reader.Shell(0, end, language.Words); break;
            case CodeLanguage.Reader.Json: reader.Json(); break;
            case CodeLanguage.Reader.Xml: reader.Xml(); break;
            case CodeLanguage.Reader.Yaml: reader.Yaml(); break;
            case CodeLanguage.Reader.Diff: reader.Diff(); break;
            case CodeLanguage.Reader.Css: reader.Css(0, end); break;
            case CodeLanguage.Reader.Settings: reader.Settings(); break;
            case CodeLanguage.Reader.Docker: reader.Docker(language.Words); break;
            default: reader.Put(0, end, CodePart.Text); break;
        }

        reader.Flush();
        reader._rows.Add(reader._row);
        return reader._rows;
    }

    // ------------------------------------------------------------------ writing

    /// <summary>Adds the text between two places. Neighbours of the same kind become one part.</summary>
    private void Put(int from, int to, CodePart part)
    {
        // A sign that needs several characters, for example a picture, must stay in one part.
        if (part != _part && from == _to)
            while (from < to && GoesOn(from)) _to = ++from;
        if (to <= from) return;
        if (part == _part && from == _to)
        {
            _to = to;
            return;
        }

        Flush();
        (_from, _to, _part) = (from, to, part);
    }

    /// <summary>True when the character belongs to the one before it.</summary>
    private bool GoesOn(int i)
    {
        char c = _text[i];
        if (c < '\u0300' && (i == 0 || _text[i - 1] != '\u200d')) return false;
        return i > 0 && (char.IsLowSurrogate(c) || c == '\u200d' || _text[i - 1] == '\u200d'
            || char.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.SpacingCombiningMark);
    }

    private void Flush()
    {
        ReadOnlySpan<char> rest = _text.AsSpan(_from, _to - _from);
        UiStyle style = _paint[_part];
        while (true)
        {
            int line = rest.IndexOf('\n');
            if (line < 0) break;
            _row.Put(rest[..line].ToString(), style);
            _rows.Add(_row);
            _row = [];
            rest = rest[(line + 1)..];
        }

        _row.Put(rest.ToString(), style);
        _from = _to;
    }

    // ------------------------------------------------------------------ looking

    private bool At(int i, string sign) => sign.Length > 0 && _text.AsSpan(i).StartsWith(sign, StringComparison.Ordinal);

    /// <summary>The next place of a sign, or the end.</summary>
    private int Find(string sign, int from, int end)
    {
        int at = from < end ? _text.AsSpan(from, end - from).IndexOf(sign, StringComparison.Ordinal) : -1;
        return at < 0 ? end : from + at;
    }

    /// <summary>The end of the line. It is remembered, because a file can be one very long line.</summary>
    private int LineEnd(int from, int end)
    {
        if (from < _lineFrom || from > _lineTo)
        {
            int at = _text.IndexOf('\n', from);
            (_lineFrom, _lineTo) = (from, at < 0 ? _text.Length : at);
        }

        return Math.Min(_lineTo, end);
    }

    private static bool StartsName(char c) => char.IsLetter(c) || c == '_';

    private static bool InName(char c) => char.IsLetterOrDigit(c) || c == '_';

    private int NameEnd(int from, int end)
    {
        while (from < end && InName(_text[from])) from++;
        return from;
    }

    private int NumberEnd(int from, int end)
    {
        bool hex = from + 1 < end && _text[from] == '0' && _text[from + 1] is 'x' or 'X';
        while (from < end)
        {
            char c = _text[from];
            bool more = InName(c) || (c == '.' && from + 1 < end && char.IsAsciiDigit(_text[from + 1]))
                || (c is '+' or '-' && !hex && _text[from - 1] is 'e' or 'E');
            if (!more) break;
            from++;
        }

        return from;
    }

    /// <summary>The next character of the line that is not a space, or '\0'.</summary>
    private char After(int from, int end)
    {
        while (from < end && _text[from] == ' ') from++;
        return from < end ? _text[from] : '\0';
    }

    // ------------------------------------------------------------------ programming languages

    /// <summary>Reads code. In a hole of a string it stops at the "}" that closes the hole and returns its place.</summary>
    private int Code(int i, int end, Grammar grammar, int depth = 0)
    {
        Traits has = grammar.Has;
        int braces = 0;
        char before = '\0';                    // the last sign or letter that is not a space
        bool word = false, declares = false;   // the last part was a name; it was "class", "new" or something like it
        while (i < end)
        {
            char c = _text[i];
            if (c is ' ' or '\n')
            {
                int start = i;
                while (i < end && _text[i] is ' ' or '\n') i++;
                Put(start, i, CodePart.Text);
                continue;
            }

            if (depth > 0 && c == '{') braces++;
            if (depth > 0 && c == '}' && braces-- == 0) return i;

            int next = Skip(i, end, grammar, before, depth);
            if (next > i)
            {
                i = next;
                (before, word, declares) = ('"', false, false);
                continue;
            }

            if (char.IsAsciiDigit(c) || (c == '.' && !word && i + 1 < end && char.IsAsciiDigit(_text[i + 1])))
            {
                next = NumberEnd(i, end);
                Put(i, next, CodePart.Number);
                (before, word, declares) = ('0', false, false);
                i = next;
                continue;
            }

            if (StartsName(c))
            {
                next = NameEnd(i, end);
                CodePart part = Name(i, next, end, grammar, before, word, declares);
                if (part == CodePart.Function && (has & Traits.Rust) != 0 && next < end && _text[next] == '!') next++;
                Put(i, next, part);
                ReadOnlySpan<char> name = _text.AsSpan(i, next - i);
                declares = part == CodePart.Keyword && name is "class" or "struct" or "record" or "interface" or "enum" or "new" or "trait" or "type" or "extends" or "implements" or "namespace";
                word = part is not CodePart.Keyword;
                before = _text[next - 1];
                i = next;
                continue;
            }

            Put(i, i + 1, CodePart.Text);
            (before, word, declares) = (c, false, false);
            i++;
        }

        return end;
    }

    /// <summary>What a name is, from the words of the language and from the signs around it.</summary>
    private CodePart Name(int from, int to, int end, Grammar grammar, char before, bool word, bool declares)
    {
        ReadOnlySpan<char> name = _text.AsSpan(from, to - from);
        bool member = before == '.';
        if (!member)
        {
            if (grammar.Keywords.GetAlternateLookup<ReadOnlySpan<char>>().Contains(name)) return CodePart.Keyword;
            if (grammar.Types.GetAlternateLookup<ReadOnlySpan<char>>().Contains(name)) return CodePart.Type;
            if (grammar.Literals.GetAlternateLookup<ReadOnlySpan<char>>().Contains(name)) return CodePart.Literal;
        }

        if (declares) return CodePart.Type;
        char next = to < end ? _text[to] : '\0';
        if (next == '(' || (next == ' ' && grammar == Grammar.Sql && After(to, end) == '(' && !word)) return CodePart.Function;
        bool rust = (grammar.Has & Traits.Rust) != 0;
        if (rust && next == '!' && to + 1 < end && _text[to + 1] is '(' or '[' or '{') return CodePart.Function;
        if ((grammar.Has & Traits.CapitalTypes) == 0 || member || word || !char.IsUpper(name[0])) return CodePart.Text;

        // "Server api", "List<Server>", "Server?", "Console.Write", "Server[]" and ": Server" are types, "Name = 1" is not.
        next = After(to, end);
        return StartsName(next) || next is '<' or '.' or '?' or '[' or '>' || (rust && next == ':') || (before == ':' && next != ':') || before == '<'
            ? CodePart.Type
            : CodePart.Text;
    }

    /// <summary>Reads a comment, a string or another part that starts with a sign. Returns where it ends, or the same place.</summary>
    private int Skip(int i, int end, Grammar grammar, char before, int depth)
    {
        Traits has = grammar.Has;
        char c = _text[i];
        if (At(i, grammar.BlockStart)) // it can begin like the other one: "--" and "--[["
        {
            int close = Find(grammar.BlockEnd, i + grammar.BlockStart.Length, end);
            return Write(i, Math.Min(end, close + grammar.BlockEnd.Length), CodePart.Comment);
        }

        if (At(i, grammar.LineComment) || (At(i, grammar.OtherComment) && !At(i, "#["))) return Write(i, LineEnd(i, end), CodePart.Comment);
        if (c == grammar.VariableSign && i + 1 < end && StartsName(_text[i + 1])) return Write(i, NameEnd(i + 1, end), CodePart.Property);

        switch (c)
        {
            case '"' or '\'' when (has & Traits.TripleQuotes) != 0 && (c == '"' || (has & Traits.SingleQuotes) != 0) && i + 2 < end && _text[i + 1] == c && _text[i + 2] == c:
                return LongString(i, i, end, grammar, holes: 0, depth);
            case '"':
                return String(i, i + 1, '"', LineOrText(i, end, has), grammar, holes: false, depth);
            case '\'' when (has & Traits.SingleQuotes) != 0:
                return String(i, i + 1, '\'', LineOrText(i, end, has), grammar, holes: false, depth);
            case '\'' when (has & Traits.Characters) != 0:
                return Character(i, end, has);
            case '`' when (has & Traits.Backticks) != 0:
                return Template(i, end, grammar, depth);
            case '$' or '@' when (has & Traits.CSharpStrings) != 0:
                return CSharpString(i, end, grammar, depth);
            case '@' when (has & Traits.Decorators) != 0 && i + 1 < end && StartsName(_text[i + 1]):
            {
                int to = NameEnd(i + 1, end);
                while (to + 1 < end && _text[to] == '.' && StartsName(_text[to + 1])) to = NameEnd(to + 1, end);
                return Write(i, to, CodePart.Meta);
            }

            case ':' when (has & Traits.Symbols) != 0 && before != ':' && i + 1 < end && StartsName(_text[i + 1]):
                return Write(i, NameEnd(i + 1, end), CodePart.Literal);
            case '#' when (has & Traits.Directives) != 0 && After(LineStart(i), end) == '#':
                return Write(i, LineEnd(i, end), CodePart.Meta);
            case '#' when (has & Traits.Rust) != 0 && i + 1 < end && _text[i + 1] is '[' or '!':
                return Write(i, Math.Min(end, Find("]", i, LineEnd(i, end)) + 1), CodePart.Meta);
            case '/' when (has & Traits.Patterns) != 0 && before is '\0' or '(' or ',' or '=' or ':' or '[' or '!' or '&' or '|' or '?' or '{' or '}' or ';':
                return Pattern(i, end);
        }

        if (!StartsName(c)) return i;
        if ((has & Traits.PythonStrings) != 0)
        {
            int quote = i;
            while (quote < end && quote - i < 3 && _text[quote] is 'f' or 'F' or 'r' or 'R' or 'b' or 'B' or 'u' or 'U') quote++;
            if (quote < end && quote > i && _text[quote] is '"' or '\'')
            {
                bool holes = _text.AsSpan(i, quote - i).ContainsAny('f', 'F');
                char mark = _text[quote];
                if (quote + 2 < end && _text[quote + 1] == mark && _text[quote + 2] == mark) return LongString(i, quote, end, grammar, holes ? 1 : 0, depth);
                return String(i, quote + 1, mark, LineEnd(i, end), grammar, holes, depth);
            }
        }

        if ((has & Traits.Rust) != 0 && c is 'r' or 'b')
        {
            int at = i + 1;
            if (c == 'b' && at < end && _text[at] == 'r') at++;
            int signs = at;
            while (at < end && _text[at] == '#') at++;
            signs = at - signs;
            if (at < end && _text[at] == '"' && (signs > 0 || c == 'r'))
            {
                string close = "\"" + new string('#', signs);
                return Write(i, Math.Min(end, Find(close, at + 1, end) + close.Length), CodePart.String);
            }
        }

        return i;
    }

    private int Write(int from, int to, CodePart part)
    {
        Put(from, to, part);
        return to;
    }

    private int LineStart(int i) => _text.LastIndexOf('\n', Math.Max(0, i - 1)) is var at && at >= 0 && i > 0 ? at + 1 : 0;

    /// <summary>Strings end at the end of the line, but in SQL and Rust they can go over several lines.</summary>
    private int LineOrText(int i, int end, Traits has) => (has & (Traits.DoubledQuotes | Traits.Rust)) != 0 ? end : LineEnd(i, end);

    /// <summary>A string in one kind of quote. <paramref name="i"/> is the first character inside.</summary>
    private int String(int from, int i, char quote, int end, Grammar grammar, bool holes, int depth)
    {
        bool escapes = (grammar.Has & Traits.Escapes) != 0;
        while (i < end)
        {
            char c = _text[i];
            if (c == '\\' && escapes) i += 2;
            else if (c == quote)
            {
                i++;
                if ((grammar.Has & Traits.DoubledQuotes) == 0 || i >= end || _text[i] != quote) return Write(from, i, CodePart.String);
                i++;
            }
            else if (holes && c is '{' or '}' && i + 1 < end && _text[i + 1] == c) i += 2;
            else if (holes && c == '{' && depth < DeepestHole)
            {
                Put(from, i, CodePart.String);
                i = from = Hole(i, 1, end, grammar, depth);
            }
            else i++;
        }

        return Write(from, Math.Min(i, end), CodePart.String);
    }

    /// <summary>Code inside of a string, between its signs. Returns the place behind it.</summary>
    private int Hole(int from, int signs, int end, Grammar grammar, int depth)
    {
        Put(from, from + signs, CodePart.Sign);
        int close = Code(from + signs, end, grammar, depth + 1);
        int to = Math.Min(end, close);
        while (to < end && to < close + signs && _text[to] == '}') to++;
        return Write(close, to, CodePart.Sign);
    }

    /// <summary>A string between three or more quotes. <paramref name="holes"/> is the number of braces that start code, or 0.</summary>
    private int LongString(int from, int quotes, int end, Grammar grammar, int holes, int depth)
    {
        char quote = _text[quotes];
        int i = quotes;
        while (i < end && _text[i] == quote) i++;
        int count = grammar == Grammar.Python ? 3 : i - quotes;
        i = quotes + count;
        while (i < end)
        {
            char c = _text[i];
            if (c == quote)
            {
                int run = i;
                while (run < end && _text[run] == quote) run++;
                if (run - i >= count) return Write(from, grammar == Grammar.Python ? i + 3 : run, CodePart.String);
                i = run;
            }
            else if (c == '{' && holes > 0 && depth < DeepestHole)
            {
                int run = i;
                while (run < end && _text[run] == '{') run++;
                bool code = holes == 1 ? (run - i) % 2 == 1 : run - i >= holes;
                if (!code)
                {
                    i = run;
                    continue;
                }

                Put(from, run - holes, CodePart.String);
                i = from = Hole(run - holes, holes, end, grammar, depth);
            }
            else i++;
        }

        return Write(from, end, CodePart.String);
    }

    /// <summary>$"…", @"…", $@"…" and $$"""…""". Anything else that starts with these signs is not a string.</summary>
    private int CSharpString(int i, int end, Grammar grammar, int depth)
    {
        int at = i, dollars = 0;
        bool verbatim = false;
        for (; at < end && _text[at] is '$' or '@'; at++)
        {
            if (_text[at] == '$') dollars++;
            else verbatim = true;
        }

        if (at >= end || _text[at] != '"') return at < end && verbatim && StartsName(_text[at]) ? Write(i, NameEnd(at, end), CodePart.Text) : i;
        if (!verbatim && At(at, "\"\"\"")) return LongString(i, at, end, grammar, dollars, depth);
        if (!verbatim) return String(i, at + 1, '"', LineEnd(i, end), grammar, dollars > 0, depth);

        int from = i;
        for (i = at + 1; i < end;)
        {
            char c = _text[i];
            bool twice = i + 1 < end && _text[i + 1] == c;
            if (c == '"' && !twice) return Write(from, i + 1, CodePart.String);
            if (c == '{' && dollars > 0 && !twice && depth < DeepestHole)
            {
                Put(from, i, CodePart.String);
                i = from = Hole(i, 1, end, grammar, depth);
            }
            else i += c is '"' or '{' && twice ? 2 : 1;
        }

        return Write(from, end, CodePart.String);
    }

    /// <summary>'x' and '\n'. In Rust 'name is not a character but a lifetime.</summary>
    private int Character(int i, int end, Traits has)
    {
        int line = LineEnd(i, end), at = i + 1;
        if (at < line && _text[at] == '\\')
        {
            int close = Find("'", at + 2, line);
            if (close < line) return Write(i, close + 1, CodePart.String);
        }
        else if (at < line)
        {
            int close = at + CharacterWidth.NextCluster(_text.AsSpan(at), out _);
            if (close < line && _text[close] == '\'') return Write(i, close + 1, CodePart.String);
        }

        return (has & Traits.Rust) != 0 && at < line && StartsName(_text[at]) ? Write(i, NameEnd(at, line), CodePart.Meta) : i;
    }

    private int Template(int from, int end, Grammar grammar, int depth)
    {
        bool holes = (grammar.Has & Traits.Templates) != 0;
        for (int i = from + 1; i < end;)
        {
            char c = _text[i];
            if (c == '`') return Write(from, i + 1, CodePart.String);
            if (c == '\\' && holes) i += 2;
            else if (holes && c == '$' && i + 1 < end && _text[i + 1] == '{' && depth < DeepestHole)
            {
                Put(from, i, CodePart.String);
                Put(i, i + 1, CodePart.Sign);
                i = from = Hole(i + 1, 1, end, grammar, depth);
            }
            else i++;
        }

        return Write(from, end, CodePart.String);
    }

    /// <summary>/pattern/flags in JavaScript. Without a second "/" in the line it is a division.</summary>
    private int Pattern(int from, int end)
    {
        int line = LineEnd(from, end);
        bool group = false;
        for (int i = from + 1; i < line; i++)
        {
            char c = _text[i];
            if (c == '\\') i++;
            else if (c == '[') group = true;
            else if (c == ']') group = false;
            else if (c == '/' && !group) return Write(from, NameEnd(i + 1, line), CodePart.String);
        }

        return from;
    }
}
