namespace Consolette;

// The languages that are not made of words and brackets: data, documents, changes and the command line.
internal sealed partial class Highlighter
{
    // ------------------------------------------------------------------ JSON

    private void Json()
    {
        int end = _text.Length;
        for (int i = 0; i < end;)
        {
            char c = _text[i];
            if (c is '"' or '\'')
            {
                int close = i + 1, line = LineEnd(i, end);
                while (close < line && _text[close] != c) close += _text[close] == '\\' ? 2 : 1;
                close = Math.Min(line, close + 1);
                i = Write(i, close, After(close, end) == ':' ? CodePart.Property : CodePart.String);
            }
            else if (char.IsAsciiDigit(c) || (c == '-' && i + 1 < end && char.IsAsciiDigit(_text[i + 1]))) i = Write(i, NumberEnd(i + 1, end), CodePart.Number);
            else if (StartsName(c))
            {
                int to = NameEnd(i, end);
                i = Write(i, to, After(to, end) == ':' ? CodePart.Property : CodePart.Literal);
            }
            else if (At(i, "//")) i = Write(i, LineEnd(i, end), CodePart.Comment);
            else if (At(i, "/*")) i = Write(i, Math.Min(end, Find("*/", i + 2, end) + 2), CodePart.Comment);
            else i = Write(i, i + 1, c is ' ' or '\n' ? CodePart.Text : CodePart.Sign);
        }
    }

    // ------------------------------------------------------------------ XML and HTML

    private void Xml()
    {
        int end = _text.Length;
        for (int i = 0; i < end;)
        {
            if (_text[i] == '&')
            {
                int to = NameEnd(i + 1 < end && _text[i + 1] == '#' ? i + 2 : i + 1, end);
                i = to < end && _text[to] == ';' && to > i + 1 ? Write(i, to + 1, CodePart.Number) : Write(i, i + 1, CodePart.Text);
            }
            else if (_text[i] != '<')
            {
                int to = _text.AsSpan(i).IndexOfAny('<', '&');
                i = Write(i, to < 0 ? end : i + to, CodePart.Text);
            }
            else if (At(i, "<!--")) i = Write(i, Math.Min(end, Find("-->", i, end) + 3), CodePart.Comment);
            else if (At(i, "<![CDATA["))
            {
                int close = Find("]]>", i, end);
                Put(i, i + 9, CodePart.Sign);
                Put(i + 9, close, CodePart.String);
                i = Write(close, Math.Min(end, close + 3), CodePart.Sign);
            }
            else i = Tag(i, end);
        }
    }

    /// <summary>Reads one tag. "a &lt; b" is not a tag.</summary>
    private int Tag(int i, int end)
    {
        int name = i + 1;
        while (name < end && _text[name] is '/' or '?' or '!') name++;
        if (name >= end || !StartsName(_text[name])) return Write(i, name, CodePart.Text);

        int start = i;
        Put(i, name, CodePart.Sign);
        i = TagNameEnd(name, end);
        ReadOnlySpan<char> tag = _text.AsSpan(name, i - name);
        Put(name, i, CodePart.Keyword);
        while (i < end && _text[i] != '>')
        {
            char c = _text[i];
            if (c is '"' or '\'')
            {
                int close = _text.IndexOf(c, i + 1);
                i = Write(i, close < 0 ? end : close + 1, CodePart.String);
            }
            else if (StartsName(c)) i = Write(i, TagNameEnd(i, end), CodePart.Property);
            else i = Write(i, i + 1, c is ' ' or '\n' ? CodePart.Text : CodePart.Sign);
        }

        if (i >= end) return end;
        Put(i, i + 1, CodePart.Sign);
        i++;

        // The code inside of <script> and <style> has the colors of its language.
        if (_text[start + 1] == '/' || _text[i - 2] == '/') return i;
        bool script = tag.Equals("script", StringComparison.OrdinalIgnoreCase);
        if (!script && !tag.Equals("style", StringComparison.OrdinalIgnoreCase)) return i;
        int last = _text.IndexOf(script ? "</script" : "</style", i, StringComparison.OrdinalIgnoreCase);
        if (last < 0) last = end;
        return script ? Code(i, last, Grammar.JavaScript) : Css(i, last);
    }

    private int TagNameEnd(int i, int end)
    {
        while (i < end && (InName(_text[i]) || _text[i] is ':' or '-' or '.')) i++;
        return i;
    }

    // ------------------------------------------------------------------ YAML

    private void Yaml()
    {
        int end = _text.Length, block = -1; // the indentation of a key with "|" or ">": deeper lines are its text
        for (int line = 0; line <= end;)
        {
            int to = LineEnd(line, end), i = line;
            while (i < to && _text[i] == ' ') i++;
            Put(line, i, CodePart.Text);
            int indent = i - line;
            if (block >= 0 && (i == to || indent > block)) Put(i, to, CodePart.String);
            else
            {
                block = -1;
                if (_text.AsSpan(i, to - i) is "---" or "...") i = Write(i, to, CodePart.Place);
                while (i < to && _text[i] is '-' or '?' && (i + 1 == to || _text[i + 1] == ' '))
                {
                    i = Write(i, i + 1, CodePart.Sign);
                    while (i < to && _text[i] == ' ') i = Write(i, i + 1, CodePart.Text);
                    indent = i - line;
                }

                int key = YamlKeyEnd(i, to);
                if (key > i)
                {
                    Put(i, key, CodePart.Property);
                    i = Write(key, key + 1, CodePart.Sign);
                }

                if (YamlValue(i, to)) block = indent;
            }

            Put(to, Math.Min(end, to + 1), CodePart.Text);
            line = to + 1;
        }
    }

    /// <summary>The place of the ":" behind a key, or the start when the line has no key.</summary>
    private int YamlKeyEnd(int from, int to)
    {
        if (from >= to || _text[from] is '#' or '[' or '{') return from;
        int i = from;
        if (_text[i] is '"' or '\'')
        {
            int close = _text.IndexOf(_text[i], i + 1, to - i - 1);
            if (close < 0) return from;
            i = close + 1;
        }

        for (; i < to; i++)
        {
            if (_text[i] == ':' && (i + 1 == to || _text[i + 1] == ' ')) return i;
            if (_text[i] == '#' && i > from && _text[i - 1] == ' ') return from;
        }

        return from;
    }

    /// <summary>Reads what stands behind a key. True when the text follows in the next lines.</summary>
    private bool YamlValue(int i, int to)
    {
        while (i < to)
        {
            char c = _text[i];
            if (c == ' ') i = Write(i, i + 1, CodePart.Text);
            else if (c == '#' && _text[Math.Max(0, i - 1)] is ' ' or '\n' or '#') i = Write(i, to, CodePart.Comment);
            else if (c is '|' or '>')
            {
                Put(i, to, CodePart.Sign);
                return true;
            }
            else if (c is '"' or '\'')
            {
                int close = i + 1;
                while (close < to && _text[close] != c) close += _text[close] == '\\' && c == '"' ? 2 : 1;
                close = Math.Min(to, close + 1);
                i = Write(i, close, After(close, to) == ':' ? CodePart.Property : CodePart.String);
            }
            else if (c is '[' or ']' or '{' or '}' or ',' or ':') i = Write(i, i + 1, CodePart.Sign);
            else
            {
                int close = i + 1;
                while (close < to && _text[close] is not (',' or ']' or '}') && !(_text[close] == ' ' && close + 1 < to && _text[close + 1] == '#')
                    && !(_text[close] == ':' && (close + 1 == to || _text[close + 1] == ' '))) close++;
                bool key = close < to && _text[close] == ':';
                i = Write(i, close, key ? CodePart.Property : Plain(_text.AsSpan(i, close - i).TrimEnd()));
                if (key) i = Write(i, i + 1, CodePart.Sign);
            }
        }

        return false;
    }

    /// <summary>A value without quotes: a number, a word such as true, a reference or a text.</summary>
    private static CodePart Plain(ReadOnlySpan<char> value)
    {
        if (value is "true" or "false" or "null" or "yes" or "no" or "on" or "off" or "True" or "False" or "~") return CodePart.Literal;
        if (value.Length > 0 && value[0] is '&' or '*' or '!') return CodePart.Meta;
        return double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _) ? CodePart.Number : CodePart.String;
    }

    // ------------------------------------------------------------------ changes

    private void Diff()
    {
        int end = _text.Length;
        for (int line = 0; line <= end;)
        {
            int to = Math.Min(end, LineEnd(line, end) + 1);
            CodePart part = line >= end ? CodePart.Text : _text[line] switch
            {
                '+' => At(line, "+++ ") ? CodePart.Function : CodePart.Added,
                '-' => At(line, "--- ") ? CodePart.Function : CodePart.Removed,
                '@' => CodePart.Place,
                ' ' or '\n' => CodePart.Text,
                _ => CodePart.Comment,
            };
            Put(line, to, part);
            line = LineEnd(line, end) + 1;
        }
    }

    // ------------------------------------------------------------------ the command line

    /// <summary>Reads commands: the first word of each is the command, words with "-" are options.</summary>
    private int Shell(int i, int end, Grammar grammar, int depth = 0)
    {
        bool power = grammar == Grammar.PowerShell, command = true;
        int open = 0;
        while (i < end)
        {
            char c = _text[i];
            char before = i > 0 ? _text[i - 1] : '\n';
            if (c == '\n')
            {
                i = Write(i, i + 1, CodePart.Text);
                command |= before != '\\'; // behind a "\" the same command goes on
            }
            else if (c == ' ') i = Write(i, i + 1, CodePart.Text);
            else if (depth > 0 && c == ')' && open-- == 0) return i;
            else if (At(i, grammar.BlockStart)) i = Write(i, Math.Min(end, Find(grammar.BlockEnd, i, end) + 2), CodePart.Comment);
            else if (c == '#' && before is ' ' or '\n' or ';' or '(') i = Write(i, LineEnd(i, end), CodePart.Comment);
            else if (command && before == '\n' && c is '$' or '>' && i + 1 < end && _text[i + 1] == ' ') i = Write(i, i + 1, CodePart.Comment); // the "$ " of an example
            else if (c is '"' or '\'')
            {
                i = ShellString(i, end, grammar, depth);
                command = false;
            }
            else if (power && c == '@' && i + 1 < end && _text[i + 1] is '"' or '\'')
            {
                i = Write(i, Math.Min(end, Find("\n" + _text[i + 1] + "@", i, end) + 3), CodePart.String);
                command = false;
            }
            else if (c == '$')
            {
                i = Variable(i, end, grammar, depth);
                command = false;
            }
            else if (power && c == '[' && i + 1 < end && StartsName(_text[i + 1]))
            {
                int to = i + 1;
                while (to < end && (InName(_text[to]) || _text[to] == '.')) to++;
                i = Write(i, i + 1, CodePart.Sign);
                i = Write(i, to, CodePart.Type);
            }
            else if (char.IsAsciiDigit(c) && !InName(before))
            {
                int to = NumberEnd(i, end);
                i = Write(i, to, to < end && _text[to] is '-' or '/' or ':' ? CodePart.Text : CodePart.Number);
                command = false;
            }
            else if (c == '-' && before is ' ' or '\n' or '(' && i + 1 < end && (StartsName(_text[i + 1]) || _text[i + 1] == '-'))
            {
                int to = i + 1;
                while (to < end && (InName(_text[to]) || _text[to] == '-')) to++;
                i = Write(i, to, CodePart.Meta);
            }
            else if (StartsName(c) || c is '.' or '/' or '~')
            {
                int to = i + 1;
                while (to < end && (InName(_text[to]) || _text[to] is '-' or '.' or '/' or '~' or '+' or ':')) to++;
                ReadOnlySpan<char> word = _text.AsSpan(i, to - i);
                CodePart part = CodePart.Text;
                bool sets = !power && to < end && _text[to] == '=' && command;
                if (sets) part = CodePart.Property;
                else if (grammar.Keywords.GetAlternateLookup<ReadOnlySpan<char>>().Contains(word) && (command || power || word is "in")) part = CodePart.Keyword;
                else if (command) part = CodePart.Function;
                i = Write(i, to, part);
                command = part == CodePart.Keyword ? word is not ("in" or "case" or "for" or "function" or "export" or "local" or "readonly") : false;
            }
            else
            {
                if (depth > 0 && c == '(') open++;
                i = Write(i, i + 1, CodePart.Sign);
                if (c != '\\') command = c is '|' or '&' or ';' or '(' or '{' or '`' or '!' || (power && c is '=' or '}') || (!power && c == '}');
            }
        }

        return end;
    }

    private int ShellString(int i, int end, Grammar grammar, int depth)
    {
        char quote = _text[i], escape = grammar == Grammar.PowerShell ? '`' : '\\';
        int from = i++;
        while (i < end && _text[i] != quote)
        {
            if (_text[i] == escape && quote == '"') i += 2;
            else if (_text[i] == '$' && quote == '"' && depth < DeepestHole && i + 1 < end && (StartsName(_text[i + 1]) || _text[i + 1] is '{' or '('))
            {
                Put(from, i, CodePart.String);
                i = from = Variable(i, end, grammar, depth);
            }
            else i++;
        }

        return Write(from, Math.Min(end, i + 1), CodePart.String);
    }

    /// <summary>$name, ${name} and $(command).</summary>
    private int Variable(int i, int end, Grammar grammar, int depth)
    {
        if (i + 1 >= end) return Write(i, end, CodePart.Text);
        if (_text[i + 1] == '(' && depth < DeepestHole)
        {
            Put(i, i + 2, CodePart.Sign);
            int close = Shell(i + 2, end, grammar, depth + 1);
            return Write(close, Math.Min(end, close + 1), CodePart.Sign);
        }

        if (_text[i + 1] == '{') return Write(i, Math.Min(end, Find("}", i, LineEnd(i, end)) + 1), CodePart.Property);
        int to = StartsName(_text[i + 1]) ? NameEnd(i + 1, end) : i + 2;
        while (grammar == Grammar.PowerShell && to + 1 < end && _text[to] is ':' or '.' && StartsName(_text[to + 1])) to = NameEnd(to + 1, end);
        return Write(i, to, CodePart.Property);
    }
}
