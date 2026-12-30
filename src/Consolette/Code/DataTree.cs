namespace Consolette;

/// <summary>How data with levels is written down.</summary>
public enum DataShape
{
    /// <summary>With braces and brackets, like in a program.</summary>
    Braces,

    /// <summary>A tree with lines from every name to its values.</summary>
    Tree,

    /// <summary>One name in a row, deeper levels further to the right, no signs.</summary>
    Outline,

    /// <summary>The whole way to every value in one row: <c>customer.city = "London"</c>. Good for searching.</summary>
    Paths,
}

/// <summary>A value with a name, or a group of values: the common form of JSON and of objects.</summary>
internal sealed class DataNode : ILevelNode
{
    public string Name = string.Empty;
    public string Text = string.Empty; // the value; a group has none
    public CodePart Part;
    public string Type = string.Empty; // the type of a group
    public bool IsItem;                // the name is only the number in a list
    public bool IsList;
    public List<DataNode>? Children;
    public int Count;                  // all children, also those that are not here
    public bool Endless;               // nobody knows how many there are, for example in a query
    public bool Folded;                // the children are hidden, or were never read
    public bool Given;                 // the program wants it folded
    public bool IsExtended;            // the user has read more children than the program shows
    public bool IsSecret;              // dots stand here, and nobody gets the value
    public object? Source;             // the value itself, to read what was left out
    public DataNode? Above;

    /// <summary>Adds a child.</summary>
    public void Put(DataNode child)
    {
        child.Above = this;
        Children!.Add(child);
    }

    /// <summary>Folds it because it is too deep.</summary>
    public void LeaveOut() => Folded = Given = true;

    string ILevelNode.Name => Name;

    ILevelNode? ILevelNode.Up => Above;

    int ILevelNode.Count => Children?.Count ?? 0;

    int ILevelNode.Size => Children is null ? 0 : Count;

    ILevelNode ILevelNode.this[int index] => Children![index];

    bool ILevelNode.IsClosed { get => Folded; set => Folded = value; }

    bool ILevelNode.WasClosed => Given;

    /// <summary>The way to the node in one row: <c>customer.city</c>, <c>items[0].name</c>. The whole of the data has an empty one.</summary>
    public string Path
    {
        get
        {
            var way = new List<string>();
            for (DataNode node = this; node.Above is not null; node = node.Above) way.Add(node.Step);
            if (way.Count == 0) return string.Empty;
            var path = new System.Text.StringBuilder(way[^1]);
            for (int i = way.Count - 2; i >= 0; i--) path.Append(Point(way[i])).Append(way[i]);
            return path.ToString();
        }
    }

    /// <summary>The last part of the way.</summary>
    public string Step => IsItem ? $"[{Name}]" : Name.AsSpan().ContainsAny(" .[]\"") ? $"[{Quoted(Name)}]" : Name;

    /// <summary>What stands between two parts of the way.</summary>
    public static string Point(string step) => step.StartsWith('[') ? string.Empty : ".";

    /// <summary>The node at the end of a way, or null.</summary>
    public DataNode? Find(string path)
    {
        DataNode here = this;
        for (int at = 0; at < path.Length;)
        {
            DataNode? next = null;
            int start = at > 0 && path[at] == '.' ? at + 1 : at;
            foreach (DataNode child in here.Children ?? [])
            {
                string step = child.Step;
                int end = start + step.Length;
                if (string.CompareOrdinal(path, start, step, 0, step.Length) != 0 || (end < path.Length && path[end] is not ('.' or '['))) continue;
                (next, at) = (child, end);
                break;
            }

            if (next is null || at == start) return null;
            here = next;
        }

        return here;
    }

    /// <summary>What stands for a value that nobody may see.</summary>
    public const string Dots = "••••••";

    /// <summary>A value that nobody may see.</summary>
    public static DataNode Secret(string name) => new() { Name = name, Text = Dots, Part = CodePart.Sign, IsSecret = true };

    public static DataNode Value(string name, string text, CodePart part) => new() { Name = name, Text = text, Part = part };

    /// <summary>A text in quotes. Line ends and quotes are written with a backslash, so the text stays in one row.</summary>
    public static string Quoted(string text)
    {
        if (!text.AsSpan().ContainsAny('"', '\\') && !text.AsSpan().ContainsAnyInRange('\0', '\x1f') && !text.AsSpan().ContainsAnyInRange('\x7f', '\x9f')) return $"\"{text}\"";
        var quoted = new System.Text.StringBuilder("\"", text.Length + 8);
        foreach (char c in text)
        {
            _ = c switch
            {
                '"' => quoted.Append("\\\""),
                '\\' => quoted.Append(@"\\"),
                '\n' => quoted.Append("\\n"),
                '\r' => quoted.Append("\\r"),
                '\t' => quoted.Append("\\t"),
                < ' ' or (>= '\x7f' and <= '\x9f') => quoted.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture)),
                _ => quoted.Append(c),
            };
        }

        return quoted.Append('"').ToString();
    }
}

/// <summary>Writes a <see cref="DataNode"/> as rows, in one of the four shapes.</summary>
internal sealed partial class DataRows(UiTheme theme, int width, bool json)
{
    private readonly CodePaint _paint = CodePaint.For(theme);
    private readonly List<Row> _rows = [];

    /// <summary>Rows that go on with the value of the row above.</summary>
    public HashSet<int> Followers { get; } = [];

    /// <summary>Lines that show which rows belong together.</summary>
    public bool Guides { get; init; }

    /// <summary>What fits into one row stays in one row.</summary>
    public bool Compact { get; init; }

    /// <summary>A long line stays whole, for a pipe. Only what is folded looks at the width.</summary>
    public bool Whole { get; init; }

    public List<Row> Of(DataNode root, DataShape shape)
    {
        if (root.Children is null)
        {
            Add([], new Row(), Value(root));
            return _rows;
        }

        if (root.Folded)
        {
            _rows.Add(shape is DataShape.Tree or DataShape.Outline ? Label(root, size: true) : Inline(root, width)!);
            return _rows;
        }

        switch (shape)
        {
            case DataShape.Tree: Tree(root); break;
            case DataShape.Outline: Outline(root, []); break;
            case DataShape.Paths: Paths(root, string.Empty); break;
            default: Braces(root, [], last: true); break;
        }

        return _rows;
    }

    // ------------------------------------------------------------------ parts

    /// <summary>The sign for something that is left out.</summary>
    public string Dots { get; init; } = "…";

    private Row Part(string text, CodePart part) => RowKit.Of(Dots.Length > 1 && !Whole ? text.Replace("…", Dots, StringComparison.Ordinal) : text, _paint[part]);

    private Row Value(DataNode node) => Part(node.Text, node.Part);

    private Row More(DataNode node) => Part(node.Endless ? Said("… more") : Said($"… {node.Count - node.Children!.Count} more"), CodePart.Comment);

    private Row Name(DataNode node) => Part(node.IsItem ? $"[{node.Name}]" : node.Name, node.IsItem ? CodePart.Sign : CodePart.Property);

    /// <summary>The type and the size of a group whose values stand below it.</summary>
    private Row Label(DataNode node, bool size)
    {
        var row = Part(node.Type == node.Name ? string.Empty : node.Type, CodePart.Type);
        if (node.Endless) return node.Folded ? row.Put(row.Count > 0 ? "  " : "", default).Put(Dots, theme.MutedStyle) : row;
        if (!size && !node.Folded) return row;
        return row.Put(row.Count > 0 ? "  " : "", default).Put(node.Folded ? Dots + " " : "", theme.MutedStyle).Put(SizeOf(node));
    }

    /// <summary>"3 items", or nothing when nobody knows it.</summary>
    private Row SizeOf(DataNode node) => node.Endless ? [] : RowKit.Of(
        node.IsList ? node.Count == 1 ? Said("1 item") : Said($"{node.Count} items") : node.Count == 1 ? Said("1 value") : Said($"{node.Count} values"), theme.MutedStyle);

    /// <summary>Adds a value behind its name. A long value goes on in the next rows, below its first letter.</summary>
    private void Add(Row lead, Row name, Row value, Row? below = null, int column = 0)
    {
        Row row = new Row().Put(lead).Put(name);
        if (column > 0) row.Pad(lead.Columns() + column);
        int start = row.Columns(), room = width - start;
        if (value.Columns() <= room)
        {
            _rows.Add(row.Put(value));
            return;
        }

        Row next = new Row().Put(below ?? lead);
        if (room < 12 && start > 0)
        {
            _rows.Add(row); // no room beside the name
            next.Pad(Math.Min(next.Columns() + 2, width / 2));
            room = Math.Max(1, width - next.Columns());
            foreach (Row line in TextLayout.Wrap(value, room)) Follow(new Row().Put(next).Put(line));
            return;
        }

        next.Pad(start);
        bool first = true;
        foreach (Row line in TextLayout.Wrap(value, room))
        {
            if (first) _rows.Add(row.Put(line));
            else Follow(new Row().Put(next).Put(line));
            first = false;
        }
    }

    private void Follow(Row row)
    {
        Followers.Add(_rows.Count);
        _rows.Add(row);
    }

    // ------------------------------------------------------------------ one row

    /// <summary>The group in one row, when it is small enough, or null.</summary>
    private Row? Inline(DataNode node, int room)
    {
        if (node.Children is null) return Value(node);
        if (node.Folded) return Part(node.IsList ? "[" : "{", CodePart.Sign).Put(node.Endless ? $" {Dots} " : $" {Dots} {node.Count} ", _paint[CodePart.Comment]).Put(node.IsList ? "]" : "}", _paint[CodePart.Sign]);
        if (node.Children.Count == 0) return Part(node.IsList ? "[]" : "{}", CodePart.Sign);
        if (node.Children.Count * 3 > room || (!Compact && (!node.IsList || node.Children.Any(child => child.Children is { Count: > 0 })))) return null;

        var row = new Row();
        if (!json && !node.IsList && node.Type.Length > 0) row.Put(node.Type + " ", _paint[CodePart.Type]);
        row.Put(node.IsList ? "[" : "{ ", _paint[CodePart.Sign]);
        int used = row.Columns() + 2;
        for (int i = 0; i < node.Children.Count; i++)
        {
            DataNode child = node.Children[i];
            if (i > 0) row.Put(", ", _paint[CodePart.Sign]);
            Row name = InlineName(child);
            if (Inline(child, room - used - name.Columns()) is not { } value) return null;
            used += name.Columns() + value.Columns() + 2;
            if (used > room + 2) return null;
            row.Put(name).Put(value);
        }

        if (node.Count > node.Children.Count) row.Put(", ", _paint[CodePart.Sign]).Put(More(node));
        row.Put(node.IsList ? "]" : " }", _paint[CodePart.Sign]);
        return row.Columns() <= room ? row : null;
    }

    private Row InlineName(DataNode node)
    {
        if (node.IsItem || node.Name.Length == 0 && !json) return [];
        return json
            ? Part(DataNode.Quoted(node.Name), CodePart.Property).Put(": ", _paint[CodePart.Sign])
            : Part(node.Name, CodePart.Property).Put(" = ", _paint[CodePart.Sign]);
    }

    // ------------------------------------------------------------------ the shapes

    private void Braces(DataNode node, Row lead, bool last, bool root = true)
    {
        Row name = root ? [] : InlineName(node);
        Row comma = json && !last ? Part(",", CodePart.Sign) : [];
        int room = width - lead.Columns() - name.Columns() - comma.Count;
        if (Inline(node, room) is { } small)
        {
            Row line = new Row().Put(name).Put(small).Put(comma);
            if (lead.Columns() + line.Columns() <= width) _rows.Add(new Row().Put(lead).Put(line));
            else if (json || lead.Columns() > width / 2) Long(lead, line);
            else Add(lead, name, new Row().Put(small).Put(comma));
            return;
        }

        Row open = new Row().Put(lead).Put(name);
        if (!json && node.Type.Length > 0) open.Put(node.Type + " ", _paint[CodePart.Type]);
        _rows.Add(open.Put(node.IsList ? "[" : "{", _paint[CodePart.Sign]));

        string step = width < 36 ? " " : "  ";
        Row inside = Guides ? new Row().Put(lead).Put("│", theme.BorderStyle).Put(step, default) : new Row().Put(lead).Put(step, default);
        inside = Deeper(lead, inside);
        for (int i = 0; i < node.Children!.Count; i++) Braces(node.Children[i], inside, i == node.Count - 1, root: false);
        if (node.Count > node.Children.Count) _rows.Add(new Row().Put(inside).Put(More(node)));
        _rows.Add(new Row().Put(lead).Put(node.IsList ? "]" : "}", _paint[CodePart.Sign]).Put(comma));
    }

    /// <summary>
    /// The start of the rows one level deeper. When most of the window is already used by levels, it does not move on:
    /// a value that can be read is more important than its level.
    /// </summary>
    private Row Deeper(Row lead, Row next) => next.Columns() * 3 > width * 2 ? lead : next;

    /// <summary>A line of code that is too long: it goes on behind a small sign.</summary>
    private void Long(Row lead, Row line)
    {
        if (Whole)
        {
            _rows.Add(new Row().Put(lead).Put(line));
            return;
        }

        bool first = true;
        foreach (var (part, _, _) in CodeText.Wrap(line, Math.Max(1, width - lead.Columns()), theme.MutedStyle))
        {
            if (first) _rows.Add(new Row().Put(lead).Put(part));
            else Follow(new Row().Put(lead).Put(part));
            first = false;
        }
    }

    private void Tree(DataNode root)
    {
        bool named = root.Type.Length > 0;
        if (named) _rows.Add(Label(root, root.IsList));
        Branches(root, [], top: !named);
    }

    private void Branches(DataNode node, Row lead, bool top = false)
    {
        int column = Column(node, lead.Columns() + 3), count = node.Children!.Count + (node.Count > node.Children.Count ? 1 : 0);
        for (int i = 0; i < count; i++)
        {
            bool last = i == count - 1, first = top && i == 0;
            Row own = new Row().Put(lead).Put(first ? last ? "── " : "╭─ " : last ? "╰─ " : "├─ ", theme.BorderStyle);
            Row below = new Row().Put(lead).Put(last ? "   " : "│  ", theme.BorderStyle);
            if (i == node.Children.Count)
            {
                _rows.Add(own.Put(More(node)));
                break;
            }

            DataNode child = node.Children[i];
            if (Short(child, own, column) is { } value) Add(own, Name(child), value, below, Behind(child, column));
            else
            {
                Row label = child.Folded || child.IsList || child.Type != child.Name ? Label(child, child.IsList) : [];
                own.Put(Name(child));
                if (label.Count > 0) own.Put(RowKit.Space(Math.Max(2, lead.Columns() + 3 + column - own.Columns())), default).Put(label);
                _rows.Add(own);
                if (!child.Folded) Branches(child, Deeper(lead, below));
            }
        }
    }

    private void Outline(DataNode node, Row lead)
    {
        int column = Column(node, lead.Columns());
        foreach (DataNode child in node.Children!)
        {
            int start = _rows.Count;
            Row own = child.IsItem ? new Row().Put(lead).Put("• ", theme.AccentStyle.Bold(false)) : lead;
            Row below = child.IsItem ? new Row().Put(lead).Put("  ", default) : lead;
            Row name = child.IsItem ? [] : Name(child);
            if (Short(child, own, column) is { } value)
            {
                if (child.Part == CodePart.String && child.Children is null) value = Part(Bare(child.Text), CodePart.String);
                Add(own, name, value, below, child.IsItem ? 0 : Behind(child, column));
            }
            else if (child.IsItem && child is { Folded: false, Children.Count: > 0 })
            {
                // The first value of an item stands beside its sign.
                Outline(child, below);
                _rows[start] = new Row().Put(own).Put(_rows[start].Take(below.Columns(), int.MaxValue));
            }
            else
            {
                _rows.Add(new Row().Put(own).Put(name).Put(child.Folded ? "  " : "", default).Put(child.Folded ? Label(child, true) : []));
                if (!child.Folded) Outline(child, Deeper(lead, new Row().Put(lead).Put("  ", default)));
            }
        }

        if (node.Count > node.Children.Count) _rows.Add(new Row().Put(lead).Put(More(node)));
    }

    /// <summary>A text without its quotes, when nobody can take it for a number or another value.</summary>
    private static string Bare(string quoted)
    {
        if (quoted.Length < 3 || quoted[0] != '"' || quoted[^1] != '"') return quoted;
        ReadOnlySpan<char> text = quoted.AsSpan(1, quoted.Length - 2);
        bool plain = char.IsLetter(text[0]) && text[^1] != ' ' && !text.Contains('\\') && text is not ("true" or "false" or "null");
        return plain ? text.ToString() : quoted;
    }

    /// <summary>The value of a node that needs no rows of its own, or null.</summary>
    private Row? Short(DataNode node, Row lead, int column) =>
        node.Children is null ? Value(node) : node.Folded ? null : Inline(node, width - lead.Columns() - Math.Max(column, CharacterWidth.Width(node.Name) + 2));

    /// <summary>The column where the values start: behind the longest name, as long as that leaves enough room.</summary>
    private int Column(DataNode node, int start)
    {
        int longest = 0;
        foreach (DataNode child in node.Children!)
        {
            int own = CharacterWidth.Width(child.Name) + (child.IsItem ? 2 : 0);
            if (own <= 24) longest = Math.Max(longest, own);
        }

        return width - start - longest - 2 >= 12 ? longest + 2 : 0;
    }

    /// <summary>The place of a value: in the common column, or two columns behind a name that is longer.</summary>
    private static int Behind(DataNode child, int column) => Math.Max(column, CharacterWidth.Width(child.Name) + (child.IsItem ? 4 : 2));

    private void Paths(DataNode node, string path)
    {
        foreach (DataNode child in node.Children!)
        {
            string own = child.Step, point = path.Length > 0 ? DataNode.Point(own) : string.Empty;
            if (child.Children is { Count: > 0 } && !child.Folded)
            {
                Paths(child, path + point + own);
                continue;
            }

            Row line = RowKit.Of(path + point, theme.MutedStyle).Put(own, _paint[CodePart.Property]).Put(" = ", _paint[CodePart.Sign]).Put(Inline(child, width)!);
            Long([], line);
        }

        if (node.Count > node.Children.Count) _rows.Add(RowKit.Of(path + " ", theme.MutedStyle).Put(More(node)));
    }
}
