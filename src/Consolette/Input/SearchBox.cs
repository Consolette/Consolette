using System.Diagnostics.CodeAnalysis;

namespace Consolette;

/// <summary>
/// A list with a visible search field, for many items: <c>new SearchBox&lt;City&gt;("City").Items(cities, x => x.Name).Ask()</c>.
/// Letters may be left out, and the best match is at the top. The short way is <c>UI.Search("City", cities, x => x.Name)</c>.
/// </summary>
public sealed class SearchBox<T> : ListPrompt<SearchBox<T>, T, T>
{
    private Func<string, IEnumerable<T>>? _source;
    private SlowItems<T>? _slow;
    private bool _answersLater;
    private Action<IReadOnlyList<T>>? _onFilter;
    private string? _hint;

    /// <summary>Creates the question.</summary>
    public SearchBox(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a search that reads from <paramref name="reader"/>.</summary>
    public SearchBox(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>The item the user is on.</summary>
    public T? SelectedItem => Current is { IsGroup: false } node ? node.Value : default;

    /// <summary>Shows a quiet example as long as nothing is typed.</summary>
    public SearchBox<T> Placeholder(StyledLine text)
    {
        _hint = text.Plain();
        return this;
    }

    /// <summary>Gets the items for every search text from the program, for example from a database. All of them are shown, in their order.</summary>
    public SearchBox<T> Source(Func<string, IEnumerable<T>> items)
    {
        _source = items ?? throw new ArgumentNullException(nameof(items));
        return Items(items(string.Empty));
    }

    /// <summary>
    /// Gets the items for every search text from a server while the user goes on typing:
    /// <c>.Source(async (text, stop) => await api.Find(text, stop))</c>. It is asked when nobody types for a moment, and an older request
    /// is stopped. An error is shown in the list, and Enter tries again.
    /// </summary>
    public SearchBox<T> Source<TItems>(Func<string, CancellationToken, Task<TItems>> items) where TItems : IEnumerable<T>
    {
        ArgumentNullException.ThrowIfNull(items);
        _slow = new SlowItems<T>(async (text, stop) => await items(text, stop).ConfigureAwait(false));
        _slow.Want(string.Empty);
        return Items();
    }

    /// <summary>Gets the items for every search text from a server while the user goes on typing: <c>.Source(text => api.Find(text))</c>.</summary>
    public SearchBox<T> Source<TItems>(Func<string, Task<TItems>> items) where TItems : IEnumerable<T>
    {
        ArgumentNullException.ThrowIfNull(items);
        return Source((text, _) => items(text));
    }

    /// <summary>Calls the program with the new list after every change of the search text.</summary>
    public SearchBox<T> OnFilter(Action<IReadOnlyList<T>> changed)
    {
        _onFilter = changed;
        return this;
    }

    private protected override bool ShowsField => true;

    private protected override string FieldHint => _hint ?? Said("type to search");

    private protected override (string, string)[] KeyNames => [("Enter", "choose"), ("Esc", "cancel")];

    private protected override bool FiltersItself => _source is null && _slow is null;

    private protected override IEnumerable<T>? Load(string text)
    {
        if (_slow is null) return _source?.Invoke(text);
        _slow.Want(text); // the old rows stay until the new ones are here
        return null;
    }

    private protected override void Filtered() => _onFilter?.Invoke(FilteredItems);

    private protected override void DefaultChanged(T value) => GoTo(value);

    private protected override Node? AtStart(List<Node> items) => HasDefault ? ItemWith(DefaultValue, items) : null;

    // ------------------------------------------------------------------ items from a server

    private protected override bool Proceed(bool now)
    {
        if (_slow is null) return false;
        if (_slow.Text != FilterText) _slow.Want(FilterText); // a list that starts with a text
        if (_slow.Take(now) is { } items)
        {
            Fill(items, keepFilter: true);
            Filtered();
            if (_answersLater && _slow.Problem.Length == 0) base.Enter();
            _answersLater = false;
        }

        return _slow.IsWorking;
    }

    private protected override void StopWork() => _slow?.Stop();

    /// <summary>Enter before the items are here takes the first one of them, and not one of the old ones.</summary>
    private protected override void Enter()
    {
        if (_slow is { Problem.Length: > 0 }) _slow.Want(FilterText);
        else if (_slow is { IsWorking: true }) _answersLater = true;
        else base.Enter();
    }

    private protected override (string Key, string What)[] ChangesWith => [("↑↓", "choose")];

    private protected override bool Use(ConsoleKeyInfo key)
    {
        _answersLater = false;
        return base.Use(key);
    }

    private protected override bool IsLoading => _slow is { IsWorking: true };

    private protected override string LoadProblem => _slow?.Problem ?? string.Empty;

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        // On somebody's own screen every picture looks if there are new items. A list that is only read waits for them.
        bool works = (!IsAsked || UI.Plain) && Proceed(now: true);
        while (works && UI.Plain)
        {
            Thread.Sleep(5);
            works = Proceed(now: true);
        }

        return base.Inside(theme, active);
    }

    private protected override void Take(Node node) => AnswersNow = true;

    private protected override bool TryRead([MaybeNullWhen(false)] out T answer, out string problem)
    {
        if (!IsLoading && LoadProblem.Length == 0) return Select<T>.One(this, out answer, out problem);
        (answer, problem) = (default, IsLoading ? Said("The items are not here yet") : LoadProblem);
        return false;
    }

    private protected override Row Describe(T answer, UiTheme theme) => RowKit.Of(RowKit.Clean(NameOf(answer)), theme.AccentStyle.Bold(false));

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return null;
        if (!FiltersItself)
        {
            // The program knows best what fits. One item is the answer, of several the name decides.
            string problem = string.Empty;
            if ((_slow is null ? _source!(line.Trim()) : _slow.Load(line.Trim(), out problem)) is not { } found) return Said($"The items could not be loaded: {problem}");
            Fill(found);
            if (FilteredItems.Count == 1) return null;
        }

        string? wrong = Find(line, out Node? node);
        GoTo(node);
        return wrong;
    }
}
