using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// The base of the questions with a list: items of any type, groups in groups, a second quiet text, items that cannot
/// be chosen, type to filter, shortcuts, and a page that follows the height of the window.
/// </summary>
public abstract partial class ListPrompt<TSelf, T, TResult> : Prompt<TSelf, TResult> where TSelf : ListPrompt<TSelf, T, TResult>
{
    private const int RowsOfAPicture = 10;

    /// <summary>An item, or the name of a group.</summary>
    private protected sealed class Node
    {
        public T Value = default!;
        public bool HasValue;
        public bool IsGroup;
        public string GroupName = string.Empty;
        public Node? Parent;
        public readonly List<Node> Children = [];
        public int Depth;
        public int Number;
        public bool IsChosen;

        /// <summary>The last row: it makes a new item from the typed text.</summary>
        public bool IsNew;

        /// <summary>The items below this one were read.</summary>
        public bool IsFilled;

        /// <summary>In a list with closed branches: this one is open.</summary>
        public bool IsUnfolded;

        /// <summary>Something below this one fits the typed text.</summary>
        public bool LeadsToFound;

        /// <summary>Whether something is below an item that was not opened yet. Null: nobody has asked.</summary>
        public bool? HasMore;

        /// <summary>The number of items below the name of a group.</summary>
        public int Size;

        // Filled when the list is shown.
        public Row? Name;
        public string Folded = string.Empty, Plain = string.Empty;
        public string FoldedDescription = string.Empty;
        public string Description = string.Empty;
        public string? Reason;
        public char Key;
        public List<int>? Hits;

        /// <summary>True for an item that can be chosen.</summary>
        public bool IsOpen => !IsGroup && !IsNew && Reason is null;
    }

    private readonly Node _root = new();
    private readonly LineEditor _filter = new();
    private Node _into;
    private Func<T, StyledLine>? _name;
    private Func<T, string?>? _describe, _reason;
    private Func<T, string>? _searchBy;
    private Func<T, string, bool>? _fits;
    private Func<T, char>? _key;
    private Func<T, IEnumerable<T>>? _children;
    private Func<T, string>[] _groupBy = [];
    private Func<T, UiComponent?>? _preview;
    private Action<T>? _moved;
    private string? _whenEmpty;
    private SelectStyle? _look, _measured;
    private int? _pageSize;
    private bool _wraps, _canFilter = true, _leavesOnly, _keysFromStart, _gotItems, _areOfType;
    private bool _isBuilt, _textsAreRead;
    private UiTheme? _theme; // the names have the colors of this one
    private string _lookedFor = string.Empty;
    private readonly Dictionary<(Node Into, string Name), Node> _groups = [];
    private List<Node> _all = [], _view = [];
    private Node? _at;
    private int _top, _numberTyped, _items;

    private protected ListPrompt(StyledLine? label, IInputReader? reader) : base(label, reader) => _into = _root;

    // ------------------------------------------------------------------ settings

    /// <summary>Adds items. A list of an enum without items has all of its values.</summary>
    public TSelf Items(params IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (_areOfType) _root.Children.Clear(); // the program has its own items
        _areOfType = false;
        foreach (T item in items) _into.Children.Add(NodeOf(item, _into));
        _gotItems = true;
        return Restructured();
    }

    /// <summary>Adds items and says which text to show for them: <c>.Items(files, f => $"{f.Name} {f.Length:bytes}")</c>.</summary>
    [OverloadResolutionPriority(1)]
    public TSelf Items(IEnumerable<T> items, Func<T, StyledLine> name) => Show(name).Items(items);

    /// <summary>Adds items and names a method that gives their text: <c>.Items(paths, Path.GetFileName)</c>.</summary>
    public TSelf Items(IEnumerable<T> items, Func<T, string?> name) => Show(name).Items(items);

    /// <summary>Names a method that gives the text of an item: <c>.Show(Path.GetFileName)</c>.</summary>
    public TSelf Show(Func<T, string?> name)
    {
        ArgumentNullException.ThrowIfNull(name);
        _name = item => name(item);
        return Changed();
    }

    /// <summary>
    /// Says which text to show for an item: <c>.Show(x => x.Name)</c> or <c>.Show(x => $"{x.Name} &lt;muted&gt;{x.Region}&lt;/&gt;")</c>. Without it
    /// the item is shown as its <c>ToString()</c>.
    /// </summary>
    [OverloadResolutionPriority(1)]
    public TSelf Show(Func<T, StyledLine> name)
    {
        _name = name ?? throw new ArgumentNullException(nameof(name));
        return Changed();
    }

    /// <summary>Adds a group with items.</summary>
    public TSelf Group(StyledLine name, params IEnumerable<T> items) => Group(name, _ => Items(items));

    /// <summary>Adds a group and fills it, also with other groups: <c>.Group("Europe", g => g.Group("England", "London", "Leeds"))</c>.</summary>
    public TSelf Group(StyledLine name, Action<TSelf> fill)
    {
        ArgumentNullException.ThrowIfNull(fill);
        Node outside = _into;
        var group = new Node { IsGroup = true, GroupName = name.Plain(), Parent = outside };
        outside.Children.Add(group);
        _into = group;
        try
        {
            fill((TSelf)this);
        }
        finally
        {
            _into = outside;
        }

        _gotItems = true;
        return Restructured();
    }

    /// <summary>Makes groups from the items themselves: <c>.GroupBy(x => x.Region)</c>. More than one makes groups in groups.</summary>
    public TSelf GroupBy(params Func<T, StyledLine>[] by)
    {
        ArgumentNullException.ThrowIfNull(by);
        _groupBy = [.. by.Select(one => (Func<T, string>)(item => one(item).Plain()))];
        return Changed();
    }

    /// <summary>
    /// Shows items below other items, for example the folders in a folder. Every one of them can be chosen. With <see cref="Folded"/>
    /// they are read when the user opens the item above them.
    /// </summary>
    public TSelf Children(Func<T, IEnumerable<T>> children)
    {
        _children = children ?? throw new ArgumentNullException(nameof(children));
        return Changed();
    }

    /// <summary>With <see cref="Children"/>: only items that have nothing below them can be chosen.</summary>
    public TSelf OnlyLeaves(bool only = true)
    {
        _leavesOnly = only;
        return Changed();
    }

    /// <summary>Adds a second quiet text to every item. In a narrow window only the one of the current item is shown.</summary>
    public TSelf Describe(Func<T, StyledLine?> text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _describe = item => text(item)?.PlainText;
        return Changed();
    }

    /// <summary>Return a reason for the items that cannot be chosen, and null for the others: <c>.Disable(x => x.Stock == 0 ? "sold out" : null)</c>.</summary>
    public TSelf Disable(Func<T, StyledLine?> reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        _reason = item => reason(item)?.PlainText;
        return Changed();
    }

    /// <summary>Gives every item the first free letter of its name as a key that chooses it at once. The list cannot be filtered then.</summary>
    public TSelf Shortcuts()
    {
        _keysFromStart = true;
        return Changed();
    }

    /// <summary>Sets the key that chooses an item at once. The list cannot be filtered then.</summary>
    public TSelf Shortcuts(Func<T, char> key)
    {
        _key = key ?? throw new ArgumentNullException(nameof(key));
        return Changed();
    }

    /// <summary>The down arrow on the last item goes to the first one, and the other way round.</summary>
    public TSelf WrapAround(bool wrap = true)
    {
        _wraps = wrap;
        return (TSelf)this;
    }

    /// <summary>Sets the largest number of rows for the items. Without it the height of the window decides.</summary>
    public TSelf MaxRows(int rows)
    {
        _pageSize = Math.Max(1, rows);
        return (TSelf)this;
    }

    /// <summary>Typing filters the list. This is on for all lists; <c>Filter(false)</c> turns it off.</summary>
    public TSelf Filter(bool on = true)
    {
        _canFilter = on;
        return (TSelf)this;
    }

    /// <summary>Starts with this text in the filter.</summary>
    public TSelf Filter(string text)
    {
        _filter.Set(text ?? string.Empty);
        return Changed();
    }

    /// <summary>
    /// Decides on its own what fits the typed text: <c>.Filter((server, typed) => server.Tags.Contains(typed))</c>. Without it the
    /// words of the text are searched in the name and in the description, in any order and also with letters left out.
    /// </summary>
    public TSelf Filter(Func<T, string, bool> fits)
    {
        _fits = fits ?? throw new ArgumentNullException(nameof(fits));
        return Changed();
    }

    /// <summary>Searches in another text than the one that is shown: <c>.SearchBy(x => x.Name + " " + x.Country)</c>.</summary>
    public TSelf SearchBy(Func<T, string> text)
    {
        SearchText = text ?? throw new ArgumentNullException(nameof(text));
        return (TSelf)this;
    }

    /// <summary>Shows a component for the current item beside the list, or below it in a narrow window.</summary>
    public TSelf Preview(Func<T, UiComponent?> preview)
    {
        _preview = preview ?? throw new ArgumentNullException(nameof(preview));
        return (TSelf)this;
    }

    /// <summary>Calls the program every time the user moves to another item, for example to show a theme at once: <c>.OnMove(t => UI.Theme = t)</c>.</summary>
    public TSelf OnMove(Action<T> moved)
    {
        _moved = moved ?? throw new ArgumentNullException(nameof(moved));
        return (TSelf)this;
    }

    /// <summary>
    /// What a list without any items says: <c>.WhenEmpty("No servers yet. Create one with: shop add")</c>. Nobody is asked then:
    /// <c>TryAsk</c> shows the text and returns false, and <c>Ask</c> throws an <see cref="InvalidOperationException"/> with it.
    /// </summary>
    public TSelf WhenEmpty(StyledLine text)
    {
        _whenEmpty = text?.PlainText ?? throw new ArgumentNullException(nameof(text));
        return (TSelf)this;
    }

    /// <summary>Applies a preset from <see cref="SelectStyles"/>.</summary>
    public TSelf Style(SelectStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return (TSelf)this;
    }

    /// <summary>Starts at the item with this number. The first one has the number 0.</summary>
    public TSelf Selected(int index)
    {
        List<Node> items = Open();
        if (items.Count > 0) _at = items[Math.Clamp(index, 0, items.Count - 1)];
        return (TSelf)this;
    }

    // ------------------------------------------------------------------ state

    /// <summary>The number of the current item among <see cref="FilteredItems"/>, or -1.</summary>
    public int SelectedIndex
    {
        get
        {
            Build();
            return _at is null ? -1 : Open().IndexOf(_at);
        }
    }

    /// <summary>The items that are left after filtering, best matches first.</summary>
    public IReadOnlyList<T> FilteredItems
    {
        get
        {
            return Open().ConvertAll(node => node.Value);
        }
    }

    /// <summary>What the user typed to filter the list.</summary>
    public string FilterText => _filter.Text;

    private protected Node? Current
    {
        get
        {
            Build();
            return _at;
        }
    }

    private protected IReadOnlyList<Node> All
    {
        get
        {
            Build();
            return _all;
        }
    }

    private protected IReadOnlyList<Node> Visible
    {
        get
        {
            Build();
            return _view;
        }
    }

    private protected virtual SelectStyle ListLook => _look ?? UI.Prompts.ListStyle;

    /// <summary>True for a list with a visible field for the filter.</summary>
    private protected virtual bool ShowsField => _slash;

    private protected virtual string FieldHint => string.Empty;

    /// <summary>True when the user chooses more than one item: a group can be chosen too.</summary>
    private protected virtual bool IsMulti => false;

    /// <summary>The columns of a switch at the end of every row. 0: the signs stand before the names.</summary>
    private protected virtual int SwitchWidth => 0;

    private protected virtual Row Switch(Node node, UiTheme theme) => [];

    /// <summary>New items for a new filter text, for lists that load their items.</summary>
    private protected virtual IEnumerable<T>? Load(string text) => null;

    private protected virtual void Filtered()
    {
    }

    /// <summary>False for the items of a list with check marks that have none, for example the folders among files.</summary>
    private protected virtual bool CanCheck(Node node) => true;

    /// <summary>The quiet text beside or below an item.</summary>
    private protected virtual string Beside(Node node) => Second(node);

    /// <summary>How many of the columns the names get, and how many the texts beside them would like to have.</summary>
    private protected virtual (int Names, int Beside) Share(int columns, int names, int beside) => (Math.Min(names, columns), beside);

    /// <summary>What stands in a list without items.</summary>
    private protected virtual string Nothing => _whenEmpty ?? Said("(nothing to choose)");

    /// <summary>False when the program finds the items for a text itself. All of them are shown then, in their order.</summary>
    private protected virtual bool FiltersItself => true;

    private protected bool IsFiltered => _filter.Text.Length > 0;

    /// <summary>Shows other items, with or without the text that was typed.</summary>
    private protected void Fill(IEnumerable<T> items, bool keepFilter = false)
    {
        if (!keepFilter) _filter.Set(string.Empty);
        _root.Children.Clear();
        foreach (T item in items) _root.Children.Add(NodeOf(item, _root));
        (_isBuilt, _gotItems, _areOfType, _at) = (false, true, false, null);
        Build();
    }

    /// <summary>The item under the cursor when nobody has moved it yet, or null for the first one. The default can be set before the items.</summary>
    private protected virtual Node? AtStart(List<Node> items) => null;

    private protected static Node? ItemWith(T value, IEnumerable<Node> items) =>
        items.FirstOrDefault(node => node.HasValue && !node.IsGroup && EqualityComparer<T>.Default.Equals(node.Value, value));

    /// <summary>A shortcut or a number was typed for the current item.</summary>
    private protected abstract void Take(Node node);

    private protected Func<T, string>? SearchText
    {
        get => _searchBy;
        set
        {
            _searchBy = value;
            Changed();
        }
    }

    private protected override PromptStyle OwnLook => ListLook.Question ?? base.OwnLook;

    private protected override bool IsAscii => ListLook.Ascii || base.IsAscii;

    private protected override string Aside => UI.Plain ? base.Aside : string.Empty;

    /// <summary>The items of the filtered list, without the names of groups.</summary>
    private List<Node> Open()
    {
        Build();
        return [.. _view.Where(node => !node.IsGroup)];
    }

    /// <summary>The texts of all items are read again before the next picture.</summary>
    private protected TSelf Changed()
    {
        _textsAreRead = false;
        return Restructured();
    }

    /// <summary>Items came, went or moved. The texts of the others stay.</summary>
    private protected TSelf Restructured()
    {
        _isBuilt = false;
        return Redrawn();
    }

    private static Node NodeOf(T item, Node into) => new() { Value = item, HasValue = true, Parent = into };

    private bool IsInline => ListLook.Inline && !ShowsField && !_all.Exists(node => node.IsGroup || node.Depth > 0);

    /// <summary>True when the cursor can stand here. A branch that can be opened needs it, also when it cannot be chosen.</summary>
    private bool CanStand(Node node) => node.IsNew || node.IsOpen || (Folds && HasBelow(node)) || (node.IsGroup && IsMulti && Below(node).Any(child => child.IsOpen));

    private protected static IEnumerable<Node> Below(Node node) => node.Children.SelectMany(child => Below(child).Prepend(child));

    private protected string NameOf(T item) => (_name is null ? Answers.Text(item) : _name(item).PlainText).ReplaceLineEndings(" ");

    // ------------------------------------------------------------------ the tree and the filter

    private void Build()
    {
        if (_isBuilt) return;
        if (!_gotItems && Answers.AllOf<T>() is { } values)
        {
            _gotItems = _areOfType = true;
            foreach (T value in values) _root.Children.Add(NodeOf(value, _root));
        }

        UiTheme theme = ThemeManager.Current;
        bool read = !_textsAreRead || !ReferenceEquals(theme, _theme);
        (_textsAreRead, _theme) = (true, theme);
        if (_folds && (IsFiltered || UI.Plain)) ReadAll();
        _isBuilt = true;
        Node root = _groupBy.Length > 0 ? Grouped() : _root;
        _all = [];
        _items = 0;
        foreach (Node child in root.Children) _items += Add(child, 0);
        if (_at is { IsNew: false } && !_all.Contains(_at)) _at = null;
        if (_at is null && !IsFiltered) _at = AtStart(_all);
        Refresh();

        int Add(Node node, int depth)
        {
            node.Depth = depth;
            _all.Add(node);
            if (read || node.Name is null) ReadTexts(node, theme);
            if (!_folds || node.IsUnfolded) ReadChildren(node);
            if (node.HasValue && node.IsGroup != (_leavesOnly && HasBelow(node)))
            {
                node.IsGroup = !node.IsGroup;
                ReadTexts(node, theme);
            }

            int items = 0;
            foreach (Node child in node.Children) items += Add(child, depth + 1);
            node.Size = items;
            return node.IsGroup ? items : items + 1;
        }
    }

    /// <summary>Asks the program for the texts of an item.</summary>
    private void ReadTexts(Node node, UiTheme theme)
    {
        if (!node.HasValue)
        {
            node.Plain = node.GroupName;
            node.Name = RowKit.Of(RowKit.Clean(node.GroupName), theme.TextStyle.Bold());
            return;
        }

        StyledLine line = _name is not null ? _name(node.Value) : UI.Values.Of(node.Value)?.Look(node.Value!) as StyledLine ?? Answers.Text(node.Value);
        Row name = line.Row(theme, theme.TextStyle);
        for (int i = 0; i < name.Count; i++) name[i] = new TextSegment(RowKit.Clean(name[i].Text.ReplaceLineEndings(" ")), node.IsGroup ? name[i].Style.Bold() : name[i].Style);
        node.Name = name;
        node.Plain = name.Count == 1 ? name[0].Text : string.Concat(name.Select(s => s.Text));
        node.Description = _describe?.Invoke(node.Value)?.ReplaceLineEndings(" ") ?? string.Empty;
        node.Reason = _reason?.Invoke(node.Value) is { Length: > 0 } reason ? reason : null;
        node.Folded = Fuzzy.Fold(_searchBy is null ? node.Plain : _searchBy(node.Value));
        node.FoldedDescription = _searchBy is null && node.Description.Length > 0 ? Fuzzy.Fold(node.Description) : string.Empty;
    }

    /// <summary>Puts the items into the groups they name themselves. The groups come in the order of their first item.</summary>
    private Node Grouped()
    {
        var root = new Node();
        foreach (Node group in _groups.Values) group.Children.Clear();
        foreach (Node node in _root.Children)
        {
            Node into = root;
            if (node.HasValue)
            {
                Node above = _root;
                foreach (Func<T, string> by in _groupBy)
                {
                    // The same group as before, so it stays open when the user has opened it.
                    string name = by(node.Value) ?? string.Empty;
                    if (!_groups.TryGetValue((above, name), out Node? group)) _groups[(above, name)] = group = new Node { IsGroup = true, GroupName = name };
                    if (group.Children.Count == 0)
                    {
                        group.Parent = into;
                        into.Children.Add(group);
                    }

                    into = above = group;
                }
            }

            node.Parent = into;
            into.Children.Add(node);
        }

        return root;
    }

    /// <summary>How well an item fits the typed words, smaller is better, or -1.</summary>
    private int Points(Node node, string[] words)
    {
        if (_fits is not null) return _fits(node.Value, _filter.Text.Trim()) ? 0 : -1;
        int points = Fuzzy.Match(node.Folded, words, null);
        if (points >= 0 || node.FoldedDescription.Length == 0) return points;
        // The description counts less, and only whole pieces of it: with letters left out nearly every sentence would fit.
        return words.All(word => node.FoldedDescription.Contains(word, StringComparison.Ordinal) || node.Folded.Contains(word, StringComparison.Ordinal)) ? 1000 : -1;
    }

    /// <summary>Finds the rows that match the filter. The cursor goes to the best one.</summary>
    private void Refresh()
    {
        string[] words = Fuzzy.Fold(_filter.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        bool typed = _filter.Text != _lookedFor;
        _lookedFor = _filter.Text;
        foreach (Node node in _all) (node.Hits, node.LeadsToFound) = (null, false);
        if (words.Length == 0 || !FiltersItself)
        {
            if (typed && !FiltersItself) _at = null;
            _view = _folds && !UI.Plain ? Unfolded() : [.. _all]; // nobody opens a branch in a list that is only read
        }
        else
        {
            var found = new List<(Node Node, int Points)>();
            foreach (Node node in _all)
            {
                if (node.IsGroup) continue;
                int points = Points(node, words);
                if (points >= 0) found.Add((node, points));
            }

            bool grouped = _all.Exists(node => node.IsGroup || node.Depth > 0);
            Node? best = found.Where(f => f.Node.IsOpen).OrderBy(f => f.Points).Select(f => f.Node).FirstOrDefault();
            if (grouped)
            {
                var keep = new HashSet<Node>(found.Select(f => f.Node));
                foreach (var (node, _) in found)
                {
                    for (Node? up = node.Parent; up is not null && up != _root; up = up.Parent)
                    {
                        keep.Add(up);
                        up.LeadsToFound = true;
                    }
                }

                _view = [.. _all.Where(keep.Contains)];
            }
            else
            {
                _view = [.. found.OrderBy(f => f.Points).Select(f => f.Node)];
            }

            // The cursor goes to the best one when something was typed, and stays when the program has changed the list.
            if (typed || _at is null) _at = best;
        }

        if (NewRow(words) is { } made) _view.Add(made);
        _measured = null;
        int number = 0;
        var used = new HashSet<char>();
        foreach (Node node in _view)
        {
            node.Number = node.IsGroup || node.IsNew ? 0 : ++number;
            node.Key = '\0';
            if (node.IsGroup || node.IsNew) continue;
            if (_key is not null) node.Key = _key(node.Value);
            else if (_keysFromStart) node.Key = node.Folded.FirstOrDefault(c => char.IsAsciiLetterOrDigit(c) && used.Add(c));
        }

        if (_at is null || !_view.Contains(_at) || !CanStand(_at)) _at = _view.Find(node => (_folds || !node.IsGroup) && CanStand(node));
        if (typed) _top = 0;
    }

    private static string Second(Node node) => node.Reason is { } reason ? $"({reason})" : node.Description;

    private bool HasKeys => _key is not null || _keysFromStart;

    // ------------------------------------------------------------------ keys

    /// <summary>A paste goes into the filter. Where a letter or a number chooses an item it does nothing.</summary>
    private protected override PasteUse Paste => HasKeys || ListLook.Numbers ? PasteUse.Nothing : PasteUse.Typed;

    private protected override bool Use(ConsoleKeyInfo key)
    {
        Build();
        Node? before = _at;
        bool used = UseKey(key);
        Moved(before);
        return used;
    }

    /// <summary>Tells the program when the user is on another item now.</summary>
    private void Moved(Node? before)
    {
        if (_moved is null || _at == before || _at is not { HasValue: true } node) return;
        if (before is not { HasValue: true } || !EqualityComparer<T>.Default.Equals(before.Value, node.Value)) _moved(node.Value);
    }

    private bool UseKey(ConsoleKeyInfo key)
    {
        bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;
        int number = _numberTyped;
        _numberTyped = 0;
        switch (key.Key)
        {
            case ConsoleKey.UpArrow: return Move(-1, _wraps);
            case ConsoleKey.DownArrow: return Move(1, _wraps);
            case ConsoleKey.Enter when EnterOpens: return Unfold(_at!, !_at!.IsUnfolded);
            case ConsoleKey.RightArrow when Folds: return OpenBranch();
            case ConsoleKey.LeftArrow when Folds: return CloseBranch();
            case ConsoleKey.LeftArrow when IsInline: return Move(-1, _wraps);
            case ConsoleKey.RightArrow when IsInline: return Move(1, _wraps);
            case ConsoleKey.P when control: return Move(-1, _wraps);
            case ConsoleKey.N when control: return Move(1, _wraps);
            case ConsoleKey.PageUp: return Move(-ItemsOfAPage, false);
            case ConsoleKey.PageDown: return Move(ItemsOfAPage, false);
            case ConsoleKey.Home when !ShowsField || _filter.Text.Length == 0: return Move(-_view.Count, false);
            case ConsoleKey.End when !ShowsField || _filter.Text.Length == 0: return Move(_view.Count, false);
        }

        bool typed = key.KeyChar >= ' ' && key.KeyChar != '\x7f' && !control;
        if (typed && ListLook.Numbers && char.IsAsciiDigit(key.KeyChar)) return TakeNumber(number * 10 + (key.KeyChar - '0'));
        if (typed && HasKeys)
        {
            char pressed = char.ToLowerInvariant(key.KeyChar);
            if (_view.Find(node => node.Key != '\0' && char.ToLowerInvariant(node.Key) == pressed && node.IsOpen) is not { } node) return false;
            _at = node;
            Take(node);
            return true;
        }

        if ((!_canFilter && !ShowsField) || HasKeys || (key.KeyChar == ' ' && _filter.Length == 0)) return false;
        if (!ShowsField && key.Key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow or ConsoleKey.Home or ConsoleKey.End) return false;
        if (key.Key == ConsoleKey.Tab) return false;
        int before = _filter.Changes;
        if (!_filter.Press(key)) return false;
        if (_filter.Changes != before && !KeyBurst.IsPasted) FilterChanged();
        return true;
    }

    private void FilterChanged()
    {
        if (Load(_filter.Text) is { } items) Fill(items, keepFilter: true);
        else if (_folds) Unread();
        else Refresh();

        Filtered();
    }

    /// <summary>A number that cannot get another digit answers at once. "1" of 12 items waits for Enter or for "10".</summary>
    private bool TakeNumber(int number)
    {
        List<Node> items = Open();
        if (number < 1 || number > items.Count) return false;
        if (!items[number - 1].IsOpen) return true;
        _at = items[number - 1];
        if (number * 10 > items.Count) Take(_at);
        else _numberTyped = number;
        return true;
    }

    private bool Move(int by, bool wrap)
    {
        List<Node> places = [.. _view.Where(CanStand)];
        if (places.Count == 0) return true;
        int at = _at is null ? 0 : places.IndexOf(_at) + by;
        _at = places[wrap ? (at % places.Count + places.Count) % places.Count : Math.Clamp(at, 0, places.Count - 1)];
        return true;
    }

    private protected override void Clear()
    {
        _filter.Set(string.Empty);
        _numberTyped = 0;
        if (Load(string.Empty) is not null) FilterChanged();
        else Changed();
    }

    /// <summary>
    /// True for the key that chooses an item in a list with check marks: Tab, and Space as long as it cannot belong to the typed
    /// text. "new" and a blank go on to "new york" when there is a New York.
    /// </summary>
    private protected bool IsChoice(ConsoleKeyInfo key) =>
        (key.Key == ConsoleKey.Tab && key.Modifiers == 0 && !InForm) || (key.KeyChar == ' ' && !KeyBurst.IsPasted && (HasKeys || !TakesBlank()));

    private bool TakesBlank()
    {
        string text = _filter.Text;
        if (text.Length == 0 || text[^1] == ' ') return false;
        Build();
        if (_at is { IsNew: true }) return true;
        string word = Fuzzy.Fold(text[(text.LastIndexOf(' ') + 1)..]), more = word + " ";
        foreach (Node node in _view)
        {
            if (node.IsGroup || node.IsNew) continue;
            if ((node.Folded.Contains(word, StringComparison.Ordinal) ? node.Folded : node.FoldedDescription).Contains(more, StringComparison.Ordinal)) return true;
        }

        return false;
    }

    /// <summary>The names in a line with commas between them.</summary>
    private protected List<string> NamesIn(string line, char? after = null) => NamesInLine.Split(line, All.Where(node => !node.IsGroup).Select(node => node.Plain), after);

    /// <summary>Finds an item by its name, or by the start of it when only one fits, or by its number.</summary>
    private protected string? Find(string text, out Node? found)
    {
        if (_folds) ReadAll();
        Build();
        text = text.Trim();
        List<Node> items = [.. _all.Where(node => !node.IsGroup)];
        found = items.Find(node => node.Plain == text) ?? items.Find(node => string.Equals(node.Plain, text, StringComparison.OrdinalIgnoreCase))
            ?? items.Find(node => node.HasValue && node.Value is Enum value && string.Equals(value.ToString(), text, StringComparison.OrdinalIgnoreCase)); // "ReadOnly" is shown as "Read only"
        if (found is null && text.Length > 0)
        {
            string start = Fuzzy.Fold(text);
            List<Node> some = items.FindAll(node => node.Folded.StartsWith(start, StringComparison.Ordinal));
            // The start of a name is enough, but not where a new name is possible.
            if (some.Count == 1 && _makes is null) found = some[0];
            else if (HasKeys && text.Length == 1 && items.Find(node => char.ToUpperInvariant(node.Key) == char.ToUpperInvariant(text[0])) is { } own) found = own;
            else if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number >= 1 && number <= items.Count) found = items[number - 1];
        }

        if (found is null && NewFrom(text) is { } made)
        {
            found = made;
            return null;
        }

        if (found is null)
        {
            if (UI.Plain && text.Length > 0 && Rendering.TerminalDetection.IsInputInteractive())
            {
                // Somebody types and sees the answer, so the list gets shorter and the question comes again.
                _filter.Set(text);
                FilterChanged();
                if (_view.Exists(node => !node.IsGroup)) return Said($"\"{text}\" is not one of the names. These are similar.");
                _filter.Set(string.Empty);
                FilterChanged();
                return Said($"Nothing matches \"{text}\".");
            }

            if (items.Count == 0) return Nothing;
            string names = string.Join(", ", items.Take(8).Select(node => node.Plain)) + (items.Count > 8 ? ", …" : string.Empty);
            return Said($"Please use one of these: {names}.");
        }

        return found.Reason is { } reason ? Said($"\"{found.Plain}\" cannot be chosen: {reason}.") : null;
    }

    /// <summary>Brings the items into this order. The cursor stays on its item.</summary>
    private protected void Reorder(List<Node> order)
    {
        _root.Children.Clear();
        _root.Children.AddRange(order);
        Restructured();
        Build();
    }

    /// <summary>Takes the typed text away. The cursor stays on its item.</summary>
    private protected void ShowAll()
    {
        _slash = false;
        if (!IsFiltered) return;
        _filter.Set(string.Empty);
        FilterChanged();
    }

    private protected void GoTo(Node? node)
    {
        _at = node ?? _at;
        if (_folds) Reveal();
    }

    /// <summary>Goes to the item with this value, also when it is in a closed branch.</summary>
    private protected void GoTo(T value)
    {
        Node? found = ItemWith(value, All);
        if (found is null && _folds && _children is not null)
        {
            ReadAll();
            Restructured();
            found = ItemWith(value, All);
        }

        // An enum can have a value without a name, or some flags together. It is one more item, so Enter keeps it.
        if (found is null && _areOfType && value is Enum)
        {
            _root.Children.Insert(0, found = NodeOf(value, _root));
            Restructured();
            Build();
        }

        GoTo(found);
    }

    internal bool TryCurrent([MaybeNullWhen(false)] out T value)
    {
        Build();
        bool found = _at is { IsOpen: true } or { IsNew: true };
        value = !found ? default : _at!.IsNew ? Made(_at) : _at.Value;
        return found;
    }

    /// <summary>What is wrong when no item can be taken.</summary>
    internal string WhyNothing() =>
        _view.Exists(node => !node.IsGroup) ? Said("There is nothing that can be chosen") : IsFiltered ? Said("Press Backspace to see more items") : Said("There is nothing to choose");
}
