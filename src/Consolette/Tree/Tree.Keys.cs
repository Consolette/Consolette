using System.Globalization;

namespace Consolette;

// A tree in a window: the user moves through it, opens and closes the branches.
public sealed partial class Tree : ILevelView
{
    private TreeLevels? _levels;
    private Action<TreeNode>? _chosen, _toggled;
    private bool _hasOwnKeys;

    private TreeLevels Levels => _levels ??= new TreeLevels(this);

    /// <summary>The branches at the top: the root, or all branches of a tree without one.</summary>
    public IReadOnlyList<TreeNode> Nodes => _hasRoot ? [_root] : _root.Children;

    /// <summary>The branch that the user is on in a window, or null before the first picture.</summary>
    public TreeNode? Current => (TreeNode?)_levels?.Current;

    /// <summary>
    /// The branch with this path, or null: <c>tree.Find("src/util")?.Fold()</c>. A path has the titles from the top to the branch.
    /// </summary>
    public TreeNode? Find(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        IReadOnlyList<TreeNode> among = Nodes;
        TreeNode? found = null;
        foreach (string part in path.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            found = null;
            foreach (TreeNode node in among)
            {
                if (node.Title != part) continue;
                (found, among) = (node, node.Children);
                break;
            }

            if (found is null) return null;
        }

        return found;
    }

    /// <summary>Folds every branch, or opens all with <c>FoldAll(false)</c>. A root alone at the top stays open.</summary>
    public Tree FoldAll(bool folded = true)
    {
        var waiting = new Stack<TreeNode>(Nodes);
        bool alone = waiting.Count == 1;
        while (waiting.TryPop(out TreeNode? node))
        {
            if (node.Children.Count > 0 || node.IsFolded) node.Fold(folded && !(alone && node.Parent is null));
            foreach (TreeNode child in node.Children) waiting.Push(child);
        }

        return this;
    }

    /// <summary>
    /// Calls the program when the user presses Enter on a branch with nothing below it: <c>.OnChoose(node => Open(node.Path))</c>.
    /// Enter opens and closes the others.
    /// </summary>
    public Tree OnChoose(Action<TreeNode> chosen)
    {
        _chosen = chosen;
        return this;
    }

    /// <summary>
    /// Calls the program when the user opens or folds a branch, see <see cref="TreeNode.IsFolded"/>. It can add branches then: a branch that is
    /// folded has a sign also with nothing below it, so a large tree is read only where somebody looks.
    /// </summary>
    public Tree OnToggle(Action<TreeNode> toggled)
    {
        _toggled = toggled;
        return this;
    }

    /// <summary>
    /// Gives a key of your own main loop to the tree: the arrows move, open and close, Enter and the space bar switch, + opens everything and -
    /// closes it. Returns false when the key means nothing here. <c>UI.FullScreen(() => tree)</c> does it by itself.
    /// </summary>
    public bool HandleKey(ConsoleKeyInfo key)
    {
        _hasOwnKeys = true;
        return Levels.Take(key);
    }

    /// <summary>
    /// Shows the tree on the whole window, and the user opens and closes the branches until q or Esc. In a pipe, in a file and in a very simple terminal it
    /// is printed. Ctrl+C throws <see cref="OperationCanceledException"/>.
    /// </summary>
    public void Browse(CancellationToken cancellationToken = default) => LevelBrowser.Show(this, TitleText, cancellationToken);

    bool IKeyTaker.HasFocus { get => _levels?.HasFocus == true; set => Levels.HasFocus = value; }

    bool IKeyTaker.TakeKey(ConsoleKeyInfo key) => Levels.Take(key);

    bool IKeyTaker.TakeClick(UiClick click) => Levels.Click(click);

    IEnumerable<(string Key, string Text)> IKeyTaker.Keys => Levels.Keys;

    LevelList ILevelView.Levels => Levels;

    bool ILevelView.HasLevels => true;

    bool ILevelView.HasOwnKeys => _hasOwnKeys;

    internal override bool WantsHeight => UiScreen.TakesKeys(this);

    /// <summary>Draws the lines of a tree that are in the window.</summary>
    private sealed class TreeLevels(Tree tree) : LevelList
    {
        protected override int Tops => tree._hasRoot ? 1 : tree._root.Children.Count;

        protected override ILevelNode Top(int index) => tree._hasRoot ? tree._root : tree._root.Children[index];

        protected override int Deepest => DeepestLevel;

        protected override bool Listens => tree._chosen is not null;

        protected override bool Choose(ILevelNode node)
        {
            tree._chosen?.Invoke((TreeNode)node);
            return Listens;
        }

        protected override void Toggled(ILevelNode node) => tree._toggled?.Invoke((TreeNode)node);

        protected override LineRows DrawLine(int line, int width, UiTheme theme)
        {
            TreeStyle style = tree._style;
            LevelLine own = Lines[line];
            (Row first, Row next) = Lead(line, theme);
            if (own.Kind == LevelKind.Deep) return new LineRows([first.Put(Said("… more levels"), theme.MutedStyle)], first.Columns());

            var node = (TreeNode)own.Node;
            bool parent = node.Children.Count > 0;
            string mark = node.IsFolded ? style.FoldedMark ?? Closed : !parent ? style.LeafMark : style.ParentMark.Length > 0 ? style.ParentMark : Opened;
            int start = first.Columns();
            first.Put(mark, tree.MarkStyle(parent, own.Level, theme));
            if (style.Numbers) first.Put(Number(line), theme.MutedStyle);
            int used = first.Columns();

            string hidden = node.IsFolded && parent ? "  " + Hidden(node.Children.Count, CodeText.Dots(theme, tree.IsAscii)) : string.Empty;
            if (width - used - hidden.Length < LeastRoom && CharacterWidth.Width(node.Title) + hidden.Length > width - used) hidden = string.Empty; // the name is more important
            int room = width - used - hidden.Length;
            List<Row> content = node.Content(theme, tree.TitleStyle(parent, own.Level, theme), Math.Max(1, room), tree._cut || room < LeastRoom);
            var rows = new List<Row>(content.Count) { first.Put(content[0]).Put(hidden, theme.MutedStyle) };
            for (int i = 1; i < content.Count; i++) rows.Add(new Row(next).Pad(used).Put(content[i]));
            return new LineRows(rows, Math.Min(start, width - 1));
        }

        protected override List<Row> SayLine(int line, int width, UiTheme theme)
        {
            LevelLine own = Lines[line];
            if (own.Kind == LevelKind.Deep) return [RowKit.Of(Said("… more levels"), theme.MutedStyle)];
            var node = (TreeNode)own.Node;
            List<Row> rows = node.Content(theme, theme.TextStyle, width, cut: false);
            if (!node.IsFolded) return rows;
            string closed = node.Children.Count > 0 ? Said($"closed, {node.Children.Count} inside") : Said("closed");
            return [new Row(rows[0]).Put(", " + closed, theme.MutedStyle), .. rows.GetRange(1, rows.Count - 1)];
        }

        /// <summary>The lines of the levels: in front of the title, and in front of the rows below it.</summary>
        private (Row First, Row Next) Lead(int line, UiTheme theme)
        {
            var way = new List<int>();
            for (int up = line; up >= 0; up = Lines[up].Up) way.Add(up);
            Row first = [], next = [];
            for (int i = way.Count - 1; i >= 0; i--)
            {
                LevelLine step = Lines[way[i]];
                if (step.Level == 0) continue;
                UiStyle color = tree.LineStyle(step.Level, theme);
                first = new Row(next).Put(step.IsLast ? tree._style.End : tree._style.Branch, color);
                next.Put(step.IsLast ? RowKit.Space(tree._style.Line.Length) : tree._style.Line, color);
            }

            return (first, next);
        }

        /// <summary>"1.2.1 ", counted from the top. A root has no number.</summary>
        private string Number(int line)
        {
            string number = string.Empty;
            for (int up = line; up >= 0; up = Lines[up].Up)
            {
                if (Lines[up].Level > 0 || !tree._hasRoot) number = (Lines[up].Index + 1).ToString(CultureInfo.InvariantCulture) + (number.Length > 0 ? "." : string.Empty) + number;
            }

            return number.Length > 0 ? number + " " : number;
        }
    }
}
