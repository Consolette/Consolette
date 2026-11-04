using Consolette.Theming;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A tree control that displays hierarchical data with expand/collapse states.
/// </summary>
public sealed class Tree
{
    private readonly List<TreeNode> _roots = [];
    private ThemeGlyphs _glyphs = ThemeGlyphs.Unicode;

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

    /// <summary>
    /// Renders the tree into the buffer at the specified position.
    /// </summary>
    /// <param name="buffer">The buffer to render into.</param>
    /// <param name="column">The column to start rendering at (0-based).</param>
    /// <param name="row">The row to start rendering at (0-based).</param>
    /// <param name="theme">The theme to use for colors. If null, uses the current theme.</param>
    /// <returns>The number of rows used.</returns>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        theme ??= ThemeManager.Current;
        int currentRow = row;

        foreach (TreeNode root in _roots)
        {
            currentRow += RenderNode(buffer, column, currentRow, root, indent: "", isLast: true, theme);
        }

        return currentRow - row;
    }

    private int RenderNode(ScreenBuffer buffer, int column, int row, TreeNode node, string indent, bool isLast, UiTheme theme)
    {
        if (row >= buffer.Height)
            return 0;

        // Render this node
        string prefix = indent + (isLast ? _glyphs.TreeEnd + _glyphs.TreeLine : _glyphs.TreeBranch + _glyphs.TreeLine);
        int textX = column + prefix.Length;
        int availableWidth = buffer.Width - textX;

        if (availableWidth > 0)
        {
            buffer.WriteText(textX, row, node.Title, theme.TextStyle);
        }

        int rowsUsed = 1;
        row++;

        // Render children
        string childIndent = indent + (isLast ? "  " : _glyphs.TreeLine + " ");
        for (int i = 0; i < node.Children.Count; i++)
        {
            bool childIsLast = i == node.Children.Count - 1;
            if (row >= buffer.Height)
                break;

            rowsUsed += RenderNode(buffer, column, row, node.Children[i], childIndent, childIsLast, theme);
            row++;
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