namespace Consolette;

// Keys of the program on the current item, and lists that change while they are open.
public abstract partial class ListPrompt<TSelf, T, TResult>
{
    private readonly OwnKeys<TSelf, T> _own = new();
    private Action? _work;

    private protected override void Pasted()
    {
        Build();
        Node? before = _at;
        FilterChanged();
        Moved(before);
    }

    /// <summary>
    /// Your own key for the current item. The list stays open, and the line below it names the key:
    /// <c>.On("Ctrl+D", "delete", (list, branch) => { Delete(branch); list.Remove(branch); })</c>. The list goes away while your code runs,
    /// so it can print and ask, for example <c>UI.Confirm</c>. Esc in such a question ends your code and goes back to the list. A single letter
    /// needs <c>.Filter(false)</c>.
    /// </summary>
    public TSelf On(string key, StyledLine what, Action<TSelf, T> run)
    {
        _own.Add(key, what.Plain(), null, run ?? throw new ArgumentNullException(nameof(run)));
        return (TSelf)this;
    }

    /// <summary>Your own key for the whole list, also when it has no items: <c>.On("F5", "reload", list => list.Replace(Load()))</c>.</summary>
    public TSelf On(string key, StyledLine what, Action<TSelf> run)
    {
        _own.Add(key, what.Plain(), run ?? throw new ArgumentNullException(nameof(run)), null);
        return (TSelf)this;
    }

    /// <summary>Your own key for the current item with work that is waited for: <c>.On("Ctrl+R", "restart", async (list, server) => await server.Restart())</c>.</summary>
    public TSelf On(string key, StyledLine what, Func<TSelf, T, Task> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return On(key, what, (list, item) => run(list, item).GetAwaiter().GetResult());
    }

    /// <summary>Your own key for the whole list with work that is waited for.</summary>
    public TSelf On(string key, StyledLine what, Func<TSelf, Task> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return On(key, what, list => run(list).GetAwaiter().GetResult());
    }

    /// <summary>Takes an item out of the list, also while it is open. The cursor goes to the next one.</summary>
    public TSelf Remove(T item)
    {
        Build();
        if (_all.Find(node => node.HasValue && EqualityComparer<T>.Default.Equals(node.Value, item)) is not { } gone) return (TSelf)this;
        int place = _at is null ? -1 : _view.IndexOf(_at);
        List<Node> home = _root.Children.Contains(gone) ? _root.Children : gone.Parent!.Children;
        home.Remove(gone);
        RestoreAt(null, place);
        return (TSelf)this;
    }

    /// <summary>Shows other items instead, also while the list is open. The typed text, the chosen items and the place of the cursor stay.</summary>
    public TSelf Replace(params IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Build();
        Node? before = _at;
        int place = before is null ? -1 : _view.IndexOf(before);
        HashSet<T> chosen = [.. _all.Where(node => node.HasValue && node.IsChosen).Select(node => node.Value)];
        List<Node> added = [.. items.Select(item => NodeOf(item, _root))];
        foreach (Node node in added) node.IsChosen = chosen.Contains(node.Value);
        _root.Children.Clear();
        _root.Children.AddRange(added);
        (_gotItems, _allRead) = (true, false);
        RestoreAt(before is { HasValue: true } ? added.Find(node => EqualityComparer<T>.Default.Equals(node.Value, before.Value)) : null, place);
        return (TSelf)this;
    }

    /// <summary>Builds the changed list with the cursor on this item, or at the place where it was.</summary>
    private void RestoreAt(Node? node, int place)
    {
        _at = node;
        Changed();
        Build();
        if (node is not null || place < 0 || _view.Count == 0) return;
        place = Math.Min(place, _view.Count - 1);
        int next = _view.FindIndex(place, CanStand);
        if (next < 0) next = _view.FindLastIndex(place, CanStand);
        if (next >= 0) _at = _view[next];
    }

    private bool TypingFilters => (_canFilter || ShowsField) && !HasKeys;

    private protected override bool UseOwn(ConsoleKeyInfo key)
    {
        if (!_own.Any && _menu is null) return false;
        Build();
        _own.Check(TypingFilters);
        if (_own.For(key, (TSelf)this, _at is { HasValue: true }, _at is null ? default : _at.Value, TypingFilters) is { } run)
        {
            _work = () =>
            {
                run();
                ReadAgain();
            };
            return true;
        }

        return _menu is not null && _at is { HasValue: true } && KeyText.IsMenu(key) && _menu.Open();
    }

    /// <summary>The program may have changed the items too, so their texts are read again.</summary>
    private void ReadAgain()
    {
        Node? before = _at;
        Changed();
        Build();
        Moved(before);
    }

    private protected override Action? TakeWork()
    {
        Action? work = _work;
        _work = null;
        return work;
    }

    // ------------------------------------------------------------------ nothing to choose from

    private protected override string? NothingToAsk()
    {
        if (!FiltersItself || _makes is not null || _own.Any) return null;
        Build();
        return _all.Exists(node => !node.IsGroup) ? null : _whenEmpty ?? (LabelText.Length > 0 ? Said($"\"{LabelText}\" has no items to choose from.") : Said("There is nothing to choose from."));
    }
}
