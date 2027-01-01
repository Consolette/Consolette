namespace Consolette;

/// <summary>
/// Asks for an order: <c>new Arrange&lt;Goal&gt;("Most important first").Items(goals, g => g.Name).Ask()</c>. Space takes an item, the arrows move it,
/// Space puts it down, and Enter answers with all items in their new order. Ctrl or Alt with an arrow moves the current item at once.
/// The short way is <c>UI.Arrange("Most important first", goals, g => g.Name)</c>.
/// </summary>
public sealed partial class Arrange<T> : ListPrompt<Arrange<T>, T, IReadOnlyList<T>>
{
    private Node? _held;
    private List<Node> _before = []; // the order when the item was taken
    private List<Node>? _first;      // the order of the program
    private bool _placed;
    private SelectStyle? _look, _resting, _moving;

    /// <summary>Creates the question.</summary>
    public Arrange(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a list that reads from <paramref name="reader"/>.</summary>
    public Arrange(IInputReader reader) : this(null, reader)
    {
    }

    /// <summary>All items in the order they have now.</summary>
    public IReadOnlyList<T> Order => [.. Places().Select(node => node.Value)];

    private List<Node> Places()
    {
        if (All.Any(node => node.IsGroup || node.Depth > 0)) throw new InvalidOperationException("A list to arrange has no groups and no items below other items.");
        Place();
        return [.. All];
    }

    /// <summary>The items get the places of the default when somebody looks, because the settings can come in any order.</summary>
    private void Place()
    {
        if (_placed) return;
        _placed = true;
        if (!HasDefault) return;
        List<Node> rest = Places(), order = [];
        foreach (T item in DefaultValue)
        {
            int at = rest.FindIndex(node => EqualityComparer<T>.Default.Equals(node.Value, item));
            if (at < 0) continue;
            order.Add(rest[at]);
            rest.RemoveAt(at);
        }

        Reorder([.. order, .. rest]);
        GoTo(All.FirstOrDefault(node => node.IsOpen));
        _first = null;
    }

    // ------------------------------------------------------------------ the picture

    /// <summary>The place stands before every item, and the item that moves has its own sign and background.</summary>
    private protected override SelectStyle ListLook
    {
        get
        {
            SelectStyle look = base.ListLook;
            if (!ReferenceEquals(look, _look))
            {
                (_look, _resting) = (look, look with { Numbers = true, Radio = null, Inline = false });
                _moving = _resting with { Soft = !look.Filled, Pointer = look.Ascii ? "* " : "↕ ", Tone = Tone.Warning };
            }

            return (_held is null ? _resting : _moving)!;
        }
    }

    private protected override (string Key, string What)[] KeyNames => _held is null
        ? [(IsFiltered ? "Tab" : "Space", "take"), ("Enter", "done"), ("Esc", "cancel")]
        : [("Space", "put down"), ("Enter", "done"), ("Esc", "back")];

    private protected override (string Key, string What)[] ChangesWith => IsFiltered ? [] : [("Space", _held is null ? "take" : "put down")];

    private protected override bool TakesText => _held is null;

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Places();
        return base.Inside(theme, active);
    }

    // ------------------------------------------------------------------ keys

    private protected override PasteUse Paste => _held is null ? base.Paste : PasteUse.Nothing;

    private protected override bool Use(ConsoleKeyInfo key)
    {
        Place();
        if (key.Key is ConsoleKey.UpArrow or ConsoleKey.DownArrow && (_held is not null || key.Modifiers != 0))
        {
            Shift(key.Key == ConsoleKey.UpArrow ? -1 : 1);
            return true;
        }

        if (IsChoice(key))
        {
            if (Current is { } node) Take(node);
            return true;
        }

        if (_held is null) return base.Use(key);
        int all = All.Count;
        switch (key.Key)
        {
            case ConsoleKey.Tab: return false; // the next field of a form
            case ConsoleKey.PageUp or ConsoleKey.Home: Shift(-all); break;
            case ConsoleKey.PageDown or ConsoleKey.End: Shift(all); break;
            // A digit is the new place: 3 and 1 make the third item the first one.
            case var _ when char.IsAsciiDigit(key.KeyChar) && key.KeyChar > '0' && key.KeyChar - '0' <= all: Shift(key.KeyChar - '1' - Places().IndexOf(_held)); break;
        }

        return true; // nothing is typed while an item moves
    }

    /// <summary>Two quick clicks take an item, and the next click puts it down there.</summary>
    private protected override bool Clicked(UiClick click)
    {
        Place();
        if (_held is { } held)
        {
            if (HitBy(click) is not { } place) return false;
            List<Node> places = Places();
            Shift(places.IndexOf(place) - places.IndexOf(held));
            Take(held);
            return true;
        }

        bool used = base.Clicked(click with { IsDouble = false });
        if (!click.IsDouble || HitBy(click) is not { } node) return used;
        Take(node);
        return true;
    }

    /// <summary>Takes the item, or puts it down. The whole list is visible while it moves.</summary>
    private protected override void Take(Node node)
    {
        if (_held is not null) _held = null;
        else if (node.IsOpen)
        {
            ShowAll();
            (_held, _before) = (node, Places());
        }

        Changed();
    }

    private void Shift(int by)
    {
        if ((_held ?? Current) is not { IsOpen: true } node) return;
        ShowAll();
        List<Node> places = Places();
        int from = places.IndexOf(node), to = Math.Clamp(from + by, 0, places.Count - 1);
        if (from == to) return;
        places.RemoveAt(from);
        places.Insert(to, node);
        Put(places);
    }

    private void Put(List<Node> places)
    {
        _first ??= Places();
        Reorder(places);
    }

    private protected override bool Escaped()
    {
        if (_held is null) return false;
        Put(_before);
        _held = null;
        return true;
    }

    // ------------------------------------------------------------------ the answer

    private protected override bool TryRead(out IReadOnlyList<T> answer, out string problem)
    {
        (answer, problem) = (Order, string.Empty);
        return true;
    }

    private protected override void DefaultChanged(IReadOnlyList<T> value) => _placed = false;

    private protected override Row Describe(IReadOnlyList<T> answer, UiTheme theme) => Answers.Names(answer.Select(NameOf), answer.Count, theme);

    /// <summary>In a pipe: names or numbers with commas between them. What is not named follows in its old order.</summary>
    private protected override string? ReadLine(string line)
    {
        List<Node> rest = Places(), order = [];
        foreach (string name in NamesIn(line))
        {
            if (Find(name, out Node? node) is { } problem) return problem;
            if (rest.Remove(node!)) order.Add(node!);
        }

        if (order.Count > 0) Put([.. order, .. rest]);
        return null;
    }

    private protected override void Clear()
    {
        base.Clear();
        _held = null;
        if (_first is { } first) Reorder(first);
        _first = null;
    }
}
