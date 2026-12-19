using System.Net;
using System.Text;

namespace Consolette;

/// <summary>
/// Reads flow charts that are written in Mermaid: "graph" and "flowchart" with their boxes, arrows and texts. Colors and
/// clicks are left out, and the boxes of a "subgraph" stand among the others.
/// </summary>
internal sealed class MermaidReader
{
    private static readonly (string Open, string Close, FlowShape Shape)[] Shapes =
    [
        ("(((", ")))", FlowShape.End), ("([", "])", FlowShape.End), ("((", "))", FlowShape.End), ("[(", ")]", FlowShape.Data),
        ("[[", "]]", FlowShape.Step), ("{{", "}}", FlowShape.Step), ("[/", "/]", FlowShape.Step), ("[\\", "\\]", FlowShape.Step),
        ("[", "]", FlowShape.Step), ("(", ")", FlowShape.Step), ("{", "}", FlowShape.Decision), (">", "]", FlowShape.Step),
    ];

    private readonly FlowChart _chart = new();
    private readonly Dictionary<string, string> _groups = [];
    private string _line = string.Empty;
    private int _at;

    /// <summary>The chart, or null and what is wrong with the text.</summary>
    public static FlowChart? Read(string text, out string problem)
    {
        string[] lines = CodeText.Lines(CodeText.Clean(text));
        var reader = new MermaidReader();
        int i = reader.Head(lines);
        while (i < lines.Length && IsQuiet(lines[i])) i++;
        problem = "This is not a flow chart. It has to begin with \"graph\" or \"flowchart\".";
        if (i == lines.Length || !reader.Start(lines[i])) return null;
        for (; i < lines.Length; i++)
        {
            if (IsQuiet(reader._line) || reader.Statements()) reader.Next(i + 1 < lines.Length ? lines[i + 1] : string.Empty);
            else
            {
                problem = $"Line {i + 1} cannot be read: {lines[i].Trim()}";
                return null;
            }
        }

        foreach ((string name, string title) in reader._groups)
            if (reader._chart.HasBox(name)) reader._chart.Box(name, title);
        problem = string.Empty;
        return reader._chart;
    }

    private void Next(string line) => (_line, _at) = (line, 0);

    private static bool IsQuiet(string line) => line.AsSpan().TrimStart().StartsWith("%%") || string.IsNullOrWhiteSpace(line);

    /// <summary>Settings between two lines of "---" can stand at the top. Only the title is used.</summary>
    private int Head(string[] lines)
    {
        int first = Array.FindIndex(lines, line => line.Trim().Length > 0);
        if (first < 0 || lines[first].Trim() != "---") return Math.Max(0, first);
        for (int i = first + 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line == "---") return i + 1;
            if (line.StartsWith("title:", StringComparison.Ordinal)) _chart.Title(line[6..].Trim().Trim('"', '\''));
        }

        return first;
    }

    /// <summary>"flowchart LR": the direction is one of TB, TD, BT, LR and RL.</summary>
    private bool Start(string line)
    {
        Next(line);
        string kind = Word();
        if (kind is not ("graph" or "flowchart" or "flowchart-elk")) return false;
        int before = _at;
        string direction = Word();
        if (direction is "LR" or "RL") _chart.Turn(across: true, backwards: direction == "RL");
        else
        {
            _chart.Turn(across: false, backwards: direction == "BT");
            if (direction is not ("TB" or "TD" or "BT")) _at = before;
        }

        return true;
    }

    // ------------------------------------------------------------------ one line

    private bool Statements()
    {
        while (true)
        {
            Skip();
            while (Take(";")) Skip();
            if (_at >= _line.Length || Has("%%")) return true;
            int before = _at;
            switch (Word())
            {
                case "subgraph":
                    Group();
                    return true;
                case "classDef" or "class" or "style" or "linkStyle" or "click" or "accTitle" or "accDescr" or "direction":
                    int end = _line.IndexOf(';', _at);
                    if (end < 0) return true;
                    _at = end;
                    continue;
                case "end":
                    Skip();
                    if (_at >= _line.Length || Has(";")) continue;
                    break;
            }

            _at = before;
            if (!Chain()) return false;
        }
    }

    private void Group()
    {
        Skip();
        int open = _line.IndexOf('[', _at);
        string rest = _line[_at..].Trim();
        if (open > _at && rest.EndsWith(']')) _groups.TryAdd(_line[_at..open].Trim(), Words(_line[(open + 1)..].Trim()[..^1]));
        else _groups.TryAdd(rest, Words(rest));
    }

    /// <summary>"A --> B --> C", also with several boxes: "A &amp; B --> C".</summary>
    private bool Chain()
    {
        if (Boxes() is not { } from) return false;
        while (true)
        {
            Skip();
            if (_at >= _line.Length || Has(";") || Has("%%")) return true;
            if (Arrow() is not { } arrow || Boxes() is not { } to) return false;
            if (arrow.Line != LineKind.None)
            {
                foreach (string a in from)
                    foreach (string b in to) _chart.Link(a, b, arrow.Label, Tone.Default, arrow.Line, arrow.Start, arrow.End);
            }

            from = to;
        }
    }

    private List<string>? Boxes()
    {
        var names = new List<string>();
        do
        {
            Skip();
            if (Box() is not { } name) return null;
            names.Add(name);
            Skip();
        }
        while (Take("&"));
        return names;
    }

    private string? Box()
    {
        string name = Word();
        if (name.Length == 0) return null;
        if (Take("@{"))
        {
            int end = _line.IndexOf('}', _at);
            if (end < 0) return null;
            string text = Setting(_line[_at..end], "label"), shape = Setting(_line[_at..end], "shape");
            _at = end + 1;
            _chart.Box(name, Words(text), shape: shape switch
            {
                "diam" or "diamond" or "decision" or "question" => FlowShape.Decision,
                "stadium" or "pill" or "terminal" or "circle" or "circ" or "start" or "stop" or "dbl-circ" => FlowShape.End,
                "cyl" or "cylinder" or "db" or "database" => FlowShape.Data,
                _ => FlowShape.Step,
            });
        }
        else if (Shapes.FirstOrDefault(shape => Has(shape.Open)) is { Open: not null } shape)
        {
            _at += shape.Open.Length;
            if (Inside(shape.Close) is not { } text) return null;
            _chart.Box(name, Words(text), shape: shape.Shape);
        }
        else if (!_chart.HasBox(name)) _chart.Box(name);

        if (Take(":::")) Word();
        return name;
    }

    private static string Setting(string settings, string name)
    {
        int at = settings.IndexOf(name + ":", StringComparison.Ordinal);
        if (at < 0) return string.Empty;
        string rest = settings[(at + name.Length + 1)..].TrimStart();
        int end = rest.StartsWith('"') ? rest.IndexOf('"', 1) : rest.IndexOf(',');
        return (end < 0 ? rest : rest[..end]).Trim('"', ' ');
    }

    /// <summary>The text up to the end of a shape. A closing sign between quotes belongs to the text.</summary>
    private string? Inside(string close)
    {
        Skip();
        int from = _at;
        if (Has("\"") && _line.IndexOf('"', _at + 1) is > 0 and var quote) _at = quote;
        int end = _line.IndexOf(close, _at, StringComparison.Ordinal);
        // "[/text\]" has different sides.
        if (end < 0 && close is "/]" or "\\]") end = _line.IndexOf(close == "/]" ? "\\]" : "/]", _at, StringComparison.Ordinal);
        if (end < 0) return null;
        _at = end + close.Length;
        return _line[from..end];
    }

    // ------------------------------------------------------------------ arrows

    /// <summary>"-->", "---", "-.->", "==>", with a text as "-- text -->" or "-->|text|". "~~~" is a line that nobody sees.</summary>
    private (string Label, LineKind Line, bool Start, bool End)? Arrow()
    {
        Skip();
        bool start = false;
        if (_at + 1 < _line.Length && _line[_at] is '<' or 'x' or 'o' && _line[_at + 1] is '-' or '=')
        {
            start = _line[_at] == '<';
            _at++;
        }

        if (_at >= _line.Length) return null;
        char sign = _line[_at];
        LineKind line = sign switch { '-' => LineKind.Light, '=' => LineKind.Heavy, _ => LineKind.None };
        if (sign is not ('-' or '=' or '~')) return null;
        int count = Run(sign);
        string text = string.Empty;
        bool end;
        if (sign == '-' && count == 1 && Has("."))
        {
            line = LineKind.Dashed;
            Run('.');
            if (Run('-') == 0)
            {
                if (Until(".-") is not { } words) return null;
                text = words;
                Run('.');
                Run('-');
            }

            end = Tip();
        }
        else
        {
            if (count < 2) return null;
            end = Tip();
            if (!end && count == 2 && !_closed)
            {
                if (Until(sign == '-' ? "--" : "==") is not { } words) return null;
                text = words;
                Run(sign);
                end = Tip();
            }
        }

        Skip();
        if (Take("|"))
        {
            if (Until("|") is not { } words) return null;
            text = words;
            _at++;
        }

        return (Words(text), line, start, end);
    }

    private bool _closed; // the last line ended with a cross or a circle

    /// <summary>The end of a line: an arrow, a cross or a circle.</summary>
    private bool Tip()
    {
        _closed = false;
        if (Take(">")) return true;
        if (_at < _line.Length && _line[_at] is 'x' or 'o' && (_at + 1 == _line.Length || _line[_at + 1] is ' ' or '|'))
        {
            _at++;
            _closed = true;
        }

        return false;
    }

    // ------------------------------------------------------------------ letters

    private void Skip()
    {
        while (_at < _line.Length && _line[_at] == ' ') _at++;
    }

    private bool Has(string text) => string.CompareOrdinal(_line, _at, text, 0, text.Length) == 0;

    private bool Take(string text)
    {
        if (!Has(text)) return false;
        _at += text.Length;
        return true;
    }

    private int Run(char sign)
    {
        int from = _at;
        while (_at < _line.Length && _line[_at] == sign) _at++;
        return _at - from;
    }

    private string? Until(string sign)
    {
        int end = _line.IndexOf(sign, _at, StringComparison.Ordinal);
        if (end < 0) return null;
        string text = _line[_at..end];
        _at = end;
        return text;
    }

    /// <summary>A name: letters, numbers and "_". A "-" or "." only between two of them, because lines begin with it.</summary>
    private string Word()
    {
        Skip();
        int from = _at;
        while (_at < _line.Length)
        {
            char c = _line[_at];
            bool inside = c is '-' or '.' or '/' && _at > from && _at + 1 < _line.Length && char.IsLetterOrDigit(_line[_at + 1]);
            if (!inside && !char.IsLetterOrDigit(c) && c != '_' && !char.IsSurrogate(c) && c is not ('$' or '#' or '*' or '\'')) break;
            _at++;
        }

        return _line[from.._at];
    }

    /// <summary>A text without quotes and tags: "&lt;br/>" starts a new row, "#quot;" is a quote.</summary>
    private static string Words(string text)
    {
        text = text.Trim().Trim('"').Trim('`').Trim();
        if (!text.AsSpan().ContainsAny("<#&*")) return text;
        var words = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            int end = text[i] switch { '<' => text.IndexOf('>', i), '#' => text.IndexOf(';', i), _ => -1 };
            if (text[i] == '<' && end > i + 1 && (char.IsAsciiLetter(text[i + 1]) || text[i + 1] == '/'))
            {
                if (text.AsSpan(i + 1).StartsWith("br", StringComparison.OrdinalIgnoreCase)) words.Append('\n');
                i = end;
            }
            else if (text[i] == '#' && end > i + 1 && !text.AsSpan(i + 1, end - i - 1).ContainsAnyExceptInRange('0', 'z'))
            {
                string name = text[(i + 1)..end];
                words.Append(char.IsAsciiDigit(name[0]) ? "&#" : "&").Append(name).Append(';');
                i = end;
            }
            else if (text[i] == '*' && i + 1 < text.Length && text[i + 1] == '*') i++;
            else words.Append(text[i]);
        }

        return WebUtility.HtmlDecode(words.ToString());
    }
}
