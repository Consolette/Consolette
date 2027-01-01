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

    private protected override (string Key, string What)[] ChangesWith => [("↑↓", "choose")];

    private protected override void DefaultChanged(T value) => GoTo(value);

    private protected override Node? AtStart(List<Node> items) => HasDefault ? ItemWith(DefaultValue, items) : null;

    /// <summary>Puts the cursor on this item.</summary>
    internal Select<T> StartAt(T value)
    {
        GoTo(value);
        return this;
    }

    private protected override void Take(Node node) => AnswersNow = true;

    private protected override bool TryRead([MaybeNullWhen(false)] out T answer, out string problem) => One(this, out answer, out problem);

    private protected override Row Describe(T answer, UiTheme theme) => RowKit.Of(RowKit.Clean(NameOf(answer)), theme.AccentStyle.Bold(false));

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
        if (HasDefault) GoTo(DefaultValue);
    }

    internal static bool One<TSelf>(ListPrompt<TSelf, T, T> list, [MaybeNullWhen(false)] out T answer, out string problem) where TSelf : ListPrompt<TSelf, T, T>
    {
        bool found = list.TryCurrent(out answer);
        problem = found ? string.Empty : list.WhyNothing();
        return found;
    }
}
