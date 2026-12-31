using System.Text;

namespace Consolette;

// Marked rows, for example to copy them into a spreadsheet: Shift and the keys that move, Ctrl+A for all of them, or the mouse with its button down.
public abstract partial class GridPrompt<TSelf, T, TResult> : IMarking
{
    private int _anchor = -1, _far = -1; // both ends of the marked rows, as places among the visible ones
    private int _held = -1; // the place where the button of the mouse went down
    private bool _switched; // that press has changed the check mark of the row
    private string _note = string.Empty;

    /// <summary>
    /// The rows that the user has marked with Shift and the arrows, with Ctrl+A or with the mouse, for example for a key of the program. Empty when nothing
    /// is marked.
    /// </summary>
    public IReadOnlyList<T> MarkedItems => Array.ConvertAll(MarkedRows, row => Data.Items[row]);

    private protected int[] MarkedRows => _anchor < 0 ? [] : Data.Visible[Math.Min(_anchor, _far)..(Math.Max(_anchor, _far) + 1)];

    private protected override IMarking? Marking => this;

    bool IMarking.IsMarked => _anchor >= 0;

    (string Key, string What)[] IMarking.MarkKeys => _anchor < 0 ? [] : MarkKeys;

    /// <summary>What can be done with marked rows.</summary>
    private protected virtual (string Key, string What)[] MarkKeys => [("Ctrl+C", "copy")];

    bool IMarking.MayAddRow => false;

    string IMarking.Note { get => _note; set => _note = value; }

    bool IMarking.IsPlace(int item) => item >= 0;

    bool IMarking.IsHeld => _held >= 0;

    void IMarking.LetGo() => (_held, _switched) = (-1, false);

    bool IMarking.Unmark() => Unmark();

    bool IMarking.Copies() => Copies();

    private protected bool Unmark()
    {
        bool was = _anchor >= 0;
        _anchor = _far = -1;
        return was;
    }

    /// <summary>Marks everything between these two places. The cursor goes to the second one.</summary>
    private void Mark(int from, int to)
    {
        int last = Data.Visible.Length - 1;
        Go(to);
        (_anchor, _far) = (Math.Clamp(from, 0, last), _place);
    }

    /// <summary>Shift and a key that moves. It marks also while the arrows to the sides and Home and End belong to the filter without it.</summary>
    private bool MarksRows(ConsoleKeyInfo key)
    {
        int page = Math.Max(1, _page - 1);
        int? to = (key.Modifiers & ConsoleModifiers.Shift) == 0 ? null : key.Key switch
        {
            ConsoleKey.UpArrow => _place - 1,
            ConsoleKey.DownArrow => _inHead ? _place : _place + 1, // the first row is below the heads of the columns
            ConsoleKey.PageUp => _place - page,
            ConsoleKey.PageDown => _place + page,
            ConsoleKey.Home => 0,
            ConsoleKey.End => Data.Visible.Length - 1,
            _ => null,
        };
        if (to is not { } place) return false;
        if (Data.Visible.Length > 0) Mark(_anchor < 0 ? _place : _anchor, place);
        return true;
    }

    /// <summary>
    /// Ctrl+A goes to the start of the filter, as in every text. Where that changes nothing it marks all rows. The cursor stays, so the table does not
    /// jump to its end.
    /// </summary>
    private bool MarksAll(ConsoleKeyInfo key)
    {
        if (key is not { Key: ConsoleKey.A, Modifiers: ConsoleModifiers.Control } || (InText && _editor.Cursor > 0) || Data.Visible.Length == 0) return false;
        (_anchor, _far, _inHead) = (0, Data.Visible.Length - 1, false);
        return true;
    }

    /// <summary>
    /// The pointer goes to a row with the button down, or above or below all that are seen, and then the table scrolls. A click whose pointer moves a little
    /// inside of its row stays a click.
    /// </summary>
    private protected override bool Dragged(MarkDrag drag)
    {
        if (_held < 0 || !ReferenceEquals(Data.Items, _clickable) || Data.PlaceOf(drag.Item) is not (>= 0 and var place)) return false;
        int to = Math.Clamp(place + (drag.Rows != 0 ? drag.Rows : drag.Edge), 0, Data.Visible.Length - 1);
        if (_anchor < 0 ? to == _held : to == _far) return false;
        if (_switched) Space(); // it was no click, so the check mark is as before
        _switched = false;
        Mark(_held, to);
        return true;
    }

    /// <summary>The cells of a row have tabs between them, so they come into the right columns of a spreadsheet, also the columns that have no room here.</summary>
    private bool Copies()
    {
        int[] rows = MarkedRows;
        if (rows.Length == 0) return false;
        var text = new StringBuilder();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) text.Append('\n');
            for (int c = 0; c < Data.Columns.Count; c++)
            {
                if (c > 0) text.Append('\t');
                text.Append(GridRows<T>.TextOf(Data.Columns[c], Data.Items[rows[i]]).ReplaceLineEndings(" ").Replace('\t', ' '));
            }
        }

        string copy = text.ToString();
        if (UI.Person() is { } person) person.Copied = copy; // for Ctrl+V in a text of this program
        _note = UI.Copy(copy) ? Said($"{rows.Length:N0} rows copied") : Said("Ctrl+V has the text, the clipboard does not");
        return Unmark();
    }

    /// <summary>
    /// Marks these rows after the data has changed, when all of them are there and still stand together. With another one among them somebody would copy or
    /// remove a row that was never marked.
    /// </summary>
    private void MarkAgain(int[] rows, bool isUp)
    {
        if (rows.Length == 0) return;
        var places = new int[Data.Items.Length]; // to look for every row among all others would take too long
        Array.Fill(places, -1);
        for (int i = 0; i < Data.Visible.Length; i++) places[Data.Visible[i]] = i;
        int first = int.MaxValue, last = -1;
        foreach (int row in rows)
        {
            if (row < 0 || places[row] < 0) return;
            (first, last) = (Math.Min(first, places[row]), Math.Max(last, places[row]));
        }

        if (last - first + 1 == rows.Length) (_anchor, _far) = isUp ? (last, first) : (first, last);
    }
}
