namespace Consolette;

// The files around a program: style sheets, settings and container files.
internal sealed partial class Highlighter
{
    // ------------------------------------------------------------------ CSS, SCSS and Less

    private int Css(int i, int end)
    {
        while (i < end)
        {
            if (Between(ref i, end)) continue;
            if (_text[i] is '{' or '}' or ';')
            {
                i = Write(i, i + 1, CodePart.Sign);
                continue;
            }

            // "a:hover { … }" and "color: red;" begin in the same way. What comes first behind it says which one it is.
            int stop = CssStop(i, end);
            if (stop < end && _text[stop] == '{') CssSelector(i, stop);
            else CssValue(i, stop);
            i = stop;
        }

        return end;
    }

    /// <summary>Reads a blank, a comment or a string. Returns false when something else stands here.</summary>
    private bool Between(ref int i, int end)
    {
        char c = _text[i];
        if (c is ' ' or '\n') i = Write(i, i + 1, CodePart.Text);
        else if (At(i, "/*")) i = Write(i, Math.Min(end, Find("*/", i + 2, end) + 2), CodePart.Comment);
        else if (At(i, "//") && (i == 0 || _text[i - 1] is ' ' or '\n' or ';' or '{' or '}')) i = Write(i, LineEnd(i, end), CodePart.Comment);
        else if (c is '"' or '\'') i = Write(i, Quoted(i, LineEnd(i, end)), CodePart.String);
        else return false;
        return true;
    }

    /// <summary>The place behind a string that begins here.</summary>
    private int Quoted(int i, int end)
    {
        char quote = _text[i++];
        while (i < end && _text[i] != quote) i += _text[i] == '\\' ? 2 : 1;
        return Math.Min(end, i + 1);
    }

    /// <summary>The next "{", "}" or ";" that is not in a string, a comment or brackets.</summary>
    private int CssStop(int i, int end)
    {
        int open = 0;
        while (i < end)
        {
            char c = _text[i];
            if (At(i, "/*")) i = Math.Min(end, Find("*/", i + 2, end) + 2);
            else if (c is '"' or '\'') i = Quoted(i, LineEnd(i, end));
            else if (c is '{' or '}' || (c == ';' && open == 0)) return i;
            else
            {
                open = c == '(' ? open + 1 : c == ')' ? Math.Max(0, open - 1) : open;
                i++;
            }
        }

        return end;
    }

    /// <summary>The end of a name with "-", for example "background-color" or "--main".</summary>
    private int DashedEnd(int i, int end)
    {
        while (i < end && (InName(_text[i]) || _text[i] == '-')) i++;
        return i;
    }

    private void CssSelector(int i, int end)
    {
        bool rule = _text[i] == '@', brackets = false;
        while (i < end)
        {
            char c = _text[i];
            int to = DashedEnd(i + 1, end);
            if (Between(ref i, end)) continue;
            brackets = c == '[' || (brackets && c != ']');
            if (c == '@') i = Write(i, to, CodePart.Keyword);
            else if (c is '.' or '#' && to > i + 1 && !char.IsAsciiDigit(_text[i + 1])) i = Write(i, to, CodePart.Type);
            else if (c == ':' && to > i + 1 && !rule) i = Write(i, to, CodePart.Meta);
            else if (char.IsAsciiDigit(c)) i = Write(i, NumberEnd(i, end), CodePart.Number);
            else if (StartsName(c) || c == '-') i = Write(i, Math.Max(i + 1, to), rule ? _text.AsSpan(i, to - i) is "and" or "or" or "not" or "only" ? CodePart.Keyword : CodePart.Text : brackets ? CodePart.Property : CodePart.Keyword);
            else i = Write(i, i + 1, CodePart.Sign);
        }
    }

    /// <summary>"color: red" and everything else that ends with ";".</summary>
    private void CssValue(int i, int end)
    {
        int name = _text[i] is '$' or '@' ? i + 1 : i, colon = DashedEnd(name, end);
        if (colon > name && After(colon, end) == ':') i = Write(i, colon, CodePart.Property);
        while (i < end)
        {
            if (Between(ref i, end)) continue;
            char c = _text[i];
            int to = DashedEnd(i + 1, end);
            if (c == '#' && to > i + 1) i = Write(i, to, CodePart.Number); // a color
            else if (c is '$' or '@' && to > i + 1) i = Write(i, to, _text.AsSpan(i, to - i) is "@import" or "@include" or "@use" or "@extend" or "@charset" ? CodePart.Keyword : CodePart.Property);
            else if (c == '!') i = Write(i, to, CodePart.Literal);
            else if (char.IsAsciiDigit(c) || (c is '.' or '-' && i + 1 < end && char.IsAsciiDigit(_text[i + 1]))) i = Write(i, Math.Min(end, NumberEnd(i + 1, end) is var number && number < end && _text[number] == '%' ? number + 1 : number), CodePart.Number);
            else if (StartsName(c) || c == '-')
            {
                bool call = to < end && _text[to] == '(', address = call && _text.AsSpan(i, to - i) is "url";
                i = Write(i, to, call ? CodePart.Function : At(i, "--") ? CodePart.Property : CodePart.Text);
                if (!address || _text[Math.Min(end - 1, i + 1)] is '"' or '\'') continue;
                i = Write(i, i + 1, CodePart.Sign);
                i = Write(i, Find(")", i, end), CodePart.String);
            }
            else i = Write(i, i + 1, CodePart.Sign);
        }
    }

    // ------------------------------------------------------------------ TOML, INI and .env

    private void Settings()
    {
        int end = _text.Length;
        for (int i = 0; i < end;)
        {
            int to = LineEnd(i, end);
            if (_text[i] is ' ' or '\n') i = Write(i, i + 1, CodePart.Text);
            else if (_text[i] is '#' or ';') i = Write(i, to, CodePart.Comment);
            else if (_text[i] == '[')
            {
                int close = _text.LastIndexOf(']', Math.Max(i, to - 1), to - i);
                i = Write(i, close < 0 ? to : close + 1, CodePart.Type);
                i = SettingRest(i, to);
            }
            else
            {
                int sign = _text.AsSpan(i, to - i).IndexOf('=');
                if (sign < 0) sign = _text.AsSpan(i, to - i).IndexOf(':');
                if (sign < 0) i = Write(i, to, CodePart.Text);
                else
                {
                    i = Write(i, i + sign, CodePart.Property);
                    i = SettingValue(Write(i, i + 1, CodePart.Sign), end);
                }
            }
        }
    }

    /// <summary>What stands behind a section: only a comment has a color.</summary>
    private int SettingRest(int i, int to)
    {
        int comment = _text.AsSpan(i, to - i).IndexOfAny('#', ';');
        if (comment < 0) return Write(i, to, CodePart.Text);
        Put(i, i + comment, CodePart.Text);
        return Write(i + comment, to, CodePart.Comment);
    }

    /// <summary>Reads a value. A list and a long text can go over several lines.</summary>
    private int SettingValue(int i, int end)
    {
        int open = 0;
        while (i < end)
        {
            char c = _text[i];
            if (c == '\n' && open == 0) return i;
            if (c is ' ' or '\n') i = Write(i, i + 1, CodePart.Text);
            else if (c is '#' or ';' && _text[i - 1] is ' ' or '\n') i = Write(i, LineEnd(i, end), CodePart.Comment);
            else if (At(i, "\"\"\"") || At(i, "'''")) i = Write(i, Math.Min(end, Find(new string(c, 3), i + 3, end) + 3), CodePart.String);
            else if (c is '"' or '\'') i = Write(i, Quoted(i, LineEnd(i, end)), open > 0 && After(Quoted(i, LineEnd(i, end)), end) == '=' ? CodePart.Property : CodePart.String);
            else if (c is '[' or '{' or ']' or '}' or ',' or '=')
            {
                open = c is '[' or '{' ? open + 1 : c is ']' or '}' ? Math.Max(0, open - 1) : open;
                i = Write(i, i + 1, CodePart.Sign);
            }
            else
            {
                int line = LineEnd(i, end), to = i + 1;
                while (to < line && !(open > 0 && _text[to] is ',' or ']' or '}' or '=') && !(_text[to] is '#' or ';' && _text[to - 1] == ' ')) to++;
                while (_text[to - 1] == ' ') to--;
                i = Write(i, to, open > 0 && After(to, line) == '=' ? CodePart.Property : Plain(_text.AsSpan(i, to - i)));
            }
        }

        return end;
    }

    // ------------------------------------------------------------------ Dockerfile

    private void Docker(Grammar shell)
    {
        int end = _text.Length;
        for (int i = 0; i < end;)
        {
            if (_text[i] is ' ' or '\n')
            {
                i = Write(i, i + 1, CodePart.Text);
                continue;
            }

            if (_text[i] == '#')
            {
                i = Write(i, LineEnd(i, end), CodePart.Comment);
                continue;
            }

            int word = Math.Max(i + 1, NameEnd(i, end)), stop = DockerEnd(i, end);
            ReadOnlySpan<char> name = _text.AsSpan(i, word - i);
            bool runs = name.Equals("RUN", StringComparison.OrdinalIgnoreCase) || name.Equals("CMD", StringComparison.OrdinalIgnoreCase) || name.Equals("ENTRYPOINT", StringComparison.OrdinalIgnoreCase);
            i = Write(i, word, CodePart.Keyword);
            if (runs && After(i, stop) != '[') Shell(i, stop, shell);
            else DockerWords(i, stop, shell);
            i = stop;
        }
    }

    /// <summary>The end of an instruction. A "\" at the end of a line goes on in the next one.</summary>
    private int DockerEnd(int i, int end)
    {
        while (true)
        {
            int to = LineEnd(i, end);
            if (to >= end) return end;
            if (!_text.AsSpan(i, to - i).TrimEnd().EndsWith("\\")) return to;
            i = to + 1;
        }
    }

    private void DockerWords(int i, int end, Grammar shell)
    {
        while (i < end)
        {
            char c = _text[i];
            if (c is ' ' or '\n') i = Write(i, i + 1, CodePart.Text);
            else if (c is '"' or '\'') i = Write(i, Quoted(i, LineEnd(i, end)), CodePart.String);
            else if (c == '$') i = Variable(i, end, shell, 0);
            else if (c is '[' or ']' or ',' or '=' or '\\' or ':') i = Write(i, i + 1, CodePart.Sign);
            else
            {
                int to = i + 1;
                while (to < end && _text[to] is not (' ' or '\n' or '"' or '\'' or '$' or '[' or ']' or ',' or '=' or ':')) to++;
                ReadOnlySpan<char> word = _text.AsSpan(i, to - i);
                i = Write(i, to, word.Equals("AS", StringComparison.OrdinalIgnoreCase) ? CodePart.Keyword
                    : word.StartsWith("--") ? CodePart.Meta
                    : to < end && _text[to] == '=' ? CodePart.Property
                    : Plain(word) == CodePart.Number ? CodePart.Number : CodePart.Text);
            }
        }
    }
}
