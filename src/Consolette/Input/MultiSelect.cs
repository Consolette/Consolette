using System.Globalization;

namespace Consolette;

/// <summary>
/// Asks for some items of a list: <c>new MultiSelect&lt;string&gt;("Toppings").Items("ham", "corn").Max(3).Ask()</c>.
/// Space chooses an item, and on the name of a group it chooses all items of the group.
/// The short way is <c>UI.SelectMany("Toppings", toppings)</c>.
/// </summary>
public sealed class MultiSelect<T> : ListPrompt<MultiSelect<T>, T, IReadOnlyList<T>>
{
    private int _min, _max = int.MaxValue;
    private Func<T, bool>? _chosenAtStart;
    private bool _started;
    private string _warning = string.Empty;

    /// <summary>Creates the question.</summary>
    public MultiSelect(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a list that reads from <paramref name="reader"/>.</summary>
    public MultiSelect(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>The user has to choose at least so many items.</summary>
    public MultiSelect<T> Min(int items)
    {
        _min = Math.Max(0, items);
        return this;
    }

    /// <summary>The user can choose at most so many items.</summary>
    public MultiSelect<T> Max(int items)
    {
        _max = Math.Max(1, items);
        return this;
    }

    /// <summary>
    /// Starts with these items chosen. One that is closed with <see cref="ListPrompt{TSelf, T, TResult}.Disable"/> too is always chosen, and nobody can
    /// switch it off.
    /// </summary>
    public MultiSelect<T> Preselect(params IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        List<T> chosen = [.. items];
        return Preselect(chosen.Contains);
    }

    /// <summary>Starts with the items chosen for which the function returns true.</summary>
    public MultiSelect<T> Preselect(Func<T, bool> isChosen)
    {
        _chosenAtStart = isChosen ?? throw new ArgumentNullException(nameof(isChosen));
        _started = false;
        return this;
    }

    /// <summary>The chosen items in the order of the list.</summary>
    public IReadOnlyList<T> SelectedItems => [.. Chosen().Select(node => node.Value)];

    /// <summary>The place of the cursor among all visible items, or -1 when it stands on the name of a group.</summary>
    public int CursorIndex => SelectedIndex;

    private IEnumerable<Node> Chosen()
    {
        Prepare();
        return All.Where(node => !node.IsGroup && node.IsChosen);
    }

    /// <summary>Chooses the first items only when all items are known.</summary>
    private void Prepare()
    {
        if (_started) return;
        _started = true;
        if (_chosenAtStart is null) return;
        ReadAll(); // a chosen item may be in a closed branch
        foreach (Node node in All) node.IsChosen = node.HasValue && !node.IsGroup && _chosenAtStart(node.Value);
    }

    private protected override bool IsMulti => true;

    private protected override (string, string)[] KeyNames => [(IsFiltered ? "Tab" : "Space", "choose"), ("Enter", Current is { IsNew: true } ? "add" : "done"), ("Esc", "cancel"), ("Ctrl+A", "all")];

    private protected override (string Key, string What)[] ChangesWith => IsFiltered ? [] : [("Space", "choose")];

    private protected override string Count
    {
        get
        {
            int items = All.Count(node => !node.IsGroup), chosen = Chosen().Count();
            string text = Said($"{chosen} of {items} chosen");
            return _warning.Length > 0 ? $"{text}, {_warning}" : text;
        }
    }

    private protected override string Warning => _warning;

    private protected override void DefaultChanged(IReadOnlyList<T> value) => Preselect(value);

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Prepare();
        return base.Inside(theme, active);
    }

    private protected override bool Use(ConsoleKeyInfo key)
    {
        Prepare();
        _warning = string.Empty;
        if (key.Key is ConsoleKey.Enter || IsChoice(key))
        {
            if (Current is { } node) Take(node);
            return true;
        }

        if (key.Key == ConsoleKey.A && (key.Modifiers & ConsoleModifiers.Control) != 0)
        {
            // Only what is visible: filter first, then take all of it.
            Set([.. (IsFiltered ? Visible : All).Where(node => node.IsOpen)]);
            return true;
        }

        return base.Use(key);
    }

    private protected override bool Clicked(UiClick click)
    {
        _warning = string.Empty;
        return base.Clicked(click);
    }

    private protected override void Take(Node node)
    {
        if (node.IsNew)
        {
            if (Chosen().Count() >= _max) _warning = AtMost;
            else Keep(node).IsChosen = true;
            return;
        }

        ReadBelow(node);
        Set([.. Below(node).Prepend(node).Where(one => one.IsOpen)]);
    }

    private string AtMost => Said($"at most {_max}");

    /// <summary>Chooses all of them, or none when all are chosen already.</summary>
    private void Set(List<Node> nodes)
    {
        bool on = !nodes.TrueForAll(node => node.IsChosen);
        int left = _max - Chosen().Count();
        foreach (Node node in nodes)
        {
            if (on && !node.IsChosen && left-- <= 0)
            {
                _warning = AtMost;
                return;
            }

            node.IsChosen = on;
        }
    }

    private protected override bool TryRead(out IReadOnlyList<T> answer, out string problem)
    {
        answer = SelectedItems;
        problem = answer.Count >= _min ? string.Empty
            : _min == 1 ? Said("Please choose at least one")
            : Said($"Please choose at least {_min}");
        return problem.Length == 0;
    }

    private protected override Row Describe(IReadOnlyList<T> answer, UiTheme theme) => Answers.Names(answer.Select(NameOf), answer.Count, theme);

    /// <summary>In a pipe the names stand in one line with commas between them.</summary>
    private protected override string? ReadLine(string line)
    {
        Prepare();
        if (line.Trim().Length == 0) return null;
        foreach (Node node in All) node.IsChosen &= !node.IsOpen; // what is closed stays as it is
        foreach (string name in NamesIn(line))
        {
            if (Find(name, out Node? node) is { } problem && node is not { IsChosen: true }) return problem;
            node!.IsChosen = true;
        }

        int count = Chosen().Count();
        return count > _max ? Said($"At most {_max} can be chosen, not {count}.") : null;
    }

    private protected override void Clear()
    {
        base.Clear();
        foreach (Node node in All) node.IsChosen = false;
        _started = false;
    }
}
