using System.Text;

namespace Consolette;

// Marked rows, for example to copy them into a spreadsheet: Shift and the keys that move, Ctrl+A for all of them, or the mouse with its button down.
public abstract partial class GridPrompt<TSelf, T, TResult> : IMarking
{
    private bool _switched; // the button of the mouse is down, and that has changed the check mark of the row
    private string _note = string.Empty;

    /// <summary>
    /// The rows that the user has marked with Shift and the arrows, with Ctrl+A or with the mouse, for example for a key of the program. Empty when nothing
    /// is marked.
    /// </summary>
    public IReadOnlyList<T> MarkedItems => MarkedIn(Newest());

    private static T[] MarkedIn(View view) => view.ItemsOf(view.Marked);

    private protected override IMarking? Marking => _whole is null ? this : null; // nobody sees the marks while the details stand in their place

    bool IMarking.IsMarked => IsMarked;

    (string Key, string What)[] IMarking.MarkKeys => IsMarked ? MarkKeys : [];

    private bool IsMarked => _view is { Anchor: >= 0 };

    /// <summary>What can be done with marked rows.</summary>
    private protected virtual (string Key, string What)[] MarkKeys => [("Ctrl+C", "copy")];

    bool IMarking.MayAddRow => false;

    string IMarking.Note { get => _note; set => _note = value; }

    bool IMarking.IsPlace(int item) => item >= 0;

    bool IMarking.IsHeld => _view is { Held: >= 0 };

    void IMarking.LetGo() => LetGo();

    /// <summary>The button of the mouse goes up.</summary>
    private void LetGo()
    {
        if (_view is { Held: >= 0 }) Move(view => view with { Held = -1 });
        _switched = false;
    }

    bool IMarking.Unmark() => Unmark();

    bool IMarking.Copies() => Copies();

    private protected bool Unmark()
    {
        if (!IsMarked) return false;
        Move(view => view with { Anchor = -1, Far = -1 });
        return true;
    }

    /// <summary>Marks everything between these two places. The cursor goes to the second one.</summary>
    private void Mark(int from, int to)
    {
        Move(view => view.Mark(from, to));
        _inHead = false;
    }

    /// <summary>Shift and a key that moves. It marks also while the arrows to the sides and Home and End belong to the filter without it.</summary>
    private bool MarksRows(ConsoleKeyInfo key)
    {
        if ((key.Modifiers & ConsoleModifiers.Shift) == 0) return false;
        View view = Seen;
        int page = Math.Max(1, _page - 1);
        int? to = key.Key switch
        {
            ConsoleKey.UpArrow => view.Place - 1,
            ConsoleKey.DownArrow => _inHead ? view.Place : view.Place + 1, // the first row is below the heads of the columns
            ConsoleKey.PageUp => view.Place - page,
            ConsoleKey.PageDown => view.Place + page,
            ConsoleKey.Home => 0,
            ConsoleKey.End => view.Last,
            _ => null,
        };
        if (to is not { } place) return false;
        if (view.Current >= 0) Mark(view.Anchor < 0 ? view.Place : view.Anchor, place);
        return true;
    }

    /// <summary>
    /// Ctrl+A goes to the start of the filter, as in every text. Where that changes nothing it marks all rows. The cursor stays, so the table does not
    /// jump to its end.
    /// </summary>
    private bool MarksAll(ConsoleKeyInfo key)
    {
        if (key is not { Key: ConsoleKey.A, Modifiers: ConsoleModifiers.Control } || (InText && _editor.Cursor > 0) || Current < 0) return false;
        Move(view => view with { Anchor = 0, Far = view.Last });
        _inHead = false;
        return true;
    }

    /// <summary>
    /// The pointer goes to a row with the button down, or above or below all that are seen, and then the table scrolls. A click whose pointer moves a little
    /// inside of its row stays a click.
    /// </summary>
    private protected override bool Dragged(MarkDrag drag)
    {
        View view = Seen;
        if (view.Held < 0 || PlaceOf(drag.Item) is not (>= 0 and var place)) return false;
        int to = Math.Clamp(place + (drag.Rows != 0 ? drag.Rows : drag.Edge), 0, view.Last);
        if (view.Anchor < 0 ? to == view.Held : to == view.Far) return false;
        if (_switched) Space(); // it was no click, so the check mark is as before
        _switched = false;
        Mark(view.Held, to);
        return true;
    }

    /// <summary>The cells of a row have tabs between them, so they come into the right columns of a spreadsheet, also the columns that have no room here.</summary>
    private bool Copies()
    {
        View view = Seen;
        ReadOnlySpan<int> rows = view.Marked;
        if (rows.Length == 0) return false;
        var text = new StringBuilder();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) text.Append('\n');
            for (int c = 0; c < view.Rows.Columns.Count; c++)
            {
                if (c > 0) text.Append('\t');
                text.Append(GridRows<T>.TextOf(view.Rows.Columns[c], view.Rows.Items[rows[i]]).ReplaceLineEndings(" ").Replace('\t', ' '));
            }
        }

        string copy = text.ToString();
        if (UI.Person() is { } person) person.Copied = copy; // for Ctrl+V in a text of this program
        _note = UI.Copy(copy) ? Said($"{rows.Length:N0} rows copied") : Said("Ctrl+V has the text, the clipboard does not");
        return Unmark();
    }
}
