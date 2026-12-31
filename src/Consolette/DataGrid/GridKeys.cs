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
        if (TakenByWhole(key)) return true; // the last line names its keys
        if ((!_own.Any && _menu is null) || _help) return false;
        _own.Check(TypingFilters);
        View view = Seen;
        int row = RowFor(view);
        if (_own.For(key, (TSelf)this, row >= 0, row < 0 ? default : view.Rows.Items[row], _whole is null && _filtering) is { } run)
        {
            Work(run);
            return true;
        }

        return _menu is not null && row >= 0 && KeyText.IsMenu(key) && _menu.Open();
    }

    /// <summary>Does this as soon as the key or the click is used. The user waits for it, so the next key means the rows as they are then.</summary>
    private void Work(Action run) => _work = () =>
    {
        bool reads = Seen.Read >= 0;
        run();
        ReadAgain();
        TakeOver();
        if (reads && Seen.Read < 0) LeaveWhole(); // the user has taken out the row that was read
    };

    private protected override Action? TakeWork()
    {
        Action? work = _work;
        _work = null;
        return work;
    }

    /// <summary>What a grid without rows says to somebody who wants to take one.</summary>
    private protected string NoData => _whenEmpty ?? Said("There is nothing to choose from");

    private protected override string? NothingToAsk() =>
        TakeOver().Rows.Items.Length > 0 || _own.Any ? null : _whenEmpty ?? (LabelText.Length > 0 ? Said($"\"{LabelText}\" has no rows to choose from.") : Said("There is nothing to choose from."));
}
