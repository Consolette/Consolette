namespace Consolette;

// The mouse with its button down. Only the part that was pressed hears of it, so a program with a loop of its own gets no key for any movement.
public sealed partial class UiScreen
{
    private const int Again = 50; // milliseconds between two rows of a text or a table that scrolls because the pointer rests outside of it

    private (IKeyTaker Part, MouseReport At, long Since, (int Column, int Row) Corner)? _drag;

    /// <summary>The movement in this key, or the end of it. Null for every other key.</summary>
    private static MouseReport? DragOf(ConsoleKeyInfo key) =>
        MouseReport.Of(key) is { Action: MouseAction.Drag or MouseAction.Release or MouseAction.Move } report ? report : null;

    /// <summary>
    /// The button went down on this part, whose left upper corner was there. It gets the movements until the button goes up. Of the questions only those
    /// want them in which a text or a row was hit.
    /// </summary>
    private void Hold(IKeyTaker part, MouseReport report, (int Column, int Row) corner = default) =>
        _drag = part is IQuestion and not { Marking.IsHeld: true } ? null : (part, report, _output.Clock.GetTimestamp(), corner);

    /// <summary>The button went up, or something else came between.</summary>
    private void LetGo()
    {
        if (_drag is not { } drag) return;
        _drag = null;
        if (drag.Part is IQuestion question) question.Marking?.LetGo();
        else Handing(() => Drag(drag.Part, drag.At, drag.Corner, isOver: true));
    }

    private static bool Drag(IKeyTaker part, MouseReport at, (int Column, int Row) corner, bool isOver) =>
        part.TakeDrag(new UiDrag(at.Column - corner.Column, at.Row - corner.Row, isOver));

    /// <summary>A key came. Whoever types does not mark with the mouse any more, and the next click is the first one.</summary>
    internal void Typed()
    {
        LetGo();
        _last = null;
    }

    /// <summary>
    /// Gives a movement to the part that was pressed, as long as it has the keys. <paramref name="above"/> is the question that lies on this window: a text can
    /// be in it, and nothing below it moves. <paramref name="rests"/>: the pointer has not moved. True when something has changed.
    /// </summary>
    private bool Drag(MouseReport report, IQuestion? above, bool rests = false)
    {
        if (_drag is not { } drag) return false;
        if (drag.Part is not IQuestion question)
        {
            if (rests) return false;
            bool isHeld = above is null && (drag.Part is SplitBorder ? _takers.Contains(drag.Part) : Focused() == drag.Part);
            _drag = isHeld && report.Action == MouseAction.Drag ? drag with { At = report } : null;
            if (_drag is not null) _last = null;
            return Drag(drag.Part, report.Action == MouseAction.Move ? drag.At : report, drag.Corner, isOver: _drag is null);
        }

        // The question with the keys is this one, or the form or the dialog around it.
        if (report.Action is MouseAction.Release or MouseAction.Move || question.Marking is not { } marking || (above ?? Focused() as IQuestion)?.Marking != marking)
        {
            LetGo();
            return false;
        }

        _drag = drag with { At = report, Since = _output.Clock.GetTimestamp() };
        if (_clicks?.Near(question, marking, report.Column, report.Row, rests) is not { } near || !question.Drag(near)) return false;
        _last = null; // something is marked, so the next press is not the second one of two
        return true;
    }

    /// <summary>A question on this window looks for a key, and there is none. True when something has scrolled to the pointer that rests outside of it.</summary>
    internal bool Waits(IQuestion question)
    {
        _quiet = _output.Clock.GetTimestamp();
        return DragOn(question);
    }

    /// <summary>A terminal says nothing while the pointer rests. Outside of something that scrolls the last movement counts again and again.</summary>
    private bool DragOn(IQuestion? above) =>
        _drag is { } drag && _output.Clock.GetElapsedTime(drag.Since).TotalMilliseconds >= Again && Drag(drag.At, above, rests: true);

    /// <summary>Uses the key that was taken when it is a movement. False when it is for the program.</summary>
    private bool Follows(ref bool moves)
    {
        if (!_pressed) return false;
        if (_keys is null && MouseReport.Of(_key) is { Action: MouseAction.Menu } press) return !HasMenu(press); // a program knows this button only when it has a menu
        if (DragOf(_key) is not { } report) return false;
        if (report.Action == MouseAction.Move) Hover(report);
        moves |= Handing(() => Drag(report, above: null));
        if (_reader is StreamKeys connection) connection.IsForText = Marked is not null; // the next key can be the wish to copy it
        return true;
    }

    /// <summary>Takes what is there up to the first key for the program. The picture is drawn once after many movements.</summary>
    private bool TakesKey(IKeySource keys)
    {
        bool moves = _drag is not null && Handing(() => DragOn(above: null)), takes;
        do takes = TakeFrom(keys);
        while (takes && Follows(ref moves));
        if (moves) Wake();
        if (!takes) _quiet = _output.Clock.GetTimestamp();
        return takes;
    }

    /// <summary>The same for the next key of a test, which does not wait. Time can pass after every movement, and each of them is seen.</summary>
    private bool TakesNext()
    {
        DrawOld();
        Take();
        bool moves = false;
        if (!Follows(ref moves)) return true;
        if (moves) Wake();
        return false;
    }

    /// <summary>The user sees the newest picture before the next key.</summary>
    private void DrawOld()
    {
        if (_draw is not null && !_plain && (_stale || IsUnknown)) Draw();
    }
}
