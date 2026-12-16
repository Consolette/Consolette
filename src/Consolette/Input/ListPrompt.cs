using System.Diagnostics.CodeAnalysis;
using System.Globalization;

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
        public bool IsGroup;
        public string GroupName = string.Empty;
        public Node? Parent;
        public readonly List<Node> Children = [];
        public int Depth;
        public int Number;
        public bool IsChosen;
        public bool IsFilled;

        // Filled when the list is shown.
        public Row Name = [];
        public string Folded = string.Empty, Plain = string.Empty;
        public string FoldedDescription = string.Empty;
        public string Description = string.Empty;
        public string? Reason;
        public char Key;
        public List<int>? Hits;

        public bool IsOpen => !IsGroup && Reason is null;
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
    private SelectStyle? _look, _measured;
    private int? _pageSize;
    private bool _wraps, _canFilter = true, _leavesOnly, _keysFromStart;
    private bool _isBuilt;
    private List<Node> _all = [], _view = [];
    private Node? _at;
    private int _top, _nameWidth, _describedWidth, _numberTyped;

    private protected ListPrompt(StyledLine? label, IInputReader? reader) : base(label, reader) => _into = _root;

    // ------------------------------------------------------------------ settings

    /// <summary>Adds items.</summary>
    public TSelf Items(params IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        foreach (T item in items) _into.Children.Add(new Node { Value = item, Parent = _into });
        return Changed();
    }

    /// <summary>Adds items and says which text to show for them.</summary>
    public TSelf Items(IEnumerable<T> items, Func<T, string> name) => Show(name).Items(items);

    /// <summary>Says which text to show for an item. Without it the item is shown as its <c>ToString()</c>.</summary>
    public TSelf Show(Func<T, string> name)
    {
        ArgumentNullException.ThrowIfNull(name);
        _name = item => name(item);
        return Changed();
    }

    /// <summary>Says which text in colors to show for an item: <c>.Show(x => UI.Line(x.Name).Muted(x.Region))</c>.</summary>
    public TSelf Show(Func<T, StyledLine> name)
    {
        _name = name ?? throw new ArgumentNullException(nameof(name));
        return Changed();
    }

    /// <summary>Adds a group with items.</summary>
    public TSelf Group(string name, params IEnumerable<T> items) => Group(name, _ => Items(items));

    /// <summary>Adds a group and fills it, also with other groups: <c>.Group("Europe", g => g.Group("England", "London", "Leeds"))</c>.</summary>
    public TSelf Group(string name, Action<TSelf> fill)
    {
        ArgumentNullException.ThrowIfNull(fill);
        Node outside = _into;
        var group = new Node { IsGroup = true, GroupName = name ?? string.Empty, Parent = outside };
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

        return Changed();
    }

    /// <summary>Makes groups from the items themselves: <c>.Groups(x => x.Region)</c>. More than one makes groups in groups.</summary>
    public TSelf Groups(params Func<T, string>[] by)
    {
        _groupBy = by ?? throw new ArgumentNullException(nameof(by));
        return Changed();
    }

    /// <summary>Shows items below other items, for example the folders in a folder. Every one of them can be chosen.</summary>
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
    public TSelf Describe(Func<T, string?> text)
    {
        _describe = text ?? throw new ArgumentNullException(nameof(text));
        return Changed();
    }

    /// <summary>Return a reason for the items that cannot be chosen, and null for the others: <c>.Disable(x => x.Stock == 0 ? "sold out" : null)</c>.</summary>
    public TSelf Disable(Func<T, string?> reason)
    {
        _reason = reason ?? throw new ArgumentNullException(nameof(reason));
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
    public TSelf PageSize(int rows)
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
            return [.. Open().Select(node => node.Value)];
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

    private protected SelectStyle ListLook => _look ?? UI.Prompts.ListStyle;

    /// <summary>True for a list with a visible field for the filter.</summary>
    private protected virtual bool ShowsField => false;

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
    private protected virtual string Nothing => "(nothing to choose)";

    private protected bool IsFiltered => _filter.Text.Length > 0;

    /// <summary>Shows other items, with or without the text that was typed.</summary>
    private protected void Replace(IEnumerable<T> items, bool keepFilter = false)
    {
        if (!keepFilter) _filter.Set(string.Empty);
        _root.Children.Clear();
        _root.Children.AddRange(items.Select(item => new Node { Value = item, Parent = _root }));
        (_isBuilt, _at) = (false, null);
        Build();
    }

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

    private protected override string Hint => UI.Plain ? base.Hint : string.Empty;

    /// <summary>The items of the filtered list, without the names of groups.</summary>
    private List<Node> Open()
    {
        Build();
        return [.. _view.Where(node => !node.IsGroup)];
    }

    private protected TSelf Changed()
    {
        _isBuilt = false;
        return (TSelf)this;
    }

    private bool IsInline => ListLook.Inline && !ShowsField && !_all.Exists(node => node.IsGroup || node.Depth > 0);

    private bool CanStand(Node node) => node.IsGroup ? IsMulti && Below(node).Any(child => child.IsOpen) : node.IsOpen;

    private protected static IEnumerable<Node> Below(Node node) => node.Children.SelectMany(child => Below(child).Prepend(child));

    private protected string NameOf(T item) => (_name is null ? Answers.Text(item) : _name(item).PlainText).ReplaceLineEndings(" ");

    // ------------------------------------------------------------------ the tree and the filter

    private void Build()
    {
        if (_isBuilt) return;
        _isBuilt = true;
        Node root = _root;
        if (_groupBy.Length > 0) root = Grouped();
        _all = [];
        UiTheme theme = ThemeManager.Current;
        foreach (Node child in root.Children) Add(child, 0, []);
        if (_at is not null && !_all.Contains(_at)) _at = null;
        Refresh();

        void Add(Node node, int depth, HashSet<T> above)
        {
            node.Depth = depth;
            _all.Add(node);
            if (node.IsGroup)
            {
                node.Name = RowKit.Of(RowKit.Clean(node.GroupName), theme.TextStyle.Bold());
                node.Plain = node.GroupName;
            }
            else
            {
                StyledLine line = _name is not null ? _name(node.Value) : UI.Values.Of(node.Value)?.Look(node.Value!) as StyledLine ?? Answers.Text(node.Value);
                node.Name = [.. line.Row(theme, theme.TextStyle).Select(s => new TextSegment(RowKit.Clean(s.Text.ReplaceLineEndings(" ")), s.Style))];
                node.Plain = string.Concat(node.Name.Select(s => s.Text));
                node.Description = _describe?.Invoke(node.Value)?.ReplaceLineEndings(" ") ?? string.Empty;
                node.Reason = _reason?.Invoke(node.Value) is { Length: > 0 } reason ? reason : null;
                node.Folded = Fuzzy.Fold(_searchBy is null ? node.Plain : _searchBy(node.Value));
                node.FoldedDescription = _searchBy is null && node.Description.Length > 0 ? Fuzzy.Fold(node.Description) : string.Empty;
                if (_children is not null && !node.IsFilled && above.Add(node.Value))
                {
                    node.IsFilled = true;
                    node.Children.AddRange((_children(node.Value) ?? []).Select(child => new Node { Value = child, Parent = node }));
                    if (_leavesOnly && node.Children.Count > 0) (node.IsGroup, node.GroupName) = (true, node.Plain);
                    foreach (Node child in node.Children) Add(child, depth + 1, above);
                    above.Remove(node.Value);
                    return;
                }
            }

            foreach (Node child in node.Children) Add(child, depth + 1, above);
        }
    }

    /// <summary>Puts the items into the groups they name themselves. The groups come in the order of their first item.</summary>
    private Node Grouped()
    {
        var root = new Node();
        foreach (Node node in _root.Children)
        {
            Node into = root;
            if (!node.IsGroup)
            {
                foreach (Func<T, string> by in _groupBy)
                {
                    string name = by(node.Value);
                    Node? group = into.Children.Find(child => child.IsGroup && child.GroupName == name);
                    if (group is null) into.Children.Add(group = new Node { IsGroup = true, GroupName = name, Parent = into });
                    into = group;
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
        foreach (Node node in _all) node.Hits = null;
        if (words.Length == 0)
        {
            _view = [.. _all];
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
                    for (Node? up = node.Parent; up is not null && up != _root; up = up.Parent) keep.Add(up);
                }

                _view = [.. _all.Where(keep.Contains)];
            }
            else
            {
                _view = [.. found.OrderBy(f => f.Points).Select(f => f.Node)];
            }

            _at = best;
        }

        _measured = null;
        int number = 0;
        var used = new HashSet<char>();
        foreach (Node node in _view)
        {
            node.Number = node.IsGroup ? 0 : ++number;
            node.Key = '\0';
            if (node.IsGroup) continue;
            if (_key is not null) node.Key = _key(node.Value);
            else if (_keysFromStart) node.Key = node.Folded.FirstOrDefault(c => char.IsAsciiLetterOrDigit(c) && used.Add(c));
        }

        if (_at is null || !_view.Contains(_at) || !CanStand(_at)) _at = _view.Find(node => !node.IsGroup && CanStand(node));
        _top = 0;
    }

    /// <summary>The columns that the names and the second texts need in this look.</summary>
    private void MeasureNames()
    {
        SelectStyle look = ListLook;
        if (ReferenceEquals(_measured, look)) return;
        _measured = look;
        _nameWidth = _describedWidth = 0;
        foreach (Node node in _view)
        {
            _nameWidth = Math.Max(_nameWidth, node.Depth * 2 + SignWidth(node) + node.Name.Columns());
            _describedWidth = Math.Max(_describedWidth, CharacterWidth.Width(Second(node)));
        }
    }

    private static string Second(Node node) => node.Reason is { } reason ? $"({reason})" : node.Description;

    private bool HasKeys => _key is not null || _keysFromStart;

    // ------------------------------------------------------------------ keys

    private protected override bool Use(ConsoleKeyInfo key)
    {
        Build();
        bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;
        int number = _numberTyped;
        _numberTyped = 0;
        switch (key.Key)
        {
            case ConsoleKey.UpArrow: return Move(-1, _wraps);
            case ConsoleKey.DownArrow: return Move(1, _wraps);
            case ConsoleKey.LeftArrow when IsInline: return Move(-1, _wraps);
            case ConsoleKey.RightArrow when IsInline: return Move(1, _wraps);
            case ConsoleKey.P when control: return Move(-1, _wraps);
            case ConsoleKey.N when control: return Move(1, _wraps);
            case ConsoleKey.PageUp: return Move(-(_pageSize ?? RowsOfAPicture), false);
            case ConsoleKey.PageDown: return Move(_pageSize ?? RowsOfAPicture, false);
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

        if ((!_canFilter && !ShowsField) || HasKeys || (key.KeyChar == ' ' && _filter.Text.Length == 0)) return false;
        if (!ShowsField && key.Key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow or ConsoleKey.Home or ConsoleKey.End) return false;
        string before = _filter.Text;
        if (!_filter.Press(key)) return false;
        if (_filter.Text == before) return true;
        FilterChanged();
        return true;
    }

    private void FilterChanged()
    {
        if (Load(_filter.Text) is { } items) Replace(items, keepFilter: true);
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

    /// <summary>Finds an item by its name, or by the start of it when only one fits, or by its number.</summary>
    private protected string? Find(string text, out Node? found)
    {
        Build();
        text = text.Trim();
        List<Node> items = [.. _all.Where(node => !node.IsGroup)];
        found = items.Find(node => node.Plain == text) ?? items.Find(node => string.Equals(node.Plain, text, StringComparison.OrdinalIgnoreCase));
        if (found is null && text.Length > 0)
        {
            string start = Fuzzy.Fold(text);
            List<Node> some = items.FindAll(node => node.Folded.StartsWith(start, StringComparison.Ordinal));
            if (some.Count == 1) found = some[0];
            else if (HasKeys && text.Length == 1 && items.Find(node => char.ToUpperInvariant(node.Key) == char.ToUpperInvariant(text[0])) is { } own) found = own;
            else if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number >= 1 && number <= items.Count) found = items[number - 1];
        }

        if (found is null)
        {
            if (UI.Plain && text.Length > 0 && Rendering.TerminalDetection.IsInputInteractive())
            {
                // Somebody types and sees the answer, so the list gets shorter and the question comes again.
                _filter.Set(text);
                FilterChanged();
                if (_view.Exists(node => !node.IsGroup)) return $"\"{text}\" is not one of the names. These are similar.";
                _filter.Set(string.Empty);
                FilterChanged();
                return $"Nothing matches \"{text}\".";
            }

            string names = string.Join(", ", items.Take(8).Select(node => node.Plain));
            return $"Please use one of these: {names}{(items.Count > 8 ? ", …" : string.Empty)}.";
        }

        return found.Reason is { } reason ? $"\"{found.Plain}\" cannot be chosen: {reason}." : null;
    }

    private protected void GoTo(Node? node) => _at = node ?? _at;

    internal bool TryCurrent([MaybeNullWhen(false)] out T value)
    {
        Build();
        value = _at is { IsGroup: false, IsOpen: true } ? _at.Value : default;
        return _at is { IsGroup: false, IsOpen: true };
    }

    // ------------------------------------------------------------------ the picture

    /// <summary>The names of the keys for the line below the list, without the ones for filtering.</summary>
    private protected abstract (string Key, string What)[] KeyNames { get; }

    /// <summary>What stands before the names of the keys, for example "3 of 12 chosen".</summary>
    private protected virtual string Count => string.Empty;

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Build();
        MeasureNames();
        bool field = ShowsField || _filter.Text.Length > 0;
        (string, string)[] keys = KeyNames;
        if (HasKeys) keys = [.. keys, ("letter", "choose at once")];
        else if (_canFilter && !ShowsField) keys = [.. keys, ("type", "to filter")];
        return With(theme,
            field: field ? room => FilterRow(theme, active, room) : null,
            body: (room, rows) => Body(theme, active, room, rows),
            keys: room =>
            {
                (string, string) move = (IsInline && Inline(theme, ListLook, active, room) is not null ? "←→" : "↑↓", "move");
                // What does not fit is left out, so the keys that nobody can guess come first.
                return PromptLook.Keys(room, Count, theme, IsMulti ? [.. keys[..2], move, .. keys[2..]] : [move, .. keys]);
            });
    }

    /// <summary>The field with what the user typed to find an item.</summary>
    private protected Row FilterRow(UiTheme theme, bool active, int room) =>
        _filter.Show(room, active, theme.TextStyle, theme.MutedStyle, theme.TextStyle.WithReverse(true), _filter.Text.Length == 0 ? FieldHint : string.Empty);

    /// <summary>The first visible item when only this number of rows is there. The current one is always among them.</summary>
    private protected int FirstOf(int count)
    {
        Scroll(_at is null ? 0 : _view.IndexOf(_at), count);
        return _top;
    }

    private int SignWidth(Node node)
    {
        SelectStyle look = ListLook;
        int width = 0;
        if (SwitchWidth > 0) width += SwitchWidth + 3;
        if (IsMulti && SwitchWidth == 0) width += CharacterWidth.Width(look.Checks.On) + 1;
        else if (look.Radio is { } radio && !node.IsGroup) width += CharacterWidth.Width(radio.On) + 1;
        if (look.Numbers && !node.IsGroup) width += Digits() + 2;
        if (HasKeys && !node.IsGroup) width += 3;
        return width;
    }

    private int Digits() => _all.Count(node => !node.IsGroup).ToString(CultureInfo.InvariantCulture).Length;

    private List<Row> Body(UiTheme theme, bool active, int room, int left)
    {
        if (UI.Plain) return PlainList(theme, room);
        if (_preview is null || _at is null || _at.IsGroup) return List(theme, active, room, left);
        int page = Math.Min(left, _pageSize ?? RowsOfAPicture);
        UiComponent? preview = _preview(_at.Value);
        int first = ListLook.Pointer.Length + _nameWidth + 2 + (_describedWidth > 0 ? Math.Min(_describedWidth, 24) + 2 : 0);
        int beside = room - first - 3;
        if (preview is not null && beside < Math.Min(20, RowKit.Widest(preview.RowsFor(200))))
        {
            // Too narrow for two columns: the preview stands below, when there are rows for it.
            List<Row> list = List(theme, active, room, left > 12 || left == int.MaxValue ? page : left);
            int rest = left == int.MaxValue ? RowsOfAPicture : left - list.Count - 1;
            return rest < 3 ? list : [.. list, [], .. preview.RowsFor(room).Take(rest)];
        }

        List<Row> rows = List(theme, active, preview is null ? room : first, left);
        if (preview is null) return rows;
        List<Row> picture = preview.RowsFor(beside);
        int height = Math.Min(left, Math.Max(rows.Count, Math.Min(picture.Count, Math.Max(page, rows.Count))));
        while (rows.Count < height) rows.Add([]);
        for (int i = 0; i < height; i++)
        {
            rows[i] = rows[i].Cut(first).Pad(first).Put(" │ ", theme.BorderStyle).Put(i < picture.Count ? picture[i] : []);
        }

        return rows;
    }

    private List<Row> List(UiTheme theme, bool active, int room, int left)
    {
        if (_view.Count == 0)
        {
            string text = _filter.Text.Length > 0 ? $"Nothing matches \"{_filter.Text}\"" : Nothing;
            return [RowKit.Of("  " + text, theme.MutedStyle)];
        }

        SelectStyle look = ListLook;
        if (IsInline && Inline(theme, look, active, room) is { } line && line.Count <= Math.Min(left, 3)) return line;
        int pointer = Math.Max(CharacterWidth.Width(look.Pointer), CharacterWidth.Width(look.Rest));
        if (look.Filled) pointer = 1;
        // The window height decides, but a list of a hundred items does not fill a big window completely.
        int page = Math.Min(left, _pageSize ?? (left == int.MaxValue ? RowsOfAPicture : Math.Max(RowsOfAPicture, left / 2)));

        // The second text stands beside the names when there is room for it, else below the current item. There it takes
        // rows from the list, and then a list that seemed to fit may need the bar at the side after all.
        int bar = _view.Count > page ? 2 : 0;
        int inner, names, second, count;
        bool beside;
        List<Row> below;
        while (true)
        {
            inner = Math.Max(1, room - pointer - (look.Filled ? 1 : 0) - bar);
            (names, second) = Share(inner, _nameWidth, _describedWidth);
            beside = second > 0 && inner - names - 2 >= Math.Min(second, 16);
            below = [];
            if (!beside && second > 0 && _at is not null && Beside(_at) is { Length: > 0 } about && inner > 4)
            {
                int indent = Math.Min(inner / 2, _at.Depth * 2 + SignWidth(_at) - (SwitchWidth > 0 ? SwitchWidth + 3 : 0));
                below = [.. RowKit.Wrap(about, theme.MutedStyle, inner - indent).Take(2).Select(row => RowKit.Of(RowKit.Space(pointer + indent), default).Put(row))];
                // The items are more important: at least two of them stay visible.
                if (page - below.Count < Math.Min(2, _view.Count)) below = [];
            }

            count = Math.Max(1, Math.Min(page - below.Count, _view.Count));
            if (bar > 0 || count == _view.Count) break;
            bar = 2;
        }

        int at = _at is null ? 0 : _view.IndexOf(_at);
        Scroll(at, count);

        int width = pointer + names + (beside ? 2 + Math.Min(second, inner - names - 2) : 0) + (look.Filled ? 1 : 0);
        var rows = new List<Row>();
        for (int i = _top; i < Math.Min(_view.Count, _top + count); i++)
        {
            Node node = _view[i];
            rows.Add(ItemRow(theme, look, node, node == _at, active, pointer, names, beside, width, room - bar));
            if (node == _at) rows.AddRange(below);
        }

        if (bar > 0) RowMarks.Bar(rows, Math.Min(width + 1, room - 1), _top, count, _view.Count, theme);
        return rows;
    }

    /// <summary>The items beside each other, or null when one of them is too wide.</summary>
    private List<Row>? Inline(UiTheme theme, SelectStyle look, bool active, int room)
    {
        var rows = new List<Row> { new() };
        foreach (Node node in _view)
        {
            Row item = Signs(theme, look, node, node == _at, active).Put(node == _at ? node.Name : Highlighted(theme, node, false, !node.IsOpen, default));
            UiStyle color = active ? look.Tone.Style(theme).WithBold(false) : theme.MutedStyle;
            Row cell = node == _at
                ? RowKit.Of("▐", color).Put(item.OnStyle(RowKit.Filled(color.Foreground).Bold())).Put("▌", color)
                : RowKit.Of(" ", default).Put(item).Put(" ", default);
            if (cell.Columns() > room) return null;
            if (rows[^1].Count > 0 && rows[^1].Columns() + 1 + cell.Columns() > room) rows.Add([]);
            rows[^1].Put(rows[^1].Count > 0 ? " " : string.Empty, default).Put(cell);
        }

        return rows;
    }

    /// <summary>Moves the visible part only as much as needed, and shows the name of the group above its first item.</summary>
    private void Scroll(int at, int count)
    {
        if (at < _top) _top = at;
        if (at >= _top + count) _top = at - count + 1;
        while (_top > 0 && _top == at && count > 1 && _view[_top - 1].IsGroup && at - _top < count - 1) _top--;
        _top = Math.Clamp(_top, 0, Math.Max(0, _view.Count - count));
    }

    private Row ItemRow(UiTheme theme, SelectStyle look, Node node, bool current, bool active, int pointer, int names, bool beside, int width, int room)
    {
        UiStyle color = current ? active ? look.Tone.Style(theme).WithBold(false) : theme.TextStyle : theme.MutedStyle;
        bool closed = !node.IsGroup && !node.IsOpen;
        bool filled = look.Filled && current;
        Row row = look.Filled ? RowKit.Of(filled ? "▐" : " ", color)
            : RowKit.Of(current ? look.Pointer : look.Rest, current ? color.Bold() : theme.BorderStyle).Pad(pointer);

        var text = new Row();
        text.Put(RowKit.Space(node.Depth * 2), default);
        text.Put(Signs(theme, look, node, current, active));
        text.Put(Highlighted(theme, node, current, closed, color));
        int side = SwitchWidth;
        if (side > 0 && names > side + 2) text = text.Cut(names - side - 1).Pad(names - side).Put(Switch(node, theme));
        text = text.Cut(names);
        if (beside && Beside(node) is { Length: > 0 } second)
        {
            text.Pad(names + 2).Put(RowKit.Shorten(second, Math.Max(1, width - pointer - names - 2 - (look.Filled ? 1 : 0))), theme.MutedStyle);
        }

        if (filled)
        {
            UiStyle back = RowKit.Filled(color.Foreground);
            return row.Put(text.Pad(width - 2).OnStyle(back)).Put("▌", color);
        }

        row.Put(text);
        return look.Soft && current ? row.Pad(Math.Min(width + 1, room)).On(theme.Selection) : row;
    }

    /// <summary>Everything that stands before the name: a check mark, a round sign, a number, a key.</summary>
    private Row Signs(UiTheme theme, SelectStyle look, Node node, bool current, bool active)
    {
        UiStyle color = active ? look.Tone.Style(theme).WithBold(false) : theme.TextStyle;
        var row = new Row();
        if (IsMulti && SwitchWidth == 0)
        {
            var (on, off, some) = look.Checks;
            int state = State(node);
            if (!CanCheck(node)) row.Put(RowKit.Space(CharacterWidth.Width(on) + 1), default);
            else row.Put((state == 2 ? on : state == 1 ? some : off) + " ", state > 0 ? theme.SuccessStyle.WithBold(false) : theme.MutedStyle);
        }
        else if (look.Radio is { } radio && !node.IsGroup)
        {
            row.Put((current ? radio.On : radio.Off) + " ", current ? color : theme.MutedStyle);
        }

        if (look.Numbers && !node.IsGroup) row.Put(node.Number.ToString(CultureInfo.InvariantCulture).PadLeft(Digits()) + ". ", current ? color : theme.MutedStyle);
        if (HasKeys && !node.IsGroup) row.Put(node.Key == '\0' ? "   " : node.Key + "  ", current ? color.Bold() : theme.WarningStyle.WithBold(false));
        return row;
    }

    /// <summary>The name with the letters that match the filter in another color.</summary>
    private protected Row Highlighted(UiTheme theme, Node node, bool current, bool closed, UiStyle color)
    {
        Row name = closed ? node.Name.OnStyle(theme.MutedStyle)
            : current ? [.. node.Name.Select(s => new TextSegment(s.Text, s.Style == theme.TextStyle ? color.Bold() : s.Style.Bold()))]
            : node.Name;
        if (_filter.Text.Length == 0 || node.IsGroup || _searchBy is not null || _fits is not null) return name;
        if (node.Hits is null)
        {
            node.Hits = [];
            _ = Fuzzy.Match(node.Folded, Fuzzy.Fold(_filter.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries), node.Hits);
        }

        if (node.Hits.Count == 0) return name;
        var hits = new HashSet<int>(node.Hits);
        UiStyle hit = RowMarks.Hit(theme);
        return RowMarks.Paint(name, i => hits.Contains(i) ? hit : null);
    }

    /// <summary>2: chosen, 1: a group with some chosen items, 0: not chosen.</summary>
    private protected static int State(Node node)
    {
        if (!node.IsGroup) return node.IsChosen ? 2 : 0;
        int open = 0, chosen = 0;
        foreach (Node child in Below(node))
        {
            if (child.IsGroup) continue;
            if (child.IsChosen) chosen++;
            if (child.IsOpen || child.IsChosen) open++;
        }

        return chosen == 0 ? 0 : chosen == open ? 2 : 1;
    }
}
