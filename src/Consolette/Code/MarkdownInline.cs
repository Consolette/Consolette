using System.Buffers;
using System.Net;
using System.Text;

namespace Consolette;

/// <summary>How a piece of a sentence is written.</summary>
[Flags]
internal enum TextMark : byte { None = 0, Bold = 1, Italic = 2, Strike = 4, Underline = 8, Code = 16, Link = 32, Image = 64, Quiet = 128 }

/// <summary>A piece of a sentence with one look.</summary>
internal readonly record struct TextSpan(string Text, TextMark Mark, string? Address);

/// <summary>
/// Reads one sentence of Markdown: bold, italic, code, links, images and line breaks. It goes over the text once.
/// Signs without a partner stay as they are, so nothing is ever lost.
/// </summary>
internal sealed class MarkdownInline
{
    private const int LongestAddress = 4000, LongestLabel = 999;

    /// <summary>Text without any of these signs is only text.</summary>
    private static readonly SearchValues<char> Signs = SearchValues.Create("\\`*_~[]<&\n!:");

    private readonly string _text;
    private readonly IReadOnlyDictionary<string, string> _addresses;
    private readonly List<Node> _nodes = [];
    private readonly List<(int From, int To, TextMark Mark)> _marked = [];
    private readonly List<Bracket> _brackets = [];
    private readonly List<(string Name, int Node, string? Address)> _tags = [];
    private readonly StringBuilder _plain = new();
    private Sign? _last;
    private int _at;

    private struct Node
    {
        public string Text;
        public string? Alt; // the words of a picture
        public TextMark Mark;
        public string? Address;
        public Sign? Sign;
    }

    /// <summary>A row of "*", "_" or "~" that perhaps starts or ends something.</summary>
    private sealed class Sign
    {
        public char Char;
        public int Node, Count, Length;
        public bool Open, Close;
        public Sign? Before, After;
    }

    private struct Bracket
    {
        public int Node, Text;
        public bool Image, Active;
        public Sign? Before;
    }

    private MarkdownInline(string text, IReadOnlyDictionary<string, string> addresses) => (_text, _addresses) = (text, addresses);

    public static List<TextSpan> Read(string text, IReadOnlyDictionary<string, string> addresses)
    {
        if (text.Length == 0) return [];
        if (text.AsSpan().IndexOfAny(Signs) < 0) return [new TextSpan(text, TextMark.None, null)];
        return new MarkdownInline(text, addresses).Run();
    }

    private List<TextSpan> Run()
    {
        while (_at < _text.Length)
        {
            char c = _text[_at];
            switch (c)
            {
                case '\\': Escape(); break;
                case '`': Code(); break;
                case '*' or '_' or '~': Marks(c); break;
                case '!' when Next(1) == '[': Open(image: true); break;
                case '[': if (!Note()) Open(image: false); break;
                case ']': Closed(); break;
                case '<': Tag(); break;
                case '&': Entity(); break;
                case '\n': LineEnd(); break;
                case 'h' when Address(): break;
                default: Plain(1); break;
            }
        }

        Flush();
        Match(null);
        return Spans();
    }

    private char Next(int distance) => _at + distance < _text.Length ? _text[_at + distance] : '\0';

    private void Plain(int length)
    {
        _plain.Append(_text, _at, length);
        _at += length;
    }

    private void Flush()
    {
        if (_plain.Length == 0) return;
        Add(_plain.ToString());
        _plain.Clear();
    }

    private void Add(string text, TextMark mark = TextMark.None, string? address = null) => _nodes.Add(new Node { Text = text, Mark = mark, Address = address });

    // ------------------------------------------------------------------ single signs

    private void Escape()
    {
        char next = Next(1);
        if (next == '\n')
        {
            _plain.Append('\n');
            _at += 2;
            SkipSpaces();
        }
        else if (char.IsAscii(next) && (char.IsPunctuation(next) || char.IsSymbol(next)))
        {
            _plain.Append(next);
            _at += 2;
        }
        else Plain(1);
    }

    private void SkipSpaces()
    {
        while (_at < _text.Length && _text[_at] == ' ') _at++;
    }

    /// <summary>A line end is a space, unless two spaces stand before it.</summary>
    private void LineEnd()
    {
        int spaces = 0;
        while (spaces < _plain.Length && _plain[^(spaces + 1)] == ' ') spaces++;
        _plain.Length -= spaces;
        _plain.Append(spaces >= 2 ? '\n' : ' ');
        _at++;
        SkipSpaces();
    }

    private void Entity()
    {
        int end = _text.IndexOf(';', _at, Math.Min(34, _text.Length - _at));
        string found = end < 0 ? string.Empty : WebUtility.HtmlDecode(_text[_at..(end + 1)]);
        if (end < 0 || found.Length is 0 or > 2 || found.Length == end + 1 - _at)
        {
            Plain(1);
            return;
        }

        foreach (char c in found) _plain.Append(char.IsControl(c) || c == '\u00a0' ? ' ' : c);
        _at = end + 1;
    }

    private void Code()
    {
        int count = Repeated('`');
        for (int i = _at + count; i < _text.Length;)
        {
            int start = _text.IndexOf('`', i);
            if (start < 0) break;
            int end = start;
            while (end < _text.Length && _text[end] == '`') end++;
            if (end - start == count)
            {
                string code = _text[(_at + count)..start].Replace('\n', ' ');
                if (code.Length > 2 && code[0] == ' ' && code[^1] == ' ' && code.Trim().Length > 0) code = code[1..^1];
                Flush();
                Add(code, TextMark.Code);
                _at = end;
                return;
            }

            i = end;
        }

        Plain(count);
    }

    private int Repeated(char sign)
    {
        int end = _at;
        while (end < _text.Length && _text[end] == sign) end++;
        return end - _at;
    }

    /// <summary>An address without any signs around it: https://example.com.</summary>
    private bool Address()
    {
        ReadOnlySpan<char> rest = _text.AsSpan(_at);
        int start = rest.StartsWith("https://") ? 8 : rest.StartsWith("http://") ? 7 : 0;
        if (start == 0 || (_at > 0 && char.IsLetterOrDigit(_text[_at - 1]))) return false;
        int end = start, open = 0;
        while (end < rest.Length && end < LongestAddress && rest[end] is not (' ' or '\n' or '<' or '>' or '`' or '|' or '[' or ']' or '"' or '*'))
        {
            if (rest[end] == '(') open++;
            if (rest[end] == ')' && --open < 0) break;
            end++;
        }

        while (end > start && rest[end - 1] is '.' or ',' or ':' or ';' or '!' or '?' or '\'' or '_' or '~') end--;
        if (end == start) return false;
        string address = rest[..end].ToString();
        Flush();
        Add(address, TextMark.Link, address);
        _at += end;
        return true;
    }

    // ------------------------------------------------------------------ bold, italic, struck out

    private void Marks(char sign)
    {
        int count = Repeated(sign);
        if (sign == '~' && count != 2)
        {
            Plain(count);
            return;
        }

        char before = _at > 0 ? _text[_at - 1] : ' ', after = Next(count);
        if (after == '\0') after = ' ';
        if (count == 1 && char.IsAsciiDigit(before) && char.IsAsciiDigit(after))
        {
            Plain(1); // 2*3*4 is a number, not a loud 3
            return;
        }

        bool spaceBefore = char.IsWhiteSpace(before), spaceAfter = char.IsWhiteSpace(after);
        bool signBefore = char.IsPunctuation(before) || char.IsSymbol(before), signAfter = char.IsPunctuation(after) || char.IsSymbol(after);
        bool left = !spaceAfter && (!signAfter || spaceBefore || signBefore), right = !spaceBefore && (!signBefore || spaceAfter || signAfter);
        // "_" inside of a word is part of a name.
        bool open = sign == '_' ? left && (!right || signBefore) : left, close = sign == '_' ? right && (!left || signAfter) : right;
        Flush();
        var mark = new Sign { Char = sign, Node = _nodes.Count, Count = count, Length = count, Open = open, Close = close, Before = _last };
        _nodes.Add(new Node { Text = string.Empty, Sign = mark });
        _at += count;
        if (!open && !close) return;
        _last?.After = mark;
        _last = mark;
    }

    /// <summary>Finds the partners of all signs behind <paramref name="bottom"/>.</summary>
    private void Match(Sign? bottom)
    {
        if (_last == bottom) return;
        Sign? closer = _last;
        while (closer is not null && closer.Before != bottom) closer = closer.Before;
        var lowest = new Dictionary<(char, int, bool), Sign?>(); // below this sign there is no partner
        while (closer is not null)
        {
            if (!closer.Close)
            {
                closer = closer.After;
                continue;
            }

            var key = (closer.Char, closer.Length % 3, closer.Open);
            lowest.TryGetValue(key, out Sign? low);
            Sign? opener = closer.Before;
            while (opener is not null && opener != bottom && opener != low && !Fits(opener, closer)) opener = opener.Before;
            if (opener is null || opener == bottom || opener == low)
            {
                lowest[key] = closer.Before;
                Sign? next = closer.After;
                if (!closer.Open) Remove(closer);
                closer = next;
                continue;
            }

            int use = opener.Count >= 2 && closer.Count >= 2 ? 2 : 1;
            _marked.Add((opener.Node + 1, closer.Node, closer.Char == '~' ? TextMark.Strike : use == 2 ? TextMark.Bold : TextMark.Italic));
            opener.After = closer;
            closer.Before = opener;
            opener.Count -= use;
            closer.Count -= use;
            if (opener.Count == 0) Remove(opener);
            if (closer.Count == 0)
            {
                Sign? next = closer.After;
                Remove(closer);
                closer = next;
            }
        }

        _last = bottom;
        bottom?.After = null;
    }

    private static bool Fits(Sign opener, Sign closer) =>
        opener.Char == closer.Char && opener.Open
        && (!(opener.Close || closer.Open) || (opener.Length + closer.Length) % 3 != 0 || (opener.Length % 3 == 0 && closer.Length % 3 == 0));

    private void Remove(Sign sign)
    {
        sign.Before?.After = sign.After;
        if (sign.After is not null) sign.After.Before = sign.Before;
        else _last = sign.Before;
    }

    // ------------------------------------------------------------------ links and images

    private void Open(bool image)
    {
        Flush();
        int length = image ? 2 : 1;
        _brackets.Add(new Bracket { Node = _nodes.Count, Text = _at + length, Image = image, Active = true, Before = _last });
        Add(_text.Substring(_at, length));
        _at += length;
    }

    /// <summary>The number of a note at the end of the text: [^1].</summary>
    private bool Note()
    {
        if (Next(1) != '^') return false;
        int end = _text.IndexOf(']', _at, Math.Min(60, _text.Length - _at));
        if (end <= _at + 2 || _text.AsSpan(_at, end - _at).Contains(' ')) return false;
        Flush();
        Add($"[{_text[(_at + 2)..end]}]", TextMark.Quiet);
        _at = end + 1;
        return true;
    }

    private void Closed()
    {
        if (_brackets.Count == 0)
        {
            Plain(1);
            return;
        }

        Bracket open = _brackets[^1];
        _brackets.RemoveAt(_brackets.Count - 1);
        int end = _at + 1;
        string? address = open.Active || open.Image ? Target(open, ref end) : null;
        if (address is null)
        {
            Plain(1);
            return;
        }

        Flush();
        Match(open.Before);
        if (open.Image)
        {
            var alt = new StringBuilder();
            for (int i = open.Node + 1; i < _nodes.Count; i++) alt.Append(_nodes[i].Alt ?? TextOf(_nodes[i])); // a picture in a picture is only its words
            _nodes.RemoveRange(open.Node, _nodes.Count - open.Node);
            while (_marked.Count > 0 && _marked[^1].From > open.Node) _marked.RemoveAt(_marked.Count - 1);
            string text = alt.ToString().Trim();
            _nodes.Add(new Node { Text = text.Length > 0 ? $"[image: {text}]" : "[image]", Mark = TextMark.Image, Address = address, Alt = text });
        }
        else
        {
            _nodes[open.Node] = default(Node) with { Text = string.Empty };
            for (int i = open.Node + 1; i < _nodes.Count; i++)
            {
                Node node = _nodes[i];
                if (node.Address is not null && (node.Mark & TextMark.Image) == 0) continue;
                node.Mark |= TextMark.Link;
                node.Address = address;
                _nodes[i] = node;
            }

            // A link inside of a link does not exist.
            for (int i = _brackets.Count - 1; i >= 0 && (_brackets[i].Active || _brackets[i].Image); i--)
                if (!_brackets[i].Image) _brackets[i] = _brackets[i] with { Active = false };
        }

        _at = end;
    }

    /// <summary>The address behind "]", or null when this is no link.</summary>
    private string? Target(Bracket open, ref int end)
    {
        if (Next(1) == '(' && Inside(_at + 2, ref end) is { } address) return address;
        if (_addresses.Count == 0) return null;
        string label = _at - open.Text <= LongestLabel ? _text[open.Text.._at] : string.Empty;
        if (Next(1) == '[')
        {
            int close = _text.IndexOf(']', _at + 2, Math.Min(LongestLabel, _text.Length - _at - 2));
            if (close > _at + 2) label = _text[(_at + 2)..close];
            if (close > 0 && _addresses.TryGetValue(Label(label), out string? named))
            {
                end = close + 1;
                return named;
            }
        }

        return _addresses.GetValueOrDefault(Label(label));
    }

    /// <summary>The name of an address: big and small letters and the number of spaces do not matter.</summary>
    public static string Label(string text) => string.Join(' ', text.Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();

    /// <summary>Reads what stands in "(address "title")".</summary>
    private string? Inside(int start, ref int end)
    {
        int i = start;
        while (i < _text.Length && _text[i] is ' ' or '\n') i++;
        if (Destination(_text, ref i) is not { } address) return null;
        int gap = i;
        while (i < _text.Length && _text[i] is ' ' or '\n') i++;
        if (i > gap && i < _text.Length && _text[i] is '"' or '\'' or '(')
        {
            char quote = _text[i] == '(' ? ')' : _text[i];
            int close = _text.IndexOf(quote, i + 1, Math.Min(LongestAddress, _text.Length - i - 1));
            if (close < 0) return null;
            i = close + 1;
            while (i < _text.Length && _text[i] is ' ' or '\n') i++;
        }

        if (i >= _text.Length || _text[i] != ')') return null;
        end = i + 1;
        return address;
    }

    /// <summary>Reads an address, with or without "&lt;" and "&gt;".</summary>
    public static string? Destination(string text, ref int at)
    {
        int start = at, last = Math.Min(text.Length, at + LongestAddress);
        if (at < text.Length && text[at] == '<')
        {
            while (++at < last && text[at] is not ('>' or '\n'))
            {
            }

            return at < last && text[at] == '>' ? Decoded(text[(start + 1)..at++]) : null;
        }

        int open = 0;
        for (; at < last && text[at] is not (' ' or '\n'); at++)
        {
            if (text[at] == '\\' && at + 1 < last) at++;
            else if (text[at] == '(' && ++open > 32) return null;
            else if (text[at] == ')' && --open < 0) break;
        }

        return open > 0 ? null : Decoded(text[start..Math.Min(at, text.Length)]);
    }

    private static string Decoded(string address)
    {
        if (address.Contains('\\')) address = address.Replace("\\(", "(").Replace("\\)", ")").Replace("\\_", "_");
        return address.Contains('&') ? WebUtility.HtmlDecode(address) : address;
    }

    // ------------------------------------------------------------------ tags of HTML

    private static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "abbr", "b", "blockquote", "br", "center", "code", "dd", "del", "details", "div", "dl", "dt", "em", "font", "h1", "h2", "h3", "h4",
        "h5", "h6", "hr", "i", "img", "ins", "kbd", "li", "mark", "ol", "p", "picture", "pre", "q", "s", "samp", "small", "source", "span",
        "strike", "strong", "sub", "summary", "sup", "table", "tbody", "td", "tfoot", "th", "thead", "tr", "tt", "u", "ul", "var", "video", "wbr",
    };

    /// <summary>Known tags of HTML are read or left out. Everything else, for example List&lt;string&gt;, is text.</summary>
    private void Tag()
    {
        if (_text.AsSpan(_at).StartsWith("<!--"))
        {
            int close = _text.IndexOf("-->", _at + 4, StringComparison.Ordinal);
            if (close < 0) Plain(4);
            else _at = close + 3;
            return;
        }

        int end = _text.IndexOf('>', _at, Math.Min(2000, _text.Length - _at));
        string inside = end < 0 ? string.Empty : _text[(_at + 1)..end];
        if (inside.Length > 0 && !inside.AsSpan().ContainsAny(' ', '\n') && (inside.Contains("://", StringComparison.Ordinal) || (inside.Contains('@') && !inside.Contains('='))) && char.IsLetterOrDigit(inside[0]))
        {
            Flush();
            Add(inside, TextMark.Link, inside.Contains("://", StringComparison.Ordinal) || inside.StartsWith("mailto:", StringComparison.Ordinal) ? inside : "mailto:" + inside);
            _at = end + 1;
            return;
        }

        bool closing = inside.StartsWith('/');
        int from = closing ? 1 : 0, to = from;
        while (to < inside.Length && char.IsAsciiLetterOrDigit(inside[to])) to++;
        string name = inside[from..to].ToLowerInvariant();
        if (name.Length == 0 || !Known.Contains(name) || inside.Contains('<') || (to < inside.Length && inside[to] is not (' ' or '/' or '\n')))
        {
            Plain(1);
            return;
        }

        _at = end + 1;
        if (name == "br")
        {
            _plain.Append('\n');
            SkipSpaces();
        }
        else if (name == "img")
        {
            Flush();
            string alt = Attribute(inside, "alt");
            Add(alt.Length > 0 ? $"[image: {alt}]" : "[image]", TextMark.Image, Attribute(inside, "src"));
        }
        else if (MarkOf(name) != TextMark.None && !inside.EndsWith('/'))
        {
            Flush();
            if (!closing)
            {
                _tags.Add((name, _nodes.Count, name == "a" ? Attribute(inside, "href") : null));
                return;
            }

            for (int i = _tags.Count - 1, tries = 0; i >= 0 && tries < 32; i--, tries++)
            {
                if (_tags[i].Name != name) continue;
                int first = _tags[i].Node;
                _marked.Add((first, _nodes.Count, MarkOf(name)));
                if (_tags[i].Address is { Length: > 0 } address)
                    for (int n = first; n < _nodes.Count; n++) _nodes[n] = _nodes[n] with { Address = _nodes[n].Address ?? address };
                _tags.RemoveRange(i, _tags.Count - i);
                break;
            }
        }
    }

    private static TextMark MarkOf(string tag) => tag switch
    {
        "b" or "strong" or "mark" => TextMark.Bold,
        "i" or "em" or "q" => TextMark.Italic,
        "s" or "del" or "strike" => TextMark.Strike,
        "u" or "ins" => TextMark.Underline,
        "code" or "kbd" or "samp" or "tt" => TextMark.Code,
        "a" => TextMark.Link,
        _ => TextMark.None,
    };

    private static string Attribute(string tag, string name)
    {
        int at = tag.IndexOf(name + "=", StringComparison.OrdinalIgnoreCase);
        if (at < 0 || at + name.Length + 2 > tag.Length) return string.Empty;
        at += name.Length + 1;
        if (at >= tag.Length) return string.Empty;
        char quote = tag[at];
        int end = quote is '"' or '\'' ? tag.IndexOf(quote, at + 1) : tag.IndexOf(' ', at);
        if (end < 0) end = tag.Length;
        return Decoded(quote is '"' or '\'' ? tag[(at + 1)..end] : tag[at..end]);
    }

    // ------------------------------------------------------------------ the result

    private static string TextOf(Node node) => node.Sign is { } sign ? new string(sign.Char, sign.Count) : node.Text;

    private List<TextSpan> Spans()
    {
        // How many marks are open at every piece. Marks can stand inside of each other.
        int[]? bold = Open(TextMark.Bold), italic = Open(TextMark.Italic), strike = Open(TextMark.Strike);
        int[]? line = Open(TextMark.Underline), code = Open(TextMark.Code), link = Open(TextMark.Link);
        var spans = new List<TextSpan>();
        for (int i = 0; i < _nodes.Count; i++)
        {
            string text = TextOf(_nodes[i]);
            if (text.Length == 0) continue;
            TextMark mark = _nodes[i].Mark | At(bold, i, TextMark.Bold) | At(italic, i, TextMark.Italic) | At(strike, i, TextMark.Strike)
                | At(line, i, TextMark.Underline) | At(code, i, TextMark.Code) | At(link, i, TextMark.Link);
            if (spans.Count > 0 && spans[^1].Mark == mark && spans[^1].Address == _nodes[i].Address && spans[^1].Text.Length < 200) spans[^1] = spans[^1] with { Text = spans[^1].Text + text };
            else spans.Add(new TextSpan(text, mark, _nodes[i].Address));
        }

        // Tags that are left out can leave spaces at the ends.
        while (spans.Count > 0 && spans[0].Mark == TextMark.None && spans[0].Text.TrimStart(' ', '\n') is var start && start.Length < spans[0].Text.Length)
        {
            if (start.Length == 0) spans.RemoveAt(0);
            else spans[0] = spans[0] with { Text = start };
        }

        return spans;

        static TextMark At(int[]? open, int i, TextMark mark) => open is not null && open[i] > 0 ? mark : TextMark.None;

        int[]? Open(TextMark mark)
        {
            int[]? open = null;
            foreach ((int from, int to, TextMark own) in _marked)
            {
                if (own != mark || from >= to || from >= _nodes.Count) continue;
                open ??= new int[_nodes.Count + 1];
                open[from]++;
                open[Math.Min(to, _nodes.Count)]--;
            }

            for (int i = 1; open is not null && i < open.Length; i++) open[i] += open[i - 1];
            return open;
        }
    }
}
