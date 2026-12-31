namespace Consolette;

// The mouse with its button down. Only the text that was pressed hears of it, so a program with a loop of its own gets no key for any movement.
public sealed partial class UiScreen
{
    private const int Again = 50; // milliseconds between two rows of a text that scrolls because the pointer rests outside of it

    private (IQuestion Part, MouseReport At, long Since)? _drag;

    /// <summary>The movement in this key, or the end of it. Null for every other key.</summary>
    private static MouseReport? DragOf(ConsoleKeyInfo key) =>
        MouseReport.Of(key) is { Action: MouseAction.Drag or MouseAction.Release or MouseAction.Move } report ? report : null;

    /// <summary>The button went down on this part. A text that was hit gets the movements until the button goes up.</summary>
    private void Hold(IKeyTaker seen, MouseReport report) =>
        _drag = seen is IQuestion { Edited.IsHeld: true } text ? (text, report, _output.Clock.GetTimestamp()) : null;

    /// <summary>The button went up, or something else came between.</summary>
    private void LetGo()
    {
        _drag?.Part.Edited?.LetGo();
        _drag = null;
    }

    /// <summary>A key came. Whoever types does not mark with the mouse any more, and the next click is the first one.</summary>
    internal void Typed()
    {
        LetGo();
        _last = null;
    }

    /// <summary>
    /// Gives a movement to the text that was pressed, as long as it has the keys. <paramref name="holder"/> is the question with the keys: the text
    /// itself, or the form or the dialog around it. <paramref name="rests"/>: the pointer has not moved. True when something has changed.
    /// </summary>
    private bool Drag(MouseReport report, IQuestion? holder, bool rests = false)
    {
        if (_drag is not { } drag) return false;
        if (report.Action is MouseAction.Release or MouseAction.Move || drag.Part.Edited is not { } text || holder?.Edited != text)
        {
            LetGo();
            return false;
        }

        if (!rests) _last = null; // the next press is not the second one of two
        _drag = (drag.Part, report, _output.Clock.GetTimestamp());
        return _clicks?.Near(drag.Part, report.Column, report.Row, rests) is { } near && drag.Part.Drag(near);
    }

    /// <summary>A question on this window looks for a key, and there is none. True when a text has scrolled to the pointer that rests outside of it.</summary>
    internal bool Waits(IQuestion question)
    {
        _quiet = _output.Clock.GetTimestamp();
        return DragOn(question);
    }

    /// <summary>A terminal says nothing while the pointer rests. Outside of a text that scrolls the last movement counts again and again.</summary>
    private bool DragOn(IQuestion? holder) =>
        _drag is { } drag && _output.Clock.GetElapsedTime(drag.Since).TotalMilliseconds >= Again && Drag(drag.At, holder, rests: true);

    /// <summary>Uses the key that was taken when it is a movement. False when it is for the program.</summary>
    private bool Follows(ref bool moves)
    {
        if (!_pressed) return false;
        if (_keys is null && MouseReport.Of(_key) is { Action: MouseAction.Menu } press) return !HasMenu(press); // a program knows this button only when it has a menu
        if (DragOf(_key) is not { } report) return false;
        if (report.Action == MouseAction.Move) Hover(report);
        moves |= Handing(() => Drag(report, Focused() as IQuestion));
        return true;
    }

    /// <summary>Takes what is there up to the first key for the program. The picture is drawn once after many movements.</summary>
    private bool TakesKey(IKeySource keys)
    {
        bool moves = _drag is not null && Handing(() => DragOn(Focused() as IQuestion)), takes;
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
