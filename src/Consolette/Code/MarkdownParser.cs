using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>The kinds of blocks in a text with Markdown.</summary>
internal enum BlockKind : byte { Paragraph, Heading, Code, Quote, List, Item, Table, Rule, Note }

/// <summary>A paragraph, a heading, a list ...</summary>
internal sealed class TextBlock(BlockKind kind)
{
    public BlockKind Kind { get; } = kind;
    public string Raw = string.Empty;         // the text before it was read, or the code
    public string Name = string.Empty;        // the language of code, the kind of a quote, the number of a note
    public int Level;                         // of a heading; the first number of a list, -1 without numbers
    public bool Loose;                        // the items of the list stand apart
    public bool? Done;                        // of a task
    public List<TextSpan> Text = [];
    public List<TextBlock> Children = [];
    public List<string[]> RawRows = [];
    public List<List<TextSpan>[]> Rows = [];
    public TextAlignment?[] Sides = [];
    public FlowChart? Chart;                  // of code that draws one
}

/// <summary>
/// Reads Markdown the way the big code pages show it: headings, lists, tasks, quotes, tables, code, notes. Every text is
/// a valid text, so there are no errors. It goes over the lines once for every level.
/// </summary>
internal sealed class MarkdownParser
{
    private const int Deepest = 24;

    private readonly Dictionary<string, string> _addresses = [];
    private List<int>? _starts; // the first line of every block of the outer level, for a text that still grows
    private int _open;          // a comment without an end begins here

    /// <summary>Reads a text that <see cref="CodeText.Clean"/> has seen.</summary>
    public static List<TextBlock> Read(string text)
    {
        var parser = new MarkdownParser();
        var lines = new List<string>(CodeText.Lines(text));
        var blocks = new List<TextBlock>();
        if (lines.Count > 2 && lines[0].TrimEnd() == "---")
        {
            // Data about the text, as many tools for web pages want it.
            int end = lines.FindIndex(1, line => line.TrimEnd() is "---" or "...");
            if (end > 1 && lines[1].Contains(':'))
            {
                blocks.Add(new TextBlock(BlockKind.Code) { Name = "yaml", Raw = string.Join('\n', lines[1..end]) });
                lines.RemoveRange(0, end + 1);
            }
        }

        blocks.AddRange(parser.Blocks(lines, 0));
        parser.Finish(blocks);
        return blocks;
    }

    /// <summary>Reads some lines of a text that still grows. Addresses from the lines before are known.</summary>
    public List<TextBlock> Read(List<string> lines)
    {
        List<TextBlock> blocks = Blocks([.. lines], 0);
        Finish(blocks);
        return blocks;
    }

    /// <summary>
    /// Reads the blocks that cannot change any more, whatever comes next: all but the last one. <c>Start</c> is the line where the rest
    /// begins.
    /// </summary>
    public (List<TextBlock> Blocks, int Start) ReadFinished(List<string> lines)
    {
        (_starts, _open) = ([], int.MaxValue);
        List<TextBlock> blocks = Blocks([.. lines], 0);
        List<int> starts = _starts;
        _starts = null;
        int done = blocks.Count - 1;
        while (done > 0 && starts[done] > _open) done--;
        if (done <= 0) return ([], 0);
        blocks.RemoveRange(done, blocks.Count - done);
        Finish(blocks);
        return (blocks, starts[done]);
    }

    /// <summary>Reads the sentences. It comes last, because an address can stand at the end of the text.</summary>
    private void Finish(List<TextBlock> blocks)
    {
        foreach (TextBlock block in blocks)
        {
            if (block.Kind is BlockKind.Paragraph or BlockKind.Heading) block.Text = MarkdownInline.Read(block.Raw, _addresses);
            foreach (string[] row in block.RawRows) block.Rows.Add([.. row.Select(cell => MarkdownInline.Read(cell, _addresses))]);
            Finish(block.Children);
        }

        blocks.RemoveAll(block => block.Kind == BlockKind.Paragraph && block.Text.All(span => string.IsNullOrWhiteSpace(span.Text)));
    }

    private List<TextBlock> Blocks(List<string> lines, int depth)
    {
        var blocks = new List<TextBlock>();
        for (int i = 0; i < lines.Count;)
        {
            string line = lines[i];
            int indent = Indent(line);
            int before = i;
            if (indent == line.Length) i++;
            else if (indent >= 4) i = Indented(lines, i, blocks);
            else if (Fence(line, indent, out char sign, out int length, out string language)) i = Fenced(lines, i, indent, sign, length, language, blocks);
            else if (Heading(line, indent) is { } heading)
            {
                blocks.Add(heading);
                i++;
            }
            else if (IsRule(line))
            {
                blocks.Add(new TextBlock(BlockKind.Rule));
                i++;
            }
            else if (line[indent] == '>' && depth < Deepest) i = Quote(lines, i, blocks, depth);
            else if (depth < Deepest && Marker(line, out _, out _, out _)) i = Items(lines, i, blocks, depth);
            else if (Sides(lines, i) is { } sides) i = Cells(lines, i, sides, blocks);
            else if (line.AsSpan(indent).StartsWith("<!--")) i = Comment(lines, i);
            else if (Definition(line, indent)) i++;
            else if (Note(line, indent) is { } name) i = NoteText(lines, i, name, blocks, depth);
            else i = Paragraph(lines, i, blocks);
            if (depth == 0 && _starts?.Count < blocks.Count) _starts.Add(before);
        }

        return blocks;
    }

    // ------------------------------------------------------------------ what a line is

    private static int Indent(string line)
    {
        int i = 0;
        while (i < line.Length && line[i] == ' ') i++;
        return i;
    }

    private static bool IsBlank(string line) => Indent(line) == line.Length;

    private static bool Fence(string line, int indent, out char sign, out int length, out string language)
    {
        (sign, length, language) = (line[indent], 0, string.Empty);
        if (sign is not ('`' or '~')) return false;
        while (indent + length < line.Length && line[indent + length] == sign) length++;
        if (length < 3) return false;
        language = line[(indent + length)..].Trim();
        return sign == '~' || !language.Contains('`');
    }

    private static TextBlock? Heading(string line, int indent)
    {
        int level = 0;
        while (indent + level < line.Length && line[indent + level] == '#') level++;
        if (level is 0 or > 6 || (indent + level < line.Length && line[indent + level] != ' ')) return null;
        string text = line[(indent + level)..].Trim();
        string open = text.TrimEnd('#');
        if (open.Length == 0 || open[^1] == ' ') text = open.TrimEnd(); // "# Title #"
        return new TextBlock(BlockKind.Heading) { Level = level, Raw = text };
    }

    private static bool IsRule(string line)
    {
        char sign = '\0';
        int count = 0;
        foreach (char c in line)
        {
            if (c == ' ') continue;
            if (c is not ('-' or '*' or '_') || (count > 0 && c != sign)) return false;
            sign = c;
            count++;
        }

        return count >= 3;
    }

    /// <summary>The start of an item: "- ", "* ", "+ ", "1. " or "1) ".</summary>
    private static bool Marker(string line, out char kind, out int number, out int content)
    {
        (kind, number, content) = ('\0', -1, 0);
        int indent = Indent(line), i = indent;
        if (i >= line.Length) return false;
        if (line[i] is '-' or '*' or '+') kind = line[i++];
        else
        {
            while (i < line.Length && i - indent < 9 && char.IsAsciiDigit(line[i])) i++;
            if (i == indent || i >= line.Length || line[i] is not ('.' or ')')) return false;
            number = int.Parse(line.AsSpan(indent, i - indent), NumberStyles.None, CultureInfo.InvariantCulture);
            kind = line[i++];
        }

        if (i < line.Length && line[i] != ' ') return false;
        int spaces = 0;
        while (i + spaces < line.Length && line[i + spaces] == ' ') spaces++;
        content = i + (i + spaces >= line.Length || spaces > 4 ? 1 : spaces);
        return true;
    }

    /// <summary>True when the line ends a paragraph above it.</summary>
    private static bool Starts(string line)
    {
        int indent = Indent(line);
        if (indent == line.Length) return true;
        if (indent >= 4) return false;
        if (line[indent] == '>' || Fence(line, indent, out _, out _, out _) || Heading(line, indent) is not null || IsRule(line)) return true;
        // A sentence can go on with a number, for example a year with a point. Only "1." starts a list there.
        return Marker(line, out _, out int number, out int content) && content < line.Length && number is -1 or 1;
    }

    // ------------------------------------------------------------------ the blocks

    private static int Paragraph(List<string> lines, int i, List<TextBlock> blocks)
    {
        var text = new StringBuilder(lines[i].TrimStart());
        for (i++; i < lines.Count; i++)
        {
            string line = lines[i];
            int indent = Indent(line);
            if (indent < 4 && indent < line.Length && line[indent] is '=' or '-' && line.AsSpan().Trim(' ').Trim(line[indent]).IsEmpty && (line[indent] == '=' || line.TrimEnd().Length - indent >= 2))
            {
                blocks.Add(new TextBlock(BlockKind.Heading) { Level = line[indent] == '=' ? 1 : 2, Raw = text.ToString().TrimEnd() });
                return i + 1;
            }

            if (Starts(line) || Sides(lines, i) is not null) break;
            text.Append('\n').Append(line, indent, line.Length - indent);
        }

        blocks.Add(new TextBlock(BlockKind.Paragraph) { Raw = text.ToString().TrimEnd() });
        return i;
    }

    private static int Indented(List<string> lines, int i, List<TextBlock> blocks)
    {
        int start = i, end = i;
        for (; i < lines.Count && (IsBlank(lines[i]) || Indent(lines[i]) >= 4); i++)
            if (!IsBlank(lines[i])) end = i + 1;
        blocks.Add(new TextBlock(BlockKind.Code) { Raw = string.Join('\n', lines[start..end].Select(line => line.Length > 4 ? line[4..] : string.Empty)) });
        return end;
    }

    private static int Fenced(List<string> lines, int i, int indent, char sign, int length, string language, List<TextBlock> blocks)
    {
        int start = ++i;
        for (; i < lines.Count; i++)
        {
            string line = lines[i];
            int own = Indent(line), count = own;
            while (count < line.Length && line[count] == sign) count++;
            if (own < 4 && count - own >= length && line.AsSpan(count).Trim(' ').IsEmpty) break;
        }

        var code = new TextBlock(BlockKind.Code) { Name = language, Raw = string.Join('\n', lines[start..Math.Min(i, lines.Count)].Select(line => line[Math.Min(indent, Indent(line))..])) };
        if (language == "mermaid")
        {
            code.Chart = MermaidReader.Read(code.Raw, out _);
            // While the text still comes in, its last line is not complete. The chart waits for it and does not become code again.
            if (code.Chart is null && i >= lines.Count && code.Raw.LastIndexOf('\n') is > 0 and var last) code.Chart = MermaidReader.Read(code.Raw[..last], out _);
        }

        blocks.Add(code);
        return i + 1;
    }

    private int Quote(List<string> lines, int i, List<TextBlock> blocks, int depth)
    {
        var inside = new List<string>();
        for (; i < lines.Count; i++)
        {
            string line = lines[i];
            int indent = Indent(line);
            if (indent < 4 && indent < line.Length && line[indent] == '>')
                inside.Add(line[Math.Min(line.Length, indent + (indent + 1 < line.Length && line[indent + 1] == ' ' ? 2 : 1))..]);
            else if (inside.Count > 0 && !IsBlank(inside[^1]) && !Starts(line)) inside.Add(line.TrimStart()); // the sign can be left out inside of a paragraph
            else break;
        }

        // "> [!NOTE]" is a message, not a quote.
        string name = string.Empty;
        string first = inside[0].Trim();
        if (first.StartsWith("[!", StringComparison.Ordinal) && first.EndsWith(']') && first[2..^1].ToUpperInvariant() is "NOTE" or "TIP" or "IMPORTANT" or "WARNING" or "CAUTION" or "INFO")
        {
            name = first[2..^1].ToUpperInvariant();
            inside.RemoveAt(0);
        }

        blocks.Add(new TextBlock(BlockKind.Quote) { Name = name, Children = Blocks(inside, depth + 1) });
        return i;
    }

    private int Items(List<string> lines, int i, List<TextBlock> blocks, int depth)
    {
        Marker(lines[i], out char kind, out int number, out _);
        var list = new TextBlock(BlockKind.List) { Level = number };
        while (i < lines.Count && Indent(lines[i]) < 4 && !IsRule(lines[i]) && Marker(lines[i], out char own, out _, out int content) && own == kind)
        {
            int start = Indent(lines[i]);
            var inside = new List<string> { lines[i].Length > content ? lines[i][content..] : string.Empty };
            bool blank = false;
            for (i++; i < lines.Count; i++)
            {
                string line = lines[i];
                int indent = Indent(line);
                if (indent == line.Length)
                {
                    blank = true;
                    inside.Add(string.Empty);
                }
                else if (indent >= content || (indent >= start + 2 && Marker(line, out _, out _, out _)))
                {
                    // Many people put two spaces before the inner list, also below "1.".
                    inside.Add(line[Math.Min(indent, content)..]);
                    blank = false;
                }
                else if (!blank && !Starts(line) && !Marker(line, out _, out _, out _)) inside.Add(line[indent..]);
                else break;
            }

            var item = new TextBlock(BlockKind.Item);
            if (inside[0].Length >= 3 && inside[0][0] == '[' && inside[0][2] == ']' && inside[0][1] is ' ' or 'x' or 'X' && (inside[0].Length == 3 || inside[0][3] == ' '))
            {
                item.Done = inside[0][1] != ' ';
                inside[0] = inside[0].Length > 4 ? inside[0][4..] : string.Empty;
            }

            item.Children = Blocks(inside, depth + 1);
            list.Children.Add(item);
            if (blank && i < lines.Count && Marker(lines[i], out char next, out _, out _) && next == kind) list.Loose = true;
        }

        blocks.Add(list);
        return i;
    }

    private int Comment(List<string> lines, int i)
    {
        int start = i;
        for (; i < lines.Count; i++)
        {
            int end = lines[i].IndexOf("-->", StringComparison.Ordinal);
            if (end < 0) continue;
            string rest = lines[i][(end + 3)..];
            if (rest.Trim().Length == 0) return i + 1;
            lines[i] = rest.TrimStart();
            return i;
        }

        // It never ends: then it is text.
        _open = Math.Min(_open, start);
        lines[start] = "\\" + lines[start].TrimStart();
        return start;
    }

    // ------------------------------------------------------------------ addresses and notes

    /// <summary>Reads "[name]: address". It is not shown.</summary>
    private bool Definition(string line, int indent)
    {
        if (line[indent] != '[' || indent + 1 >= line.Length || line[indent + 1] == '^') return false;
        int end = line.IndexOf("]:", indent, StringComparison.Ordinal);
        if (end <= indent + 1) return false;
        int at = end + 2;
        while (at < line.Length && line[at] == ' ') at++;
        if (at >= line.Length || MarkdownInline.Destination(line, ref at) is not { } address) return false;
        string title = line[at..].Trim();
        if (title.Length > 0 && title[0] is not ('"' or '\'' or '(')) return false;
        _addresses.TryAdd(MarkdownInline.Label(line[(indent + 1)..end]), address);
        return true;
    }

    /// <summary>The name of a note: "[^1]: text".</summary>
    private static string? Note(string line, int indent)
    {
        if (!line.AsSpan(indent).StartsWith("[^")) return null;
        int end = line.IndexOf("]:", indent, StringComparison.Ordinal);
        return end > indent + 2 ? line[(indent + 2)..end] : null;
    }

    private int NoteText(List<string> lines, int i, string name, List<TextBlock> blocks, int depth)
    {
        var inside = new List<string> { lines[i][(lines[i].IndexOf("]:", StringComparison.Ordinal) + 2)..].TrimStart() };
        for (i++; i < lines.Count && !IsBlank(lines[i]) && (Indent(lines[i]) >= 2 || (!Starts(lines[i]) && Note(lines[i], Indent(lines[i])) is null)); i++) inside.Add(lines[i].TrimStart());
        blocks.Add(new TextBlock(BlockKind.Note) { Name = name, Children = depth < Deepest ? Blocks(inside, depth + 1) : [] });
        return i;
    }

    // ------------------------------------------------------------------ tables

    /// <summary>The sides of the columns when a table starts at this line, or null.</summary>
    private static TextAlignment?[]? Sides(List<string> lines, int i)
    {
        if (i + 1 >= lines.Count || !lines[i].Contains('|')) return null;
        string line = lines[i + 1];
        if (line.AsSpan().IndexOfAnyExcept("|:- ") >= 0 || !line.Contains('-')) return null;
        string[] cells = Split(line);
        var sides = new TextAlignment?[cells.Length];
        for (int c = 0; c < cells.Length; c++)
        {
            string cell = cells[c];
            if (cell.Trim(':').Length == 0 || cell.Trim(':').Trim('-').Length > 0) return null;
            sides[c] = (cell[0] == ':', cell[^1] == ':') switch
            {
                (true, true) => TextAlignment.Center,
                (false, true) => TextAlignment.Right,
                (true, false) => TextAlignment.Left,
                _ => null,
            };
        }

        return Split(lines[i]).Length == cells.Length ? sides : null;
    }

    private static int Cells(List<string> lines, int i, TextAlignment?[] sides, List<TextBlock> blocks)
    {
        var table = new TextBlock(BlockKind.Table) { Sides = sides };
        for (int row = i; i < lines.Count && !IsBlank(lines[i]) && (i < row + 2 || !Starts(lines[i])); i++)
        {
            if (i == row + 1) continue;
            string[] cells = Split(lines[i]);
            Array.Resize(ref cells, sides.Length);
            table.RawRows.Add([.. cells.Select(cell => cell ?? string.Empty)]);
        }

        blocks.Add(table);
        return i;
    }

    /// <summary>The cells of a row. "\|" is a sign, not the end of a cell.</summary>
    private static string[] Split(string line)
    {
        ReadOnlySpan<char> rest = line.AsSpan().Trim(' ');
        if (rest.StartsWith("|")) rest = rest[1..];
        var cells = new List<string>();
        var cell = new StringBuilder();
        for (int i = 0; i < rest.Length; i++)
        {
            if (rest[i] == '\\' && i + 1 < rest.Length && rest[i + 1] == '|')
            {
                cell.Append('|');
                i++;
            }
            else if (rest[i] == '|')
            {
                cells.Add(cell.ToString().Trim());
                cell.Clear();
                if (i == rest.Length - 1) return [.. cells];
            }
            else cell.Append(rest[i]);
        }

        cells.Add(cell.ToString().Trim());
        return [.. cells];
    }
}
