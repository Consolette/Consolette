using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Shows data with levels, such as folders or menus:
/// <c>new Tree("shop").Add("src", src => src.Leaf("Program.cs")).Leaf("README.md")</c>.
/// A branch is a text or any other component, for example a table. Long texts wrap; <see cref="Shorten"/> keeps them in one row.
/// </summary>
public sealed partial class Tree : UiBlock<Tree>
{
    private readonly TreeNode _root = new(new StyledLine(string.Empty)) { IsHead = true };
    private readonly bool _hasRoot;
    private bool _isOne; // made from one item, and not from a list of them
    private TreeStyle _style { get => UI.Plain ? PlainLooks.Tree : field; set; } = TreeStyles.Rounded;
    private bool _ascii, _cut;

    /// <summary>A tree without a common root: every branch starts at the left side.</summary>
    public Tree()
    {
    }

    /// <summary>A tree that starts with one root.</summary>
    public Tree(UiComponent root)
    {
        _root = new TreeNode(root);
        _hasRoot = true;
    }

    /// <summary>Adds a branch and returns it, so the next <c>Add</c> can go below it.</summary>
    public TreeNode Add(UiComponent title) => _root.Add(title);

    /// <summary>Adds a branch with everything below it and returns the tree.</summary>
    public Tree Add(UiComponent title, Action<TreeNode> below)
    {
        _root.Add(title, below);
        return this;
    }

    /// <summary>Adds branches with nothing below them and returns the tree.</summary>
    public Tree Leaf(IEnumerable<string> titles)
    {
        _root.AddRange(titles);
        return this;
    }

    /// <summary>Adds branches with nothing below them and returns the tree.</summary>
    public Tree Leaf(params IEnumerable<UiComponent> titles)
    {
        _root.Leaf(titles);
        return this;
    }

    /// <summary>Only ASCII characters.</summary>
    public Tree Ascii(bool ascii = true)
    {
        _ascii = ascii;
        return this;
    }

    /// <summary>Keeps every text in one row. A longer one ends with "…".</summary>
    public Tree Shorten(bool shorten = true)
    {
        _cut = shorten;
        return this;
    }

    /// <summary>Applies a preset from <see cref="TreeStyles"/>.</summary>
    public Tree Style(TreeStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>
    /// A tree from your own objects: <c>Tree.From(root, f => f.Name, f => f.Children)</c>. A branch is a text or any component. An item that is below
    /// itself begins with "↺".
    /// </summary>
    public static Tree From<T>(T root, Func<T, UiComponent> show, Func<T, IEnumerable<T>?> children) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(root);
        Tree tree = From([root], show, children);
        tree._isOne = true;
        return tree;
    }

    /// <summary>A tree with several roots from your own objects.</summary>
    public static Tree From<T>(IEnumerable<T> roots, Func<T, UiComponent> show, Func<T, IEnumerable<T>?> children) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(show);
        ArgumentNullException.ThrowIfNull(children);
        var tree = new Tree();
        // The way from the root to the item. The same object again would never end.
        var way = new HashSet<object>(typeof(T).IsValueType || typeof(T) == typeof(string) ? EqualityComparer<object>.Default : ReferenceEqualityComparer.Instance);
        foreach (T root in roots) Fill(tree._root, root);
        return tree;

        void Fill(TreeNode parent, T item)
        {
            if (way.Count >= DeepestLevel)
            {
                parent.Add(UI.Line().Muted(Said("… more levels")));
                return;
            }

            if (!way.Add(item))
            {
                parent.Add(show(item).AsText is { } line ? UI.Line().Muted("↺ ").Append(line) : new Columns(UI.Line().Muted("↺"), show(item)).Gap(1));
                return;
            }

            TreeNode node = parent.Add(show(item));
            node.Item = item;
            foreach (T child in children(item) ?? []) Fill(node, child);
            way.Remove(item);
        }
    }

    /// <summary>Nobody reads a tree that is deeper, and children that are made new every time would never end.</summary>
    private const int DeepestLevel = 200;

    /// <summary>With less room than this a text is cut: a tower of single letters cannot be read.</summary>
    private const int LeastRoom = 8;

    /// <summary>A tree from paths: <c>Tree.FromPaths(["src/app.cs", "src/util/text.cs", "README.md"])</c>.</summary>
    public static Tree FromPaths(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var tree = new Tree();
        var known = new Dictionary<string, TreeNode>(StringComparer.Ordinal);
        foreach (string path in paths)
        {
            TreeNode parent = tree._root;
            string key = string.Empty;
            foreach (string part in path.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            {
                if (part == ".") continue;
                key += "/" + part;
                if (!known.TryGetValue(key, out TreeNode? node)) known[key] = node = parent.Add(part);
                parent = node;
            }
        }

        return tree;
    }

    private static readonly char[] Separators = ['/', '\\'];

    internal override bool HasData => true;

    internal override void WriteData(DataWriter data)
    {
        if (_hasRoot) _root.WriteData(data);
        else if (_isOne && _root.Children is [var only]) only.WriteData(data);
        else data.List(_root.Children, branch => branch.WriteData(data));
    }

    private protected override bool IsAscii => _style.Ascii || _ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => Layout(width, 0, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme) =>
        !UiScreen.TakesKeys(this) ? Whole(width, theme) : UiScreen.IsSpoken ? Levels.Say(width, theme) : Levels.Draw(width, height, theme);

    /// <summary>All rows, as they are printed.</summary>
    private List<Row> Whole(int width, UiTheme theme)
    {
        var rows = new List<Row>();
        if (_hasRoot) Put(_root, string.Empty, [], [], 0);
        else for (int i = 0; i < _root.Children.Count; i++) Put(_root.Children[i], $"{i + 1}", [], [], 0);
        return rows;

        void Put(TreeNode node, string number, Row first, Row next, int level)
        {
            bool parent = node.Children.Count > 0;
            string mark = node.IsFolded ? _style.FoldedMark ?? "+ " : parent ? _style.ParentMark : _style.LeafMark;
            Row lead = new Row(first).Put(mark, MarkStyle(parent, level, theme));
            if (_style.Numbers && number.Length > 0) lead.Put(number + " ", theme.MutedStyle);
            int used = lead.Columns();

            // A component can have many rows: the lines of the levels above go along beside it.
            Row below = [.. next];
            List<Row> content = node.Content(theme, TitleStyle(parent, level, theme), Math.Max(1, width - used), _cut || width - used < LeastRoom);
            rows.Add(lead.Put(content[0]));
            for (int i = 1; i < content.Count; i++) rows.Add(new Row(below).Pad(used).Put(content[i]));

            if (node.IsFolded) return;
            if (parent && level == DeepestLevel)
            {
                // Paths can go deeper too, and the stack has an end.
                rows.Add(new Row(below).Put(_style.End, LineStyle(level + 1, theme)).Put(Said("… more levels"), theme.MutedStyle).Cut(width));
                return;
            }

            for (int i = 0; i < node.Children.Count; i++)
            {
                bool last = i == node.Children.Count - 1;
                UiStyle color = LineStyle(level + 1, theme);
                Row branch = new Row(below).Put(last ? _style.End : _style.Branch, color);
                Row after = new Row(below).Put(last ? RowKit.Space(_style.Line.Length) : _style.Line, color);
                Put(node.Children[i], number.Length > 0 ? $"{number}.{i + 1}" : $"{i + 1}", branch, after, level + 1);
            }
        }
    }

    private UiStyle LineStyle(int level, UiTheme theme) => _style.Paint == TreePaint.Levels ? theme.SeriesColor(level - 1) : theme.MutedStyle;

    private UiStyle MarkStyle(bool parent, int level, UiTheme theme) =>
        _style.Paint == TreePaint.Levels ? theme.SeriesColor(level) : parent ? theme.AccentStyle : theme.MutedStyle;

    private UiStyle TitleStyle(bool parent, int level, UiTheme theme)
    {
        if (!parent) return _style.LeafColor is { } own ? own : _style.MutedLeaves ? theme.MutedStyle : theme.TextStyle;
        UiStyle style = _style.Paint switch
        {
            TreePaint.Levels => theme.SeriesColor(level),
            TreePaint.Parents => theme.AccentStyle,
            _ => theme.TextStyle,
        };
        if (_style.ParentColor is { } color) style = color;
        return _style.BoldParents ? style.Bold() : style;
    }

    /// <summary>Draws the tree into the buffer at (column, row) and returns the rows used.</summary>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        using IDisposable? scope = theme is null ? null : ThemeManager.Use(theme);
        return RenderComponent(buffer, column, row, buffer.Width - column, buffer.Height - row);
    }
}

/// <summary>One branch of a <see cref="Tree"/>.</summary>
public sealed class TreeNode : ILevelNode
{
    private readonly List<TreeNode> _children = [];
    private readonly UiComponent _title;
    private TreeNode? _above;
    private bool _given; // folded by the program, not by the user

    internal TreeNode(UiComponent title) => _title = title ?? throw new ArgumentNullException(nameof(title));

    /// <summary>The text of the branch without colors.</summary>
    public string Title => _title.AsText is { } line ? line.PlainText : _title.ToText();

    /// <summary>The branches below this one.</summary>
    public IReadOnlyList<TreeNode> Children => _children;

    /// <summary>The branch above this one, or null at the top.</summary>
    public TreeNode? Parent => _above is { IsHead: false } ? _above : null;

    /// <summary>The titles from the top to this branch: <c>src/util/text.cs</c>. See <see cref="Tree.Find"/>.</summary>
    public string Path
    {
        get
        {
            string path = Title;
            for (TreeNode? up = Parent; up is not null; up = up.Parent) path = up.Title + "/" + path;
            return path;
        }
    }

    /// <summary>Your own object, when the tree was made with <c>Tree.From(…)</c>.</summary>
    public object? Item { get; internal set; }

    /// <summary>True when the branches below are hidden.</summary>
    public bool IsFolded { get; private set; }

    /// <summary>True for the invisible one that holds the branches of a tree without a root.</summary>
    internal bool IsHead { get; init; }

    /// <summary>Adds a branch below this one and returns the new branch.</summary>
    public TreeNode Add(UiComponent title)
    {
        var child = new TreeNode(title) { _above = this };
        _children.Add(child);
        return child;
    }

    /// <summary>Adds a branch with everything below it and returns this branch, so you can go on beside it.</summary>
    public TreeNode Add(UiComponent title, Action<TreeNode> below)
    {
        ArgumentNullException.ThrowIfNull(below);
        below(Add(title));
        return this;
    }

    /// <summary>Adds branches with nothing below them and returns this branch.</summary>
    public TreeNode Leaf(IEnumerable<string> titles) => AddRange(titles);

    /// <summary>Adds branches with nothing below them and returns this branch.</summary>
    public TreeNode Leaf(params IEnumerable<UiComponent> titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        foreach (UiComponent title in titles) Add(title);
        return this;
    }

    /// <summary>Adds several branches below this one.</summary>
    public TreeNode AddRange(IEnumerable<string> titles)
    {
        ArgumentNullException.ThrowIfNull(titles);
        foreach (string title in titles) Add(title);
        return this;
    }

    /// <summary>Hides the branches below; a sign says that there are more.</summary>
    public TreeNode Fold(bool folded = true)
    {
        IsFolded = _given = folded;
        return this;
    }

    /// <summary>Writes the branch for another program: its name and everything below it, also when it is folded.</summary>
    internal void WriteData(DataWriter data) => data.Object(() =>
    {
        data.Pair("name", _title);
        data.Name("children");
        data.List(_children, child => child.WriteData(data));
    });

    string ILevelNode.Name => Title;

    ILevelNode? ILevelNode.Up => Parent;

    int ILevelNode.Count => _children.Count;

    int ILevelNode.Size => _children.Count;

    ILevelNode ILevelNode.this[int index] => _children[index];

    bool ILevelNode.IsClosed { get => IsFolded; set => IsFolded = value; }

    bool ILevelNode.WasClosed => _given;

    /// <summary>The rows of the title. A text wraps, or stays in one row and ends with "…".</summary>
    internal List<Row> Content(UiTheme theme, UiStyle style, int width, bool cut)
    {
        if (_title.AsText is not { } line) return _title.RowsFor(width) is { Count: > 0 } rows ? rows : [[]];
        return !cut || line.PlainText.Contains('\n') ? line.Layout(width, style) : [line.Row(theme, style).Cut(width)];
    }
}
