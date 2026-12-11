using System.Diagnostics.CodeAnalysis;

namespace Consolette;

/// <summary>
/// A list with a visible search field, for many items: <c>new SearchBox&lt;City&gt;("City").Items(cities, x => x.Name).Ask()</c>.
/// Letters may be left out, and the best match is at the top. The short way is <c>UI.Search("City", cities, x => x.Name)</c>.
/// </summary>
public sealed class SearchBox<T> : ListPrompt<SearchBox<T>, T, T>
{
    private Func<string, IEnumerable<T>>? _source;
    private Action<IReadOnlyList<T>>? _onFilter;
    private string _hint = "type to search";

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
    public SearchBox<T> Placeholder(string text)
    {
        _hint = text ?? string.Empty;
        return this;
    }

    /// <summary>Searches in another text than the one that is shown: <c>.SearchBy(x => x.Name + " " + x.Country)</c>.</summary>
    public SearchBox<T> SearchBy(Func<T, string> text)
    {
        SearchText = text ?? throw new ArgumentNullException(nameof(text));
        return this;
    }

    /// <summary>Gets the items for every search text from the program, for example from a database.</summary>
    public SearchBox<T> Source(Func<string, IEnumerable<T>> items)
    {
        _source = items ?? throw new ArgumentNullException(nameof(items));
        return Items(items(string.Empty));
    }

    /// <summary>Calls the program with the new list after every change of the search text.</summary>
    public SearchBox<T> OnFilter(Action<IReadOnlyList<T>> changed)
    {
        _onFilter = changed;
        return this;
    }

    private protected override bool ShowsField => true;

    private protected override string FieldHint => _hint;

    private protected override (string, string)[] KeyNames => [("Enter", "choose"), ("Esc", "cancel")];

    private protected override IEnumerable<T>? Load(string text) => _source?.Invoke(text);

    private protected override void Filtered() => _onFilter?.Invoke(FilteredItems);

    private protected override void DefaultChanged(T value) =>
        GoTo(All.FirstOrDefault(node => !node.IsGroup && EqualityComparer<T>.Default.Equals(node.Value, value)));

    private protected override void Take(Node node) => AnswersNow = true;

    private protected override bool TryRead([MaybeNullWhen(false)] out T answer, out string problem) => Select<T>.One(this, out answer, out problem);

    private protected override Row Describe(T answer, UiTheme theme) => RowKit.Of(RowKit.Clean(NameOf(answer)), theme.AccentStyle.WithBold(false));

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return null;
        string? problem = Find(line, out Node? node);
        GoTo(node);
        return problem;
    }
}
