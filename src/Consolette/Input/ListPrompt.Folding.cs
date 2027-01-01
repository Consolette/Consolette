using System.Globalization;

namespace Consolette;

// Groups and items with items below them that open and close, and the last row that makes a new item.
public abstract partial class ListPrompt<TSelf, T, TResult>
{
    /// <summary>While somebody types, at most so many items are read from closed branches.</summary>
    private const int MostRead = 10_000;

    private bool _folds, _allRead, _hadBranches;

    /// <summary>True when branches open and close. Nobody can do that in a list that is answered with a line of text, so all of them are open there.</summary>
    private bool OpensBranches => _folds && (!UI.Plain || IsSpoken);
    private Func<string, T>? _makes;
    private Node? _new;
    private (string Text, T Value)? _made;

    /// <summary>
    /// All groups and all items with <see cref="Children"/> are closed at first: → opens one, ← closes it or goes to the one above.
    /// Typing finds the items in closed ones too.
    /// </summary>
    public TSelf Folded(bool folded = true)
    {
        _folds = folded;
        return Changed();
    }

    /// <summary>
    /// Takes a word that is not in the list: the last row is then "+ new blue", and the function makes an item from the text.
    /// <c>new SearchBox&lt;Tag&gt;("Tag").Items(tags, t => t.Name).OrNew(text => new Tag(text))</c>.
    /// </summary>
    public TSelf OrNew(Func<string, T> make)
    {
        _makes = make ?? throw new ArgumentNullException(nameof(make));
        return Changed();
    }

    // ------------------------------------------------------------------ open and close

    /// <summary>True when the arrows open and close. While something is typed every branch with a match is open.</summary>
    private protected bool Folds => _folds && !IsFiltered;

    /// <summary>True when Enter opens or closes the current branch, because it cannot be chosen.</summary>
    private bool EnterOpens => Folds && !IsMulti && _at is { IsOpen: false, IsNew: false } node && HasBelow(node);

    private protected override bool Ends(ConsoleKeyInfo key)
    {
        if (!base.Ends(key)) return false;
        Build();
        return !EnterOpens && !(IsMulti && _at is { IsNew: true });
    }

    private bool HasBelow(Node node)
    {
        if (node.Children.Count > 0) return true;
        if (node.IsFilled || !node.HasValue || _children is null) return false;
        return node.HasMore ??= !IsInsideItself(node) && ItemsBelow(node.Value).Count > 0;
    }

    /// <summary>The items below an item. In a folder that nobody may read there are none.</summary>
    private List<T> ItemsBelow(T item)
    {
        try
        {
            return [.. _children!(item) ?? []];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>A link that leads back to a folder above would go round and round.</summary>
    private static bool IsInsideItself(Node node)
    {
        for (Node? up = node.Parent; up is not null; up = up.Parent)
        {
            if (up.HasValue && EqualityComparer<T>.Default.Equals(up.Value, node.Value)) return true;
        }

        return false;
    }

    private void ReadChildren(Node node)
    {
        if (_children is null || node.IsFilled || !node.HasValue) return;
        node.IsFilled = true;
        if (IsInsideItself(node)) return;
        foreach (T child in ItemsBelow(node.Value)) node.Children.Add(NodeOf(child, node));
    }

    /// <summary>Reads what is in the closed branches, the upper ones first, so that typing finds it.</summary>
    private protected void ReadAll()
    {
        if (_allRead || !_folds) return;
        _allRead = true;
        ReadBelow(_root);
    }

    private protected void ReadBelow(Node top)
    {
        if (_children is null) return;
        int read = 0;
        var waiting = new Queue<Node>([top]);
        while (read < MostRead && waiting.TryDequeue(out Node? node))
        {
            if (!node.IsFilled)
            {
                ReadChildren(node);
                read += node.Children.Count;
            }

            foreach (Node child in node.Children) waiting.Enqueue(child);
        }

        if (read > 0) Restructured();
    }

    /// <summary>The rows that are not in a closed branch.</summary>
    private List<Node> Unfolded()
    {
        // An item that was found while typing stays visible when the text is deleted.
        for (Node? up = _at?.Parent; up is not null; up = up.Parent) up.IsUnfolded = true;
        var view = new List<Node>();
        int closed = int.MaxValue;
        foreach (Node node in _all)
        {
            if (node.Depth > closed) continue;
            closed = node.IsUnfolded ? int.MaxValue : node.Depth;
            view.Add(node);
        }

        return view;
    }

    /// <summary>Opens everything above the current item.</summary>
    private void Reveal()
    {
        Restructured();
        Build();
    }

    /// <summary>The filter has changed, and closed branches may have to be read for it.</summary>
    private void Unread() => Reveal();

    private bool Unfold(Node node, bool open)
    {
        node.IsUnfolded = open;
        Reveal();
        return true;
    }

    private bool OpenBranch()
    {
        if (_at is not { } node || !HasBelow(node)) return true;
        return node.IsUnfolded ? Move(1, wrap: false) : Unfold(node, open: true);
    }

    private bool CloseBranch()
    {
        if (_at is not { } node) return true;
        if (node.IsUnfolded && HasBelow(node)) return Unfold(node, open: false);
        if (node.Parent is { } up && _view.Contains(up)) _at = up;
        return true;
    }

    /// <summary>The sign of a branch, the same width for everything else, or nothing in a list without closed branches.</summary>
    private protected Row FoldSign(Node node, UiStyle color)
    {
        if (!_folds) return [];
        if (node.IsNew || !HasBelow(node)) return RowKit.Of("  ", default);
        bool open = IsFiltered ? node.LeadsToFound : node.IsUnfolded, ascii = IsAscii || ThemeManager.Current.Glyphs == ThemeGlyphs.Ascii;
        return RowKit.Of(open ? ascii ? "- " : "▾ " : ascii ? "+ " : "▸ ", color);
    }

    /// <summary>How many items are in a closed group: "Europe 12".</summary>
    private string SizeOf(Node node) => !_folds || node.HasValue || node.IsNew || node.Size == 0 ? string.Empty : "  " + node.Size.ToString(CultureInfo.InvariantCulture);

    /// <summary>What the arrows and Enter do on this row, for the line with the keys. Who listens would hear other names after every step, so there they stay.</summary>
    private (string Key, string What)[] FoldKeys => IsSpoken ? Folds ? [("→", "open"), ("←", "close")] : []
        : !Folds || EnterOpens || _at is not { } node ? []
        : HasBelow(node) ? [node.IsUnfolded ? ("←", "close") : ("→", "open")]
        : node.Depth > 0 ? [("←", "up")] : [];

    // ------------------------------------------------------------------ a new item

    /// <summary>The row for the typed text, when the program takes new items and none has this name.</summary>
    private Node? NewRow(string[] words)
    {
        if (_makes is null || words.Length == 0) return null;
        string text = _filter.Text.Trim();
        if (_all.Exists(node => node.HasValue && string.Equals(node.Plain, text, StringComparison.OrdinalIgnoreCase))) return null;
        UiTheme theme = ThemeManager.Current;
        (_new ??= new Node { IsNew = true }).Plain = text;
        _new.Name = RowKit.Of("+ ", theme.SuccessStyle).Put(Said("new") + " ", theme.MutedStyle).Put(RowKit.Clean(text), theme.TextStyle);
        return _new;
    }

    /// <summary>The item for the typed text. The program is asked once for every text.</summary>
    private T Made(Node node)
    {
        if (_made is { } made && made.Text == node.Plain) return made.Value;
        T value = _makes!(node.Plain);
        _made = (node.Plain, value);
        return value;
    }

    /// <summary>Puts a new item into the list. The typed text goes.</summary>
    private protected Node Keep(Node node)
    {
        Node added = NodeOf(Made(node), _root);
        _root.Children.Add(added);
        (_at, _made) = (added, null);
        _filter.Set(string.Empty);
        Reveal();
        return added;
    }

    private Node? NewFrom(string text) => _makes is null || text.Length == 0 ? null : Keep(new Node { IsNew = true, Plain = text });
}
