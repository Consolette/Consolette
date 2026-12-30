namespace Consolette;

// A part of the text is marked: Shift and a key for the cursor do it, and what is typed or pasted then takes the place of it.
internal sealed partial class LineEditor
{
    private int _anchor = -1; // where the marking began. The cursor is the other end
    private string _cut = string.Empty; // for a secret text, and when nobody sits at a terminal

    /// <summary>The user can mark a part of the text. A filter and a field with a form of its own are too small for that.</summary>
    public bool CanMark { get; set; }

    /// <summary>True when at least one character is marked.</summary>
    public bool IsMarked => _anchor >= 0 && _anchor != _cursor;

    /// <summary>The marked part, or the place of the cursor when nothing is marked.</summary>
    public (int From, int To) Marked => IsMarked ? (Math.Min(_anchor, _cursor), Math.Max(_anchor, _cursor)) : (_cursor, _cursor);

    /// <summary>The keys for the marked text. A secret one has none.</summary>
    public (string Key, string What)[] MarkKeys => IsMarked && !IsSecret ? [("Ctrl+C", "copy"), ("Ctrl+X", "cut")] : [];

    /// <summary>What the user should know about the last key, for example that a text was not copied.</summary>
    public string Note { get; set; } = string.Empty;

    /// <summary>Takes the mark away. The text and the cursor stay. False when nothing was marked.</summary>
    public bool Unmark()
    {
        bool was = IsMarked;
        _anchor = -1;
        return was;
    }

    /// <summary>
    /// Moves the cursor. The place has to be one between two visible characters. With <paramref name="marks"/> everything between the old place
    /// and the new one is marked.
    /// </summary>
    public void MoveTo(int place, bool marks = false)
    {
        place = Math.Clamp(place, 0, Text.Length);
        _anchor = !marks || !CanMark ? -1 : _anchor < 0 ? _cursor : _anchor;
        Cursor = place;
        (_last, IsByMouse) = (Edit.None, false); // the next letter begins a new step
    }

    /// <summary>The place where a key for the cursor goes to, or null for another key.</summary>
    private int? PlaceFor(ConsoleKeyInfo key, bool alt, bool control)
    {
        bool shift = (key.Modifiers & ConsoleModifiers.Shift) != 0;
        return key.Key switch
        {
            ConsoleKey.LeftArrow when alt || control => WordLeft(),
            ConsoleKey.RightArrow when alt || control => WordRight(),
            // Without Shift these two go to an end of what is marked.
            ConsoleKey.LeftArrow => IsMarked && !shift ? Marked.From : Step(-1),
            ConsoleKey.RightArrow => IsMarked && !shift ? Marked.To : Step(1),
            ConsoleKey.Home => LineStart,
            ConsoleKey.End => LineEnd,
            ConsoleKey.A when control => LineStart,
            ConsoleKey.E when control => LineEnd,
            ConsoleKey.B when control => Step(-1),
            ConsoleKey.F when control => Step(1),
            // Terminals of macOS send these for Option and an arrow.
            ConsoleKey.B when alt => WordLeft(),
            ConsoleKey.F when alt => WordRight(),
            _ => null,
        };
    }

    /// <summary>Ctrl+A goes to the start of the line, as in a shell. Where that changes nothing it marks everything.</summary>
    private bool MarksAll(ConsoleKeyInfo key, bool alt, bool control)
    {
        if (!CanMark || key.Key != ConsoleKey.A || !control || alt || Length == 0) return false;
        if (Cursor != LineStart && Marked != (0, Text.Length)) return false;
        (_anchor, Cursor) = (0, Text.Length);
        return true;
    }

    /// <summary>
    /// Takes the marked part away for a character that comes in its place. A character that is not allowed there changes nothing, so the text is
    /// checked without the marked part first.
    /// </summary>
    private bool Overwrite(char c)
    {
        var before = new Moment(Text, _cursor, _anchor);
        (int from, int to) = Marked;
        (_text, _cursor, _anchor) = (before.Text.Remove(from, to - from), from, -1);
        bool fits = Fits(c);
        (_text, _cursor, _anchor) = before;
        if (!fits) return false;
        Remember(Edit.Type, joins: false); // one step takes back the new text and brings the old one
        (_text, _cursor, _anchor) = (_text.Remove(from, to - from), from, -1);
        Append(c);
        return true;
    }

    // ------------------------------------------------------------------ copy and cut

    /// <summary>
    /// What was copied or cut last. It belongs to the person at the terminal, so it can be put into every field of the program, and nobody at
    /// another connection gets it. A secret text never leaves its field.
    /// </summary>
    private string Kept
    {
        get => (IsSecret && _cut.Length > 0 ? null : UI.Person()?.Copied) ?? _cut;
        set
        {
            if (!IsSecret && UI.Person() is { } person) person.Copied = value;
            else _cut = value;
        }
    }

    /// <summary>
    /// Copies the marked part: for the clipboard of the user, when the terminal has one, and for Ctrl+V in this program. False when nothing is marked,
    /// and for a secret text.
    /// </summary>
    public bool Copy()
    {
        if (!IsMarked) return false;
        if (IsSecret)
        {
            Note = Said("A secret text is not copied");
            return false;
        }

        (int from, int to) = Marked;
        Kept = Text[from..to];
        Note = UI.Copy(Text[from..to]) ? string.Empty : Said("Ctrl+V has the text, the clipboard does not");
        return true;
    }

    /// <summary>Ctrl+C: copies and takes the mark away, so the next Ctrl+C cancels as always. False when nothing is marked.</summary>
    public bool Copies()
    {
        if (!IsMarked) return false;
        Copy();
        return Unmark();
    }
}
