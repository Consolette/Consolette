namespace Consolette;

/// <summary>Something that can have more below it: a branch of a <see cref="Tree"/>, a group of values in JSON or in an object.</summary>
internal interface ILevelNode
{
    /// <summary>The name. A picture that is made new finds the same node again with it.</summary>
    string Name { get; }

    /// <summary>The node above, or null at the top.</summary>
    ILevelNode? Up { get; }

    /// <summary>How many nodes below it are here.</summary>
    int Count { get; }

    ILevelNode this[int index] { get; }

    /// <summary>How many there are, also those that were left out.</summary>
    int Size { get; }

    /// <summary>True when what is below is hidden.</summary>
    bool IsClosed { get; set; }

    /// <summary>The same as the program wanted it. When it is different, the user has changed it.</summary>
    bool WasClosed { get; }
}

/// <summary>What stands in a line of a view with levels.</summary>
internal enum LevelKind : byte
{
    Node,

    /// <summary>"… 12 more", for the nodes that were left out.</summary>
    More,

    /// <summary>The end of a group, for example a brace. Nobody can go there.</summary>
    End,

    /// <summary>The place where the levels end, because nobody reads on.</summary>
    Deep,
}

/// <summary>One line: a node, or something that belongs to the node. <c>Up</c> is the line of the node above, or -1.</summary>
internal readonly record struct LevelLine(ILevelNode Node, int Up, int Index, int Level, LevelKind Kind, bool IsLast);

/// <summary>A component with levels that the user can move through in a window.</summary>
internal interface ILevelView : IKeyTaker
{
    /// <summary>The levels, and the data is read already.</summary>
    LevelList Levels { get; }

    /// <summary>False when there is nothing to move through, for example in JSON with a mistake.</summary>
    bool HasLevels { get; }

    /// <summary>The program gives the keys itself.</summary>
    bool HasOwnKeys { get; }

    /// <summary>True until it was in a picture or got a key for the first time.</summary>
    bool IsNew => Levels.IsNew;

    /// <summary>Goes on where another view was. It is here and not in the window, so a native program without trees does not carry it.</summary>
    void Continue(ILevelView old) => Levels.Continue(old.Levels);
}

/// <summary>
/// Moves through something with levels, opens and closes it. The place, the keys and the scrolling of <see cref="Tree"/>, <see cref="JsonView"/>
/// and <see cref="ObjectView"/> are here only once. A line is a few bytes, and only the lines in the window are drawn, so a tree with 100,000
/// branches is as quick as a small one.
/// </summary>
internal abstract partial class LevelList
{
    /// <summary>
    /// Opening everything stops reading what was left out after so many nodes, the upper levels come first, and below so many levels: a chain of
    /// objects can be long, and the stack has an end when all of it is printed.
    /// </summary>
    private const int MostRead = 10_000, DeepestRead = 200;

    private readonly List<LevelLine> _lines = [];
    private readonly List<(ILevelNode Node, int Next, int Line, int Level)> _open = []; // the groups that are being written down
    // Where the user went, and what shows it now. They differ while a group stands in one line: in a narrower picture it has lines again. A container
    // can measure a view with more room than it gets, and nobody may lose the place because of that.
    private (ILevelNode? Node, LevelKind Kind) _aim, _at;
    private int _line = -1, _moves;
    private bool _stale = true, _changed;

    public bool HasFocus { get; set; }

    /// <summary>The node that the user is on. Null before the first picture and when there is nothing.</summary>
    public ILevelNode? Current => _at.Node;

    public IReadOnlyList<LevelLine> Lines => _lines;

    /// <summary>True until it was in a picture or got a key for the first time.</summary>
    public bool IsNew { get; private set; } = true;

    // ------------------------------------------------------------------ what the component knows

    /// <summary>The nodes at the top.</summary>
    protected abstract int Tops { get; }

    protected abstract ILevelNode Top(int index);

    /// <summary>True for a node that is not in a line of its own, for example the whole of a JSON text without braces.</summary>
    protected virtual bool IsUnseen(ILevelNode node, int level) => false;

    /// <summary>True for a group that is open and stands in one line with everything in it.</summary>
    protected virtual bool IsInline(in LevelLine line) => false;

    /// <summary>True when a group has a line at its end.</summary>
    protected virtual bool HasEnd(ILevelNode node) => false;

    /// <summary>True when the first ones below a node are there and the others were left out.</summary>
    protected virtual bool HasMore(ILevelNode node) => false;

    /// <summary>True when everything below a node was left out.</summary>
    protected virtual bool IsLeftOut(ILevelNode node) => false;

    /// <summary>Reads what was left out below a node: its first ones, or the next ones after those that are here.</summary>
    protected virtual void Load(ILevelNode node)
    {
    }

    /// <summary>Below this level nothing is shown.</summary>
    protected virtual int Deepest => int.MaxValue;

    /// <summary>The lines are written down again now. What was measured for the old ones is not right any more.</summary>
    protected virtual void Restart()
    {
    }

    /// <summary>True when so many lines need more room at the side, for their numbers. Then they are written down again.</summary>
    protected virtual bool NeedsMoreRoom(int lines) => false;

    /// <summary>True when other lines come out at another width.</summary>
    protected virtual bool DependsOnWidth => false;

    /// <summary>Tells the program that the user has chosen a node without anything below it. False when the program does not listen.</summary>
    protected virtual bool Choose(ILevelNode node) => false;

    protected virtual bool Listens => false;

    /// <summary>Tells the program that the user has opened or closed a node.</summary>
    protected virtual void Toggled(ILevelNode node)
    {
    }

    // ------------------------------------------------------------------ the lines

    public static bool CanClose(ILevelNode node) => node.Size > 0 || node.IsClosed;

    /// <summary>The next picture has to write down the lines again.</summary>
    public void Forget() => _stale = true;

    /// <summary>Writes down which lines there are now. It only walks through the open nodes and draws nothing.</summary>
    private void Refresh()
    {
        if (!_stale) return;
        (_stale, IsNew, _barFor) = (false, false, null);
        int before = _line;
        _at = _aim;
        do WriteDown();
        while (NeedsMoreRoom(_lines.Count));
        while (_line < 0 && _at.Node is not null)
        {
            // The line is gone, because something above it was closed or stands in one line.
            _at = (_at.Kind == LevelKind.More ? _at.Node : _at.Node.Up, LevelKind.Node);
            _line = _at.Node is null ? -1 : _lines.FindIndex(line => line.Kind == LevelKind.Node && ReferenceEquals(line.Node, _at.Node));
        }

        if (_line < 0) Go(Math.Clamp(Math.Max(before, 0), 0, Math.Max(0, _lines.Count - 1)), 1);
        else if (_at != _aim && (_at.Node!.IsClosed || !IsInline(_lines[_line]))) _aim = _at;
    }

    private void WriteDown()
    {
        Restart();
        _lines.Clear();
        _open.Clear();
        _line = -1;
        int tops = Tops;
        for (int i = 0; i < tops; i++)
        {
            Write(new LevelLine(Top(i), -1, i, 0, LevelKind.Node, i == tops - 1));
            while (_open.Count > 0)
            {
                (ILevelNode node, int next, int up, int level) = _open[^1];
                int count = node.Count;
                bool more = HasMore(node);
                if (next < count)
                {
                    _open[^1] = (node, next + 1, up, level);
                    Write(new LevelLine(node[next], up, next, level, LevelKind.Node, next == count - 1 && !more));
                    continue;
                }

                _open.RemoveAt(_open.Count - 1);
                if (more) Put(new LevelLine(node, up, count, level, LevelKind.More, true));
                if (HasEnd(node)) Put(new LevelLine(node, up, 0, level - 1, LevelKind.End, true));
            }
        }
    }

    private void Write(LevelLine line)
    {
        ILevelNode node = line.Node;
        bool below = !node.IsClosed && (node.Count > 0 || HasMore(node)) && !IsInline(line);
        bool unseen = below && IsUnseen(node, line.Level);
        if (!unseen) Put(line);
        if (!below) return;
        int up = unseen ? line.Up : _lines.Count - 1;
        if (line.Level >= Deepest) Put(new LevelLine(node, up, 0, line.Level + 1, LevelKind.Deep, true));
        else _open.Add((node, 0, up, line.Level + 1));
    }

    private void Put(in LevelLine line)
    {
        if (_line < 0 && line.Kind == _at.Kind && ReferenceEquals(line.Node, _at.Node)) _line = _lines.Count;
        _lines.Add(line);
    }

    // ------------------------------------------------------------------ keys

    /// <summary>Uses a key. False when it means nothing here or changes nothing, so the program can have it.</summary>
    public bool Take(ConsoleKeyInfo key)
    {
        if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0) return false;
        Refresh();
        if (_line < 0) return false;
        LevelLine here = _lines[_line];
        switch (key.Key)
        {
            case ConsoleKey.UpArrow: return Inside(-1) || Go(_line - 1, -1);
            case ConsoleKey.DownArrow: return Inside(1) || Go(_line + 1, 1);
            case ConsoleKey.Home: return Go(0, 1);
            case ConsoleKey.End: return Go(_lines.Count - 1, -1);
            case ConsoleKey.PageUp: return Go(Math.Max(0, _line - _page), -1) || Go(0, 1);
            case ConsoleKey.PageDown: return Go(Math.Min(_lines.Count - 1, _line + _page), 1) || Go(_lines.Count - 1, -1);
            case ConsoleKey.RightArrow: return Deeper(here);
            case ConsoleKey.LeftArrow: return Higher(here);
            case ConsoleKey.Enter: return here.Kind == LevelKind.More || CanClose(here.Node) ? Switch(here) : Choose(here.Node);
            case ConsoleKey.Spacebar: return Switch(here);
        }

        return !UiScreen.IsPasted(key) && key.KeyChar switch
        {
            '+' => Tell(OpenBelow(AllTops())),
            '-' => Tell(CloseAll()),
            '*' => here.Kind == LevelKind.Node && Tell(OpenBelow(here.Node)),
            _ => false,
        };
    }

    private LevelLine[] _clickable = []; // the lines of the last picture: a program can change the data between a picture and a click
    private bool _clicks;

    /// <summary>The component that shows these lines. The window sets it when it finds it.</summary>
    public IKeyTaker? Owner { get; set; }

    /// <summary>A click goes to a line, and opens or closes what is below it. Two quick clicks choose a node with nothing below it.</summary>
    public bool Click(UiClick click)
    {
        if (click.Item < 0 || click.Item >= _clickable.Length) return false;
        LevelLine wanted = _clickable[click.Item];
        Refresh();
        int line = _lines.FindIndex(one => one.Kind == wanted.Kind && ReferenceEquals(one.Node, wanted.Node));
        if (line < 0 || wanted.Kind is LevelKind.End or LevelKind.Deep) return false;
        bool moved = Go(line, 1);
        LevelLine here = _lines[_line];
        if (here.Kind == LevelKind.More || CanClose(here.Node)) return Switch(here);
        return (click.IsDouble && Choose(here.Node)) || moved;
    }

    /// <summary>Goes to this line, or to the next one in the direction where somebody can be. False when that is where the user is already.</summary>
    private bool Go(int to, int direction)
    {
        while (to >= 0 && to < _lines.Count && _lines[to].Kind is LevelKind.End or LevelKind.Deep) to += direction;
        if (to < 0 || to >= _lines.Count || to == _line) return false;
        _comesFromBelow = to < _line;
        (_line, _aim) = (to, (_lines[to].Node, _lines[to].Kind));
        _at = _aim;
        _moves++;
        (_follows, _alsoShow) = (true, 0);
        return true;
    }

    private bool Deeper(in LevelLine here)
    {
        if (here.Kind == LevelKind.More || here.Node.IsClosed) return Switch(here);
        // What stands in one line has no lines to go to.
        return _line + 1 < _lines.Count && _lines[_line + 1].Up == _line && Go(_line + 1, 1);
    }

    private bool Higher(in LevelLine here)
    {
        if (here.Kind == LevelKind.Node && !here.Node.IsClosed && CanClose(here.Node)) return Switch(here);
        if (here.Up >= 0) return Go(here.Up, -1);
        if (GroupWithoutLine(here) is not { } up) return false;
        // Where only the ends have a line, the group gets one when it is closed.
        _aim = (up, LevelKind.Node);
        return Set(up, closed: true);
    }

    /// <summary>The group of a line whose parent has no line. The whole of the data is no group: when it is closed there is nothing to see.</summary>
    private static ILevelNode? GroupWithoutLine(in LevelLine here) =>
        here.Up < 0 && (here.Kind == LevelKind.More ? here.Node : here.Node.Up) is { Up: not null } up ? up : null;

    private bool Switch(in LevelLine here)
    {
        if (here.Kind != LevelKind.More) return CanClose(here.Node) && Set(here.Node, !here.Node.IsClosed);
        ILevelNode group = here.Node;
        int before = group.Count;
        Load(group);
        (_changed, _stale) = (true, true);
        // The user goes on where the new ones begin.
        if (group.Count > before) _aim = (group[before], LevelKind.Node);
        Refresh();
        (_follows, _alsoShow) = (true, 0);
        return true;
    }

    private bool Set(ILevelNode node, bool closed)
    {
        SetOnly(node, closed);
        _stale = true;
        Toggled(node);
        _stale = true; // the program can have added what is below it
        Refresh();
        _follows = true;
        // As much as possible of what was opened comes into the window.
        _alsoShow = _line < 0 ? 0 : EndOf(_line) - _line;
        return true;
    }

    /// <summary>Opens or closes a node for the program or the user, and reads what was left out.</summary>
    protected void SetOnly(ILevelNode node, bool closed)
    {
        if (!closed && IsLeftOut(node)) Load(node);
        node.IsClosed = closed;
        _changed = true;
    }

    /// <summary>The last line that belongs to this one.</summary>
    private int EndOf(int line)
    {
        int level = _lines[line].Level, end = line;
        while (end + 1 < _lines.Count && (_lines[end + 1].Level > level || (_lines[end + 1].Kind == LevelKind.End && ReferenceEquals(_lines[end + 1].Node, _lines[line].Node)))) end++;
        return end;
    }

    // ------------------------------------------------------------------ everything

    /// <summary>Opens everything below the nodes. What was left out is read too, but not without an end. Returns what has changed.</summary>
    protected List<ILevelNode> OpenBelow(params ILevelNode[] tops)
    {
        var changed = new List<ILevelNode>();
        var waiting = new Queue<ILevelNode>(tops);
        int read = 0;
        while (waiting.TryDequeue(out ILevelNode? node))
        {
            if (node.IsClosed && (!IsLeftOut(node) || (read < MostRead && LevelOf(node) < DeepestRead)))
            {
                int before = node.Count;
                SetOnly(node, closed: false);
                read += node.Count - before;
                changed.Add(node);
            }

            if (!node.IsClosed) AddGroups(waiting, node);
        }

        return changed;
    }

    /// <summary>Closes everything. One node alone at the top stays open, or nothing would be left to see.</summary>
    protected List<ILevelNode> CloseAll()
    {
        var changed = new List<ILevelNode>();
        ILevelNode[] tops = AllTops();
        var waiting = new Queue<ILevelNode>(tops);
        while (waiting.TryDequeue(out ILevelNode? node))
        {
            if (!node.IsClosed && (tops.Length > 1 || node.Up is not null) && CanClose(node))
            {
                SetOnly(node, closed: true);
                changed.Add(node);
            }

            AddGroups(waiting, node);
        }

        return changed;
    }

    protected ILevelNode[] AllTops()
    {
        var tops = new ILevelNode[Tops];
        for (int i = 0; i < tops.Length; i++) tops[i] = Top(i);
        return tops;
    }

    protected static int LevelOf(ILevelNode node)
    {
        int level = 0;
        for (ILevelNode? up = node.Up; up is not null; up = up.Up) level++;
        return level;
    }

    private static void AddGroups(Queue<ILevelNode> waiting, ILevelNode node)
    {
        for (int i = 0; i < node.Count; i++)
        {
            if (CanClose(node[i])) waiting.Enqueue(node[i]);
        }
    }

    private bool Tell(List<ILevelNode> changed)
    {
        if (changed.Count == 0) return false;
        foreach (ILevelNode node in changed) Toggled(node);
        _stale = true;
        Refresh();
        (_follows, _alsoShow) = (true, 0);
        return true;
    }

    /// <summary>The keys that do something on this line.</summary>
    public IEnumerable<(string Key, string Text)> Keys
    {
        get
        {
            if (_line < 0 || _line >= _lines.Count) yield break;
            LevelLine here = _lines[_line];
            bool group = here.Kind == LevelKind.Node && CanClose(here.Node);
            if (here.Kind == LevelKind.More) yield return ("Enter", "show more");
            else if (UI.Plain)
            {
                // Who listens would hear other names after every step, so they are the same on every line.
                if (Listens) yield return ("Enter", "choose");
                if (!HasGroups()) yield break;
                foreach ((string, string) key in ((string, string)[])[("→", "open"), ("←", "close"), ("+", "open all"), ("-", "close all"), ("*", "open all below")]) yield return key;
                yield break;
            }
            else if (group) yield return here.Node.IsClosed ? ("→", "open") : ("←", "close");
            else if (Listens) yield return ("Enter", "choose");
            if (!group || here.Node.IsClosed)
            {
                if (here.Up >= 0) yield return ("←", "up");
                else if (GroupWithoutLine(here) is not null) yield return ("←", "close");
            }

            if (!HasGroups()) yield break;
            yield return ("+", "open all");
            yield return ("-", "close all");
            if (group) yield return ("*", "open all below");
        }
    }

    private bool HasGroups()
    {
        int tops = Tops;
        if (tops == 1 && !CanClose(Top(0))) return false;
        for (int i = 0; i < _lines.Count; i++)
        {
            LevelLine line = _lines[i];
            if (line.Kind == LevelKind.Node && CanClose(line.Node) && (tops > 1 || line.Node.Up is not null)) return true;
        }

        return false;
    }
}
