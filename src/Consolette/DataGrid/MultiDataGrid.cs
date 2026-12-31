using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Consolette;

/// <summary>
/// A table on the whole window in which the user chooses rows with Space: <c>new MultiDataGrid&lt;Server&gt;(servers).Min(1).Ask()</c>.
/// Everything else is the same as in a <see cref="DataGrid{T}"/>. The short way is <c>UI.PickMany(servers)</c>.
/// </summary>
public sealed class MultiDataGrid<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T> : GridPrompt<MultiDataGrid<T>, T, IReadOnlyList<T>>
{
    private Func<T, bool>? _chosenAtStart;
    private int _min, _max = int.MaxValue;
    private string _warning = string.Empty;

    /// <summary>A grid with one row for every item. Without <c>.Column(...)</c> it has a column for every public property.</summary>
    public MultiDataGrid(IEnumerable<T> items, IInputReader? reader = null) : base(items, null, reader)
    {
    }

    /// <summary>A grid with a question or a title above it: <c>new MultiDataGrid&lt;Server&gt;("Servers", servers)</c>.</summary>
    public MultiDataGrid(StyledLine label, IEnumerable<T> items, IInputReader? reader = null) : base(items, label, reader)
    {
    }

    /// <summary>The user has to choose at least so many rows.</summary>
    public MultiDataGrid<T> Min(int rows)
    {
        _min = Math.Max(0, rows);
        return this;
    }

    /// <summary>The user can choose at most so many rows.</summary>
    public MultiDataGrid<T> Max(int rows)
    {
        _max = Math.Max(1, rows);
        return this;
    }

    /// <summary>Starts with these rows chosen.</summary>
    public MultiDataGrid<T> Preselect(params IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        ValueTuple<T>[] rows = [.. items.Select(item => new ValueTuple<T>(item))];
        HashSet<ValueTuple<T>>? chosen = null; // made at the first question, because Id can come after this
        return Preselect(item => (chosen ??= new(rows, Ids)).Contains(new(item)));
    }

    /// <summary>Starts with the rows chosen for which the function returns true.</summary>
    public MultiDataGrid<T> Preselect(Func<T, bool> isChosen)
    {
        _chosenAtStart = isChosen ?? throw new ArgumentNullException(nameof(isChosen));
        ChooseAgain();
        return this;
    }

    /// <summary>The chosen rows in the order of the data.</summary>
    public IReadOnlyList<T> SelectedItems => ChosenIn(Newest());

    private static T[] ChosenIn(View view) => view.ItemsOf([.. view.Chosen!.Order()]);

    private protected override HashSet<int> ChosenAtStart(Grown<T> items) => _chosenAtStart is not { } isChosen ? []
        : [.. Enumerable.Range(0, items.Length).Where(row => isChosen(items[row]))];

    private protected override void DefaultChanged(IReadOnlyList<T> value) => Preselect(value);

    private protected override (string Key, string What)[] MainKeys => [(IsTypingText ? "Tab" : "Space", "choose"), ("Enter", "done"), ("Esc", "cancel")];

    private protected override (string Key, string What)[] MoreKeys => [("Ctrl+A", "choose all visible rows")];

    private protected override (string Key, string What)[] MarkKeys => [(IsTypingText ? "Tab" : "Space", "choose"), .. base.MarkKeys];

    private protected override string CountIn(View view)
    {
        string text = Said($"{view.Chosen!.Count:N0} chosen");
        return _warning.Length > 0 ? $"{text}, {_warning}" : text;
    }

    private protected override bool Use(ConsoleKeyInfo key)
    {
        _warning = string.Empty;
        return base.Use(key);
    }

    private protected override bool Clicked(UiClick click)
    {
        _warning = string.Empty;
        return base.Clicked(click);
    }

    private protected override bool Chord(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.A && key.Modifiers == ConsoleModifiers.Control)
        {
            Set(view => view.Rows.Visible.Span.ToArray()); // only what is visible: filter first, then take all of it
            return true;
        }

        // Tab always chooses. Space does too, as long as it cannot belong to the typed text.
        if ((key.Key != ConsoleKey.Tab || key.Modifiers != 0 || InForm) && !(key.KeyChar == ' ' && IsTypingText && !TakesBlank())) return base.Chord(key);
        Space();
        return true;
    }

    /// <summary>Marked rows are all chosen at once.</summary>
    private protected override void Space()
    {
        Set(view => view.Anchor >= 0 ? view.Marked.ToArray() : view.Current >= 0 ? [view.Current] : []);
        Unmark();
    }

    /// <summary>Chooses all of them, or none when all are chosen already.</summary>
    private void Set(Func<View, int[]> which) => Move(view =>
    {
        int[] rows = which(view);
        HashSet<int> chosen = [.. view.Chosen!];
        if (Array.TrueForAll(rows, chosen.Contains)) chosen.ExceptWith(rows);
        else
        {
            foreach (int row in rows)
            {
                if (chosen.Count < _max || chosen.Contains(row)) chosen.Add(row);
                else
                {
                    _warning = Said($"at most {_max}");
                    break;
                }
            }
        }

        return view with { Chosen = chosen };
    });

    private protected override bool TryRead(out IReadOnlyList<T> answer, out string problem)
    {
        answer = ChosenIn(Seen);
        problem = answer.Count >= _min ? string.Empty
            : _min == 1 ? Said("Please choose at least one")
            : Said($"Please choose at least {_min}");
        return problem.Length == 0;
    }

    private protected override Row Describe(IReadOnlyList<T> answer, UiTheme theme) => Answers.Names(answer.Select(NameOf), answer.Count, theme);

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0) return null;
        var chosen = new HashSet<int>();
        foreach (string name in NamesInLine.Split(line, Data.Items.Segment.Select(NameOf)))
        {
            if (Find(name, out int row) is { } problem) return problem;
            chosen.Add(row);
        }

        Move(view => view with { Chosen = chosen });
        return chosen.Count > _max ? Said($"At most {_max} can be chosen, not {chosen.Count}.") : null;
    }
}
