using Consolette.Theming;
using Consolette.Rendering;
using Consolette.Style;

namespace Consolette;

/// <summary>
/// A tree control that displays hierarchical data with expand/collapse states.
/// </summary>
public sealed class Tree : IUiComponent
{
    private readonly List<TreeNode> _roots = [];
    private ThemeGlyphs _glyphs = ThemeGlyphs.Unicode;
    private TreeStyle? _style;

    /// <summary>
    /// Adds a root node to the tree.
    /// </summary>
    /// <param name="title">The title text for the node.</param>
    /// <returns>The added node, which can be used to add children.</returns>
    public TreeNode Add(string title)
    {
        var node = new TreeNode(title);
        _roots.Add(node);
        return node;
    }

    /// <summary>
    /// Sets the glyph set for tree connectors.
    /// </summary>
    /// <param name="ascii">If true, uses ASCII fallback glyphs; otherwise uses Unicode box-drawing.</param>
    public void WithAscii(bool ascii = true)
    {
        _glyphs = ascii ? ThemeGlyphs.Ascii : ThemeGlyphs.Unicode;
    }

    /// <summary>Applies a style preset (see <see cref="TreeStyles"/>). Changes connector glyphs and title styling.</summary>
    public Tree Style(TreeStyle style)
    {
        _style = style;
        return this;
    }

    /// <summary>Starts a data-bound tree: <c>Tree.From(root, f => f.Name, f => f.Children)</c>.</summary>
    public static Tree From<T>(T root, Func<T, string> nameSelector, Func<T, IEnumerable<T>> childrenSelector) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(nameSelector);
        ArgumentNullException.ThrowIfNull(childrenSelector);

        var tree = new Tree();
        BuildNode(tree, root, nameSelector, childrenSelector);
        return tree;
    }

    private static void BuildNode<T>(Tree tree, T item, Func<T, string> nameSelector, Func<T, IEnumerable<T>> childrenSelector) where T : notnull
    {
        var node = tree.Add(nameSelector(item));
        foreach (T child in childrenSelector(item))
        {
            AddChild(node, child, nameSelector, childrenSelector);
        }
    }

    private static void AddChild<T>(TreeNode parent, T item, Func<T, string> nameSelector, Func<T, IEnumerable<T>> childrenSelector) where T : notnull
    {
        var node = parent.Add(nameSelector(item));
        foreach (T child in childrenSelector(item))
        {
            AddChild(node, child, nameSelector, childrenSelector);
        }
    }

    /// <summary>Renders the tree to the console and returns the number of rows used.</summary>
    public int Print()
    {
        // Measure first so the buffer is exactly as tall as the tree.
        int height = 0;
        foreach (TreeNode root in _roots)
        {
            height += CountRows(root);
        }

        if (height == 0) return 0;

        int width = 80;
        var buffer = ScreenBuffer.Create(width, height);
        int used = Render(buffer, 0, 0);
        UI.PrintTreeRows(buffer, used);
        return used;
    }

    private static int CountRows(TreeNode node)
    {
        int rows = 1;
        foreach (TreeNode child in node.Children)
        {
            rows += CountRows(child);
        }

        return rows;
    }

    /// <summary>
    /// Renders the tree into the buffer at the specified position.
    /// </summary>
    /// <param name="buffer">The buffer to render into.</param>
    /// <param name="column">The column to start rendering at (0-based).</param>
    /// <param name="row">The row to start rendering at (0-based).</param>
    /// <param name="theme">The theme to use for colors. If null, uses the current theme.</param>
    /// <returns>The number of rows used.</returns>
    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        var buffer = ScreenBuffer.Create(Math.Max(1, availableWidth), 1);
        int rows = Render(buffer, 0, 0, ThemeManager.Current);
        int width = 0;
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < buffer.Width; col++)
            {
                if (buffer.ReadCell(col, row).Rune != new System.Text.Rune(' '))
                    width = Math.Max(width, col + 1);
            }
        }
        return (Math.Min(width, availableWidth), rows);
    }

    /// <summary>Renders the component into the buffer at (x, y), using at most (width, height).</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        int rows = Render(buffer, x, y, ThemeManager.Current);
        return Math.Min(rows, height);
    }

    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        theme ??= ThemeManager.Current;
        int currentRow = row;

        // Effective connector glyphs are resolved below via ResolveConnectors().

        UiStyle rootStyle = theme.TextStyle;
        UiStyle leafStyle = theme.TextStyle;
        if (_style is { } st)
        {
            if (st.BoldRoots) rootStyle = rootStyle.WithBold();
            if (st.AccentRoots) rootStyle = st.RootColor is { } rc ? rootStyle.WithForeground(rc) : theme.AccentStyle;
            if (st.MutedLeaves) leafStyle = st.LeafColor is { } lc ? leafStyle.WithForeground(lc) : theme.MutedStyle;
        }

        (string End, string Line, string Branch) connectors = ResolveConnectors();
        for (int i = 0; i < _roots.Count; i++)
        {
            bool rootIsLast = i == _roots.Count - 1;
            currentRow += RenderNode(buffer, column, currentRow, _roots[i], indent: "", isLast: rootIsLast, theme, connectors, rootStyle, leafStyle);
        }

        return currentRow - row;
    }

    private (string End, string Line, string Branch) ResolveConnectors()
    {
        if (_style is { } st)
        {
            if (st.Ascii || st.Family == TreeConnector.Ascii) return ("`--", "|  ", "+--");
            return st.Family switch
            {
                TreeConnector.Heavy => ("┗━ ", "┃ ", "┣━ "),   // heavy verticals
                TreeConnector.Double => ("╚═ ", "║ ", "╠═ "),  // double lines
                TreeConnector.Square => ("\\__ ", "|  ", "|__ "), // square corners
                _ => RoundConnectors(),
            };
        }

        if (_glyphs == ThemeGlyphs.Ascii) return ("`--", "|  ", "+--");
        return RoundConnectors();
    }

    /// <summary>
    /// Round connectors: End/Branch carry the horizontal stub ("└─", "├─"),
    /// Line is the vertical continuation of ancestor levels ("│ "). The stub is
    /// NOT repeated — the old code built "└" + "│" + "│ " which rendered as
    /// "└││" .
    /// </summary>
    private static (string End, string Line, string Branch) RoundConnectors() =>
        (ThemeGlyphs.Unicode.TreeEnd + "─ ", ThemeGlyphs.Unicode.TreeLine + " ", ThemeGlyphs.Unicode.TreeBranch + "─ ");

    private int RenderNode(ScreenBuffer buffer, int column, int row, TreeNode node, string indent, bool isLast, UiTheme theme, (string End, string Line, string Branch) connectors, UiStyle selfStyle, UiStyle leafStyle)
    {
        if (row >= buffer.Height)
            return 0;

        // Render this node
        bool isLeaf = node.Children.Count == 0;
        UiStyle style = isLeaf ? leafStyle : selfStyle;
        // The connector carries its own stub and spacing ("└─ ", "├─ "); Line
        // ("│ ") is only for indenting children's prefixes. Concatenating Line
        // here too was the "└││" bug .
        string prefix = _style is { FlatIndent: true }
            ? indent
            : indent + (isLast ? connectors.End : connectors.Branch);
        int textX = column + prefix.Length;
        int availableWidth = buffer.Width - textX;

        if (prefix.Length > 0 && column >= 0)
        {
            buffer.WriteText(column, row, prefix, theme.MutedStyle);
        }

        if (availableWidth > 0)
        {
            buffer.WriteText(textX, row, node.Title, style);
        }

        int rowsUsed = 1;
        row++;

        // Render children
        string childIndent = _style is { FlatIndent: true }
            ? indent + "  "
            : indent + (isLast ? "  " : connectors.Line);
        for (int i = 0; i < node.Children.Count; i++)
        {
            bool childIsLast = i == node.Children.Count - 1;
            if (row >= buffer.Height)
                break;

            bool childIsLeaf = node.Children[i].Children.Count == 0;
            int used = RenderNode(buffer, column, row, node.Children[i], childIndent, childIsLast, theme, connectors, selfStyle, childIsLeaf ? leafStyle : selfStyle);
            row += used;
            rowsUsed += used;
        }

        return rowsUsed;
    }
}

/// <summary>
/// A node in a <see cref="Tree"/>.
/// </summary>
public sealed class TreeNode
{
    private readonly List<TreeNode> _children = [];

    internal TreeNode(string title)
    {
        Title = title;
    }

    /// <summary>
    /// The title text of this node.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// The child nodes of this node.
    /// </summary>
    public IReadOnlyList<TreeNode> Children => _children;

    /// <summary>
    /// Adds a child node.
    /// </summary>
    /// <param name="title">The title text for the child.</param>
    /// <returns>The added child node, which can be used to add more children.</returns>
    public TreeNode Add(string title)
    {
        var child = new TreeNode(title);
        _children.Add(child);
        return child;
    }

    /// <summary>
    /// Adds multiple child nodes.
    /// </summary>
    /// <param name="titles">The title texts for the children.</param>
    public void AddRange(IEnumerable<string> titles)
    {
        foreach (string title in titles)
        {
            Add(title);
        }
    }
}