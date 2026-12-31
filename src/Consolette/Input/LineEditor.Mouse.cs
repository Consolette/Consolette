using Consolette.Rendering;

namespace Consolette;

// The mouse: a press puts the cursor somewhere, two mark a word and three the line. With the button down the mark follows the pointer.
internal sealed partial class LineEditor
{
    private enum Unit
    {
        Letter,
        Word,
        Line,
    }

    private (int From, int To, Unit Unit, int Changes)? _held; // what was pressed. It stays marked wherever the pointer goes
    private (int From, int To) _seen; // the letters in the last picture of one line

    /// <summary>The question that this text belongs to. With it a click puts the cursor somewhere.</summary>
    public IKeyTaker? Owner { get; set; }

    /// <summary>True when the mouse has put the cursor where it is, or has marked something, and no key came after it.</summary>
    public bool IsByMouse { get; private set; }

    public bool IsHeld => _held is not null;

    public void LetGo() => _held = null;

    public bool IsPlace(int item) => ClickMap.IndexOf(item) is not null;

    /// <summary>Uses a click on a letter, or behind the text for its end. False when another thing was hit.</summary>
    public bool Click(UiClick click)
    {
        if (ClickMap.IndexOf(click.Item) is not { } at) return false;
        PointAt(click.IsBehind ? Text.Length : at, click);
        return true;
    }

    /// <summary>
    /// The button went down on the letter at this place. One press puts the cursor there, a second one marks the word and a third one the line.
    /// With Shift everything from the cursor to this letter is marked.
    /// </summary>
    public void PointAt(int place, UiClick click)
    {
        Note = string.Empty;
        Unit unit = !CanMark ? Unit.Letter : (Unit)((click.Times - 1) % 3);
        bool marks = CanMark && unit == Unit.Letter && (click.Modifiers & ConsoleModifiers.Shift) != 0;
        int from = _anchor < 0 ? Cursor : _anchor;
        (int first, int last) = PartAt(place, click.IsBehind ? 1 : 0, unit);
        if (unit == Unit.Letter) MoveTo(place, marks);
        _held = marks ? (from, from, unit, Changes) : (first, last, unit, Changes);
        if (marks || unit != Unit.Letter) MarkTo(first, last);
        IsByMouse = true;
    }

    /// <summary>
    /// The pointer goes to the letter at this place with the button down, or it <paramref name="rests"/> there: then only a letter counts that nobody
    /// sees, and the text scrolls to it. False when nothing has changed.
    /// </summary>
    public bool DragTo(int place, int side, bool rests = false)
    {
        // Another text than the one that was pressed has other places.
        if (!CanMark || _held is not { } held || held.Changes != Changes || (rests && place >= _seen.From && place < _seen.To)) return false;
        (int, (int, int)) before = (Cursor, Marked);
        (int from, int to) = PartAt(place, side, held.Unit);
        MarkTo(from, to);
        return before != (Cursor, Marked);
    }

    /// <summary>Marks everything from the part that was pressed to this one. The cursor is at the end where the pointer is.</summary>
    private void MarkTo(int from, int to)
    {
        (int first, int last, Unit unit, _) = _held!.Value;
        if (unit == Unit.Letter && first < last && (from, to) == (first, last)) MoveTo(first); // back where it began, as after a click
        else (_anchor, Cursor) = from >= first ? (first, Math.Max(to, last)) : (last, from);
        (_last, IsByMouse) = (Edit.None, true);
    }

    /// <summary>
    /// The letter, the word or the line at this place. At a side of everything in a row there is no letter: it is the place before the first one or
    /// behind the last one.
    /// </summary>
    private (int From, int To) PartAt(int place, int side, Unit unit)
    {
        string text = Text;
        place = Math.Clamp(place, 0, text.Length);
        int after = place == text.Length || text[place] == '\n' ? place : place + CharacterWidth.NextCluster(text.AsSpan(place), out _);
        if (unit == Unit.Letter || (unit == Unit.Word && side < 0)) return side < 0 ? (place, place) : side > 0 ? (after, after) : (place, after);
        if (OneWord) return (0, text.Length);
        int start = Lines ? text.AsSpan(0, place).LastIndexOf('\n') + 1 : 0;
        int end = Lines && text.AsSpan(place).IndexOf('\n') is >= 0 and var far ? place + far : text.Length;
        return unit == Unit.Line ? (start, end) : Together(text, start, end, place);
    }

    /// <summary>The letters around this place that belong together: a word, blanks, or signs. Behind the end it is the last word.</summary>
    private static (int From, int To) Together(string text, int start, int end, int place)
    {
        (int from, int kind) = (start, -1);
        for (int i = start; i < end;)
        {
            int length = CharacterWidth.NextCluster(text.AsSpan(i), out _);
            int now = length > 1 || IsWord(text[i]) || text[i] == '_' ? 0 : char.IsWhiteSpace(text[i]) ? 1 : 2;
            if (now != kind)
            {
                if (place < i) return (from, i);
                (from, kind) = (i, now);
            }

            i += length;
        }

        return (from, end);
    }
}
