using System.Diagnostics.CodeAnalysis;

namespace Consolette;

/// <summary>
/// Asks for one item of a list: <c>new Select&lt;Server&gt;("Server").Items(servers, x => x.Name).Ask()</c>.
/// The short way is <c>UI.Select("Server", servers, x => x.Name)</c>.
/// </summary>
public sealed class Select<T> : ListPrompt<Select<T>, T, T>
{
    /// <summary>Creates the question.</summary>
    public Select(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a list that reads from <paramref name="reader"/>.</summary>
    public Select(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>The item the user is on.</summary>
    public T? SelectedItem => Current is { IsGroup: false } node ? node.Value : default;

    private protected override (string, string)[] KeyNames => [("Enter", "choose"), ("Esc", "cancel")];

    private protected override void DefaultChanged(T value) => Start(value);

    private void Start(T value) => GoTo(All.FirstOrDefault(node => !node.IsGroup && EqualityComparer<T>.Default.Equals(node.Value, value)));

    private protected override void Take(Node node) => AnswersNow = true;

    private protected override bool TryRead([MaybeNullWhen(false)] out T answer, out string problem) => One(this, out answer, out problem);

    private protected override Row Describe(T answer, UiTheme theme) => RowKit.Of(RowKit.Clean(NameOf(answer)), theme.AccentStyle.WithBold(false));

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return null;
        string? problem = Find(line, out Node? node);
        GoTo(node);
        return problem;
    }

    private protected override void Clear()
    {
        base.Clear();
        if (HasDefault) Start(DefaultValue);
    }

    internal static bool One<TSelf>(ListPrompt<TSelf, T, T> list, [MaybeNullWhen(false)] out T answer, out string problem) where TSelf : ListPrompt<TSelf, T, T>
    {
        bool found = list.TryCurrent(out answer);
        problem = found ? string.Empty : list.FilteredItems.Count == 0 ? "Press Backspace to see more items" : "There is nothing that can be chosen";
        return found;
    }
}
