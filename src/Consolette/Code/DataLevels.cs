using System.Globalization;

namespace Consolette;

/// <summary>How data stands in a window. The view fills it from its look.</summary>
internal readonly record struct DataLook(DataShape Shape, bool Guides, bool Compact, bool Numbers, bool Ascii, int Depth, int Items);

/// <summary>
/// JSON or an object that the user moves through: every group can be opened and closed, in all four shapes. <see cref="JsonView"/> and
/// <see cref="ObjectView"/> give the data and the look.
/// </summary>
/// <param name="json">True for JSON, where names have quotes and values end with a comma.</param>
/// <param name="read">Reads a node once more: the node, its level, the deepest level, and how many items of a list.</param>
internal sealed class DataLevels(bool json, Func<DataNode, int, int, int, DataNode> read) : LevelList
{
    /// <summary>How many items come at once when more are wanted. In a list without an end only some.</summary>
    private const int Many = 10_000, Some = 10;

    /// <summary>In a narrower window there is no room for the signs of the groups.</summary>
    private const int LeastForSigns = 12, LeastForNumbers = 24;

    private readonly List<(string? Path, bool Folded)> _wishes = []; // of the program; no path means all
    private readonly Dictionary<DataNode, int> _columns = []; // of the values in every group
    private DataNode? _root;
    private DataLook _look;
    private string _dots = "…";
    private int _digits = 2;

    /// <summary>Is called with the node that the user has chosen.</summary>
    public Action<DataNode>? OnChoose { get; set; }

    /// <summary>Is called with the group that the user has opened or closed.</summary>
    public Action<DataNode>? OnToggle { get; set; }

    /// <summary>The program gives the keys itself.</summary>
    public bool HasOwnKeys { get; private set; }

    /// <summary>The data of the last picture.</summary>
    public DataNode? Root => _root;

    /// <summary>The way to the node that the user is on.</summary>
    public string Path => ((DataNode?)Current)?.Path ?? string.Empty;

    // ------------------------------------------------------------------ the data

    /// <summary>The data for this picture. When it was read again, what the user has opened stays open. Returns the same data.</summary>
    public DataNode Show(DataNode root, in DataLook look)
    {
        if (look != _look) Forget();
        _look = look;
        if (ReferenceEquals(root, _root)) return root;
        var old = (DataLevels)MemberwiseClone(); // the same view with the old data
        _root = root;
        foreach ((string? path, bool folded) in _wishes) Wish(path, folded);
        if (old._root is not null) Carry(old);
        Forget();
        return root;
    }

    /// <summary>The program folds a group, or all of them without a path.</summary>
    public void Fold(string? path, bool folded)
    {
        if (path is null) _wishes.Clear();
        else _wishes.RemoveAll(wish => wish.Path == path);
        _wishes.Add((path, folded));
        if (_root is null) return;
        Wish(path, folded);
        Forget();
    }

    private void Wish(string? path, bool folded)
    {
        List<ILevelNode> changed = [];
        if (path is null) changed = folded ? CloseAll() : OpenBelow(AllTops());
        else if (_root!.Find(path) is { } node && CanClose(node))
        {
            SetOnly(node, folded);
            changed.Add(node);
        }

        foreach (ILevelNode node in changed) ((DataNode)node).Given = folded;
    }

    /// <summary>A key from the loop of the program.</summary>
    public bool TakeOwn(ConsoleKeyInfo key)
    {
        HasOwnKeys = true;
        return Take(key);
    }

    protected override int Tops => _root is null ? 0 : 1;

    protected override ILevelNode Top(int index) => _root!;

    protected override bool IsUnseen(ILevelNode node, int level) => _look.Shape switch
    {
        DataShape.Braces => false,
        DataShape.Tree => node.Up is null && ((DataNode)node).Type.Length == 0,
        DataShape.Outline => node.Up is null,
        _ => true,
    };

    protected override bool HasEnd(ILevelNode node) => _look.Shape == DataShape.Braces;

    protected override bool HasMore(ILevelNode node) => node is DataNode { Folded: false } data && IsShort(data);

    /// <summary>True when only the first ones of a group are here, also while it is closed.</summary>
    private static bool IsShort(DataNode node) => node.Children is { } children && (node.Endless || node.Count > children.Count);

    protected override bool IsLeftOut(ILevelNode node) => node is DataNode { Children.Count: 0, Count: > 0, Endless: false };

    protected override bool IsInline(in LevelLine line)
    {
        var node = (DataNode)line.Node;
        return node.Children is not null && Rows(RoomAt(line.Level)).FitsInLine(node, _look.Shape, line.IsLast, ColumnOf(node));
    }

    protected override bool DependsOnWidth => true;

    protected override bool Listens => OnChoose is not null;

    protected override bool Choose(ILevelNode node)
    {
        OnChoose?.Invoke((DataNode)node);
        return Listens;
    }

    protected override void Toggled(ILevelNode node) => OnToggle?.Invoke((DataNode)node);

    protected override void Load(ILevelNode node)
    {
        var data = (DataNode)node;
        if (data.Source is null) return;
        int level = LevelOf(node), here = data.Children!.Count;
        bool first = IsLeftOut(node);
        int items = first ? _look.Items : (int)Math.Min(int.MaxValue, here + (long)(data.Endless ? Math.Clamp(_look.Items, Some, Many) : Many));
        DataNode fresh = read(data, level, first ? level + 1 : Math.Max(level + 1, _look.Depth), items);
        if (fresh.Children is null) return; // the object has another value now
        if (!first) Carry(data, fresh);
        (data.Children, data.Count, data.Endless, data.IsExtended) = (fresh.Children, fresh.Count, fresh.Endless, data.IsExtended || !first);
        foreach (DataNode child in data.Children) child.Above = data;
        _columns.Remove(data);
    }

    protected override void LoadLike(ILevelNode old, ILevelNode fresh)
    {
        if (!((DataNode)old).IsExtended) return;
        for (int before = -1; IsShort((DataNode)fresh) && fresh.Count < old.Count && fresh.Count > before;)
        {
            before = fresh.Count;
            Load(fresh);
        }
    }

    // ------------------------------------------------------------------ the picture

    /// <summary>The rows in an area, or as high as they need with a height of 0. The frame is as wide as the area, so it does not move.</summary>
    public List<Row> InWindow(int width, int height, UiTheme theme, PaneStyle? frame, Row title)
    {
        if (UiScreen.IsSpoken) return title.Count == 0 ? Say(width, theme) : [.. TextLayout.Wrap(title, width), .. Say(width, theme)];
        if (frame is null)
        {
            List<Row> plain = Draw(width, height > 0 ? Math.Max(1, height - Math.Min(1, title.Count)) : 0, theme);
            return title.Count == 0 ? plain : [title, .. plain];
        }

        List<Row> rows = Draw(width - 4, height > 0 ? Math.Max(1, height - 2) : 0, theme);
        int needed = Math.Max(RowKit.Widest(rows), title.Count == 0 ? 0 : title.Columns() + 2) + 4;
        return RowKit.Frame(rows, height > 0 ? width : Math.Min(width, needed), frame, null, theme, title);
    }

    protected override void Prepare(int width, UiTheme theme)
    {
        string dots = CodeText.Dots(theme, _look.Ascii);
        if (dots == _dots) return;
        _dots = dots;
        Forget();
    }

    private bool HasNumbers => _look.Numbers && Width >= LeastForNumbers;

    private int Gutter => HasNumbers ? _digits + 3 : 0;

    /// <summary>The columns of the sign in front of a group. In a tree it stands on the line to the name.</summary>
    private int Sign => _look.Shape != DataShape.Tree && Width - Gutter >= LeastForSigns ? 2 : 0;

    protected override void Restart() => _columns.Clear();

    /// <summary>The numbers get another digit.</summary>
    protected override bool NeedsMoreRoom(int lines)
    {
        if (!HasNumbers || lines.ToString(CultureInfo.InvariantCulture).Length <= _digits) return false;
        _digits++;
        return true;
    }

    private DataRows Rows(int width) => new(UI.Theme, width, json) { Dots = _dots, Guides = _look.Guides, Compact = _look.Compact };

    private int ColumnOf(DataNode node)
    {
        if (node.Above is not { } group || _look.Shape is DataShape.Braces or DataShape.Paths) return 0;
        if (!_columns.TryGetValue(group, out int column)) _columns[group] = column = Rows(RoomAt(LevelOf(node))).ColumnIn(group);
        return column;
    }

    /// <summary>The columns for a node on this level, behind the lines of the levels and the sign.</summary>
    private int RoomAt(int level)
    {
        int all = Width - Gutter, branch = _look.Shape == DataShape.Tree && level > 0 ? 3 : 0, lead = 0;
        for (int i = 0; i < level && Step(i, lead) is > 0 and var step; i++) lead += step;
        return Math.Max(1, all - lead - branch - Sign);
    }

    /// <summary>
    /// How much further to the right the values of a group on this level stand. When most of the window is used by levels already, they do not
    /// move on.
    /// </summary>
    private int Step(int level, int lead)
    {
        int all = Width - Gutter;
        int step = _look.Shape switch
        {
            DataShape.Braces => (all < 36 ? 1 : 2) + (_look.Guides ? 1 : 0),
            DataShape.Tree => 3,
            DataShape.Outline => 2,
            _ => 0,
        };
        if (level == 0 && _look.Shape != DataShape.Braces) return Math.Min(step, 0);
        return (lead + step) * 3 > (all - Sign) * 2 ? 0 : step;
    }

    protected override LineRows DrawLine(int line, int width, UiTheme theme)
    {
        LevelLine own = Lines[line];
        var node = (DataNode)own.Node;
        // The end of a group stands below its beginning.
        (Row first, Row next) = Lead(own.Kind == LevelKind.End ? own.Up : line, own, theme);
        int start = Gutter + first.Columns();
        bool isNode = own.Kind == LevelKind.Node, group = isNode && CanClose(node);
        string sign = !group ? string.Empty : node.Folded ? Closed : Opened;
        if (Sign > 0) (first, next) = (first.Put(sign.PadRight(Sign), theme.AccentStyle.Bold(false)), next.Put(RowKit.Space(Sign), default));
        else if (group && _look.Shape == DataShape.Tree && own.Level > 0) first = first.Take(0, first.Columns() - 2).Put(sign, theme.AccentStyle.Bold(false));
        else if (group && _look.Shape == DataShape.Tree && Width >= LeastForSigns) (first, next) = (first.Put(sign, theme.AccentStyle.Bold(false)), next.Put("  ", default));
        if (_look.Shape == DataShape.Tree && own.Level > 0) start = Gutter + first.Columns() - (group ? 2 : 0);
        else if (!group) start = Gutter + first.Columns();

        DataRows data = Rows(Math.Max(1, width - Gutter - first.Columns()));
        List<Row> rows = own.Kind switch
        {
            LevelKind.More => [data.MoreOf(node, _look.Shape)],
            LevelKind.End => [data.EndOf(node, own.Up < 0 || Lines[own.Up].IsLast)],
            _ => data.Line(node, _look.Shape, group && !node.Folded && !IsInline(own), own.IsLast, ColumnOf(node)),
        };
        for (int i = 0; i < rows.Count; i++) rows[i] = Number(i == 0 ? line + 1 : 0, theme).Put(i == 0 ? first : next).Put(rows[i]);
        return new LineRows(rows, start);
    }

    private Row Number(int line, UiTheme theme) => !HasNumbers ? []
        : RowKit.Of((line > 0 ? line.ToString(CultureInfo.InvariantCulture) : string.Empty).PadLeft(_digits), theme.MutedStyle).Put(" │ ", theme.BorderStyle);

    /// <summary>What stands in front of a line, and in front of the rows that go on with it.</summary>
    private (Row First, Row Next) Lead(int line, in LevelLine own, UiTheme theme)
    {
        var way = new List<LevelLine>();
        for (int up = Lines[line].Up; up >= 0; up = Lines[up].Up) way.Add(Lines[up]);
        Row lead = [];
        int columns = 0;
        for (int i = way.Count - 1; i >= 0; i--)
        {
            int step = Step(way[i].Level, columns);
            if (step == 0) continue;
            columns += step;
            if (_look.Shape == DataShape.Tree) lead.Put(way[i].IsLast ? "   " : "│  ", theme.BorderStyle);
            else if (_look.Guides && _look.Shape == DataShape.Braces) lead.Put("│", theme.BorderStyle).Put(RowKit.Space(step - 1), default);
            else lead.Put(RowKit.Space(step), default);
        }

        if (_look.Shape != DataShape.Tree || own.Level == 0) return (lead, [.. lead]);
        bool first = line == 0; // without a type above it the tree begins here
        string branch = first ? own.IsLast ? "── " : "╭─ " : own.IsLast ? "╰─ " : "├─ ";
        return (new Row(lead).Put(branch, theme.BorderStyle), new Row(lead).Put(own.IsLast ? "   " : "│  ", theme.BorderStyle));
    }

    protected override List<Row> SayLine(int line, int width, UiTheme theme)
    {
        LevelLine own = Lines[line];
        var node = (DataNode)own.Node;
        DataRows data = Rows(width);
        return own.Kind == LevelKind.More ? [data.MoreOf(node, _look.Shape)] : data.InWords(node, _look.Shape, CanClose(node) && !node.Folded && !IsInline(own));
    }

    protected override int IndentOf(in LevelLine line) => _look.Shape == DataShape.Paths ? 0 : line.Level - (_root is { } root && IsUnseen(root, 0) ? 1 : 0);
}
