using Consolette.Theming;
using Consolette.Rendering;
using Consolette.Style;

namespace Consolette;

/// <summary>Shows data with levels, such as folders or menus. A text that is too long ends with ….</summary>
public sealed class Tree : UiBlock<Tree>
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

    private protected override bool IsAscii => _style is { Ascii: true } || _glyphs == ThemeGlyphs.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        TreeStyle look = _style ?? TreeStyles.Round;
        UiStyle parent = look.AccentRoots ? theme.AccentStyle : theme.TextStyle;
        if (look.RootColor is { } rootColor) parent = parent.WithForeground(rootColor);
        if (look.BoldRoots) parent = parent.WithBold();
        UiStyle leaf = look.MutedLeaves ? theme.MutedStyle : theme.TextStyle;
        if (look.LeafColor is { } leafColor) leaf = leaf.WithForeground(leafColor);

        // The three parts have the same width, so every level starts exactly below its parent.
        (string branch, string end, string line) = look switch
        {
            { FlatIndent: true } => ("  ", "  ", "  "),
            { Ascii: true } or { Family: TreeConnector.Ascii } => ("+- ", "`- ", "|  "),
            { Family: TreeConnector.Heavy } => ("┣━ ", "┗━ ", "┃  "),
            { Family: TreeConnector.Double } => ("╠═ ", "╚═ ", "║  "),
            { Family: TreeConnector.Square } => ("├─ ", "└─ ", "│  "),
            _ => ("├─ ", "╰─ ", "│  "),
        };

        var rows = new List<Row>();
        foreach (TreeNode root in _roots)
        {
            rows.Add(Rows.Of(root.Title, root.Children.Count > 0 ? parent : leaf));
            AddChildren(root, string.Empty);
        }

        return rows;

        void AddChildren(TreeNode node, string indent)
        {
            for (int i = 0; i < node.Children.Count; i++)
            {
                TreeNode child = node.Children[i];
                bool last = i == node.Children.Count - 1;
                rows.Add(Rows.Of(indent + (last ? end : branch), theme.MutedStyle).Put(child.Title, child.Children.Count > 0 ? parent : leaf));
                AddChildren(child, indent + (last ? Rows.Space(line.Length) : line));
            }
        }
    }

    /// <summary>Draws the tree into the buffer at (column, row) and returns the rows used.</summary>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        using var scope = ThemeManager.Use(theme ?? ThemeManager.Current);
        return RenderComponent(buffer, column, row, buffer.Width - column, buffer.Height - row);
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