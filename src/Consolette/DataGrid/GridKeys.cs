namespace Consolette;

// Keys of the program on the current row, and data that changes while the grid is open.
public abstract partial class GridPrompt<TSelf, T, TResult>
{
    private readonly OwnKeys<TSelf, T> _own = new();
    private Action? _work;
    private Action<T>? _onClick;
    private string? _whenEmpty;

    /// <summary>
    /// Your own key for the current row. The grid stays open, and the last line names the key:
    /// <c>.On("Ctrl+R", "restart", (grid, server) => server.Restart())</c>. Your code can print and ask, for example <c>UI.Confirm</c>: the
    /// question stands in the last rows of the window, and Esc goes back to the grid. A single letter needs <c>.Filter(false)</c>.
    /// </summary>
    public TSelf On(string key, StyledLine what, Action<TSelf, T> run)
    {
        _own.Add(key, what.Plain(), null, run ?? throw new ArgumentNullException(nameof(run)));
        return (TSelf)this;
    }

    /// <summary>Your own key for the whole grid, also when it has no rows: <c>.On("F5", "reload", grid => grid.Replace(Load()))</c>.</summary>
    public TSelf On(string key, StyledLine what, Action<TSelf> run)
    {
        _own.Add(key, what.Plain(), run ?? throw new ArgumentNullException(nameof(run)), null);
        return (TSelf)this;
    }

    /// <summary>Your own key for the current row with work that is waited for.</summary>
    public TSelf On(string key, StyledLine what, Func<TSelf, T, Task> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return On(key, what, (grid, item) => run(grid, item).GetAwaiter().GetResult());
    }

    /// <summary>Your own key for the whole grid with work that is waited for.</summary>
    public TSelf On(string key, StyledLine what, Func<TSelf, Task> run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return On(key, what, grid => run(grid).GetAwaiter().GetResult());
    }

    /// <summary>
    /// Does this when somebody clicks on a row: <c>.OnClick(server => Show(server))</c>. One click is enough. The cursor goes there first, and in a
    /// table with check marks the row is switched. It needs a window with <see cref="UiScreen.Mouse"/>, also one with a loop of its own.
    /// </summary>
    public TSelf OnClick(Action<T> action)
    {
        _onClick = action ?? throw new ArgumentNullException(nameof(action));
        return (TSelf)this;
    }

    /// <summary>The same with work that is waited for.</summary>
    public TSelf OnClick(Func<T, Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return OnClick(item => action(item).GetAwaiter().GetResult());
    }

    /// <summary>Takes a row out, also while the grid is open. The cursor goes to the next one.</summary>
    public TSelf Remove(T item)
    {
        T[] now = Data.Items;
        int gone = Array.FindIndex(now, one => EqualityComparer<T>.Default.Equals(one, item));
        if (gone >= 0) Show([.. now[..gone], .. now[(gone + 1)..]], row => row == gone ? -1 : row > gone ? row - 1 : row);
        return (TSelf)this;
    }

    /// <summary>Shows other rows instead, also while the grid is open. The order, the filter, the chosen rows and the place of the cursor stay.</summary>
    public TSelf Replace(params IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        T[] before = Data.Items, now = [.. items];
        var places = new Dictionary<ValueTuple<T>, int>(now.Length);
        for (int i = 0; i < now.Length; i++) places.TryAdd(new ValueTuple<T>(now[i]), i);
        Show(now, row => places.GetValueOrDefault(new ValueTuple<T>(before[row]), -1));
        return (TSelf)this;
    }

    /// <summary>
    /// What a grid without any rows says: <c>.WhenEmpty("No servers yet.")</c>. Nobody is asked then: <c>TryAsk</c> shows the text and returns
    /// false, and <c>Ask</c> throws an <see cref="InvalidOperationException"/> with it.
    /// </summary>
    public TSelf WhenEmpty(StyledLine text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _whenEmpty = text.PlainText;
        return (TSelf)this;
    }

    /// <summary>Shows these rows with the same order and the same filter.</summary>
    /// <param name="items">All rows.</param>
    /// <param name="placeOf">Where a row of before is now, or -1.</param>
    private void Show(T[] items, Func<int, int> placeOf)
    {
        GridRows<T> before = Data, now = RowsOf(items, before.Columns);
        int current = Current, place = _place, held = _held < 0 ? -1 : before.Visible[_held];
        (int[] marked, bool isUp) = (MarkedRows, _far < _anchor);
        if (before.SortedBy >= 0) now.Sort(before.SortedBy, before.IsDescending);
        if (before.FilterText.Length > 0) now.Filter(before.FilterText);
        Renumber(placeOf);
        _rows = now;
        int row = current < 0 ? -1 : placeOf(current);
        int found = row < 0 ? -1 : now.PlaceOf(row);
        Go(found >= 0 ? found : place);
        _held = held >= 0 && placeOf(held) is >= 0 and var pressed ? now.PlaceOf(pressed) : -1;
        MarkAgain(Array.ConvertAll(marked, one => placeOf(one)), isUp);
    }

    /// <summary>The rows have other numbers now.</summary>
    private protected virtual void Renumber(Func<int, int> placeOf)
    {
    }

    /// <summary>The user writes the filter now.</summary>
    private protected bool IsTypingText => InText;

    /// <summary>True when a blank belongs to the typed text: "new" goes on to "new york" when there is a New York.</summary>
    private protected bool TakesBlank()
    {
        string text = _editor.Text;
        return text.Length > 0 && text[^1] != ' ' && Data.GoesOn(Fuzzy.Fold(text[(text.LastIndexOf(' ') + 1)..]) + " ");
    }

    private protected override bool UseOwn(ConsoleKeyInfo key)
    {
        if ((!_own.Any && _menu is null) || _help) return false;
        _own.Check(TypingFilters);
        int row = Current;
        if (_own.For(key, (TSelf)this, row >= 0, row < 0 ? default : Data.Items[row], _filtering) is { } run)
        {
            Work(run);
            return true;
        }

        return _menu is not null && row >= 0 && KeyText.IsMenu(key) && _menu.Open();
    }

    /// <summary>Does this as soon as the key or the click is used.</summary>
    private void Work(Action run) => _work = () =>
    {
        run();
        ReadAgain();
    };

    /// <summary>The program may have changed the values of the rows.</summary>
    private void ReadAgain() => Show(Data.Items, static same => same);

    private protected override Action? TakeWork()
    {
        Action? work = _work;
        _work = null;
        return work;
    }

    /// <summary>What a grid without rows says to somebody who wants to take one.</summary>
    private protected string NoData => _whenEmpty ?? Said("There is nothing to choose from");

    private protected override string? NothingToAsk() =>
        _own.Any || Data.Items.Length > 0 ? null : _whenEmpty ?? (LabelText.Length > 0 ? Said($"\"{LabelText}\" has no rows to choose from.") : Said("There is nothing to choose from."));
}
