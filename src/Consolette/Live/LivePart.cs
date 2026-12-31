using Consolette.Rendering;

namespace Consolette;

/// <summary>What the tab or the taskbar of the terminal shows. State 0 is nothing, 1 a bar, 2 an error, 3 a moving bar, 4 a pause.</summary>
internal readonly record struct TabState(int State, int Percent)
{
    public const int Failed = 2, Moving = 3, Paused = 4;

    public string Codes => $"\x1b]9;4;{State};{Percent}\x1b\\";

    /// <summary>The same in words. When a part of the work has failed, the rest still goes on.</summary>
    public StateReport Report(string? text) =>
        State == Paused ? new StateReport(ProgramState.Idle, Text: text) : new StateReport(ProgramState.Working, State == Moving ? null : Percent, text);
}

/// <summary>Something that moves at the bottom of the output: a progress, a status, a list of steps, a live picture.</summary>
internal abstract class LivePart
{
    /// <summary>
    /// The end of a part waits this long for a picture that another thread makes of it. Longer would be for ever: that thread
    /// may wait for a lock of the program, and the one that ends the part may hold it.
    /// </summary>
    private const int MostWait = 250;

    private readonly Lock _drawing = new();
    private bool _ended;

    /// <summary>The rows that could be drawn last. They stay when the next ones cannot be made.</summary>
    internal List<Row> Shown { get; private set; } = [];

    /// <summary>The rows of this moment, at most <paramref name="height"/>.</summary>
    internal abstract List<Row> Rows(int width, int height);

    /// <summary>What the tab of the terminal shows.</summary>
    internal virtual TabState Tab => default;

    /// <summary>What it does now, in the words of the program. At its end what it has done.</summary>
    internal virtual string? Doing => null;

    /// <summary>Something in it went wrong.</summary>
    internal virtual bool HasFailed => Tab.State == TabState.Failed;

    /// <summary>What went wrong, for example "Copy: no room".</summary>
    internal virtual string? Failure => Doing;

    private protected static string Because(string name, string reason) => reason.Length == 0 ? name : $"{name}: {reason}";

    /// <summary>True when keys do something in it.</summary>
    internal virtual bool TakesKeys => false;

    internal virtual void Press(ConsoleKeyInfo key)
    {
    }

    /// <summary>True when nothing moves in it any more. It becomes text as soon as something else is written.</summary>
    internal virtual bool IsOver => false;

    /// <summary>True when its last rows are written.</summary>
    internal bool HasLeft { get; set; }

    /// <summary>Ends a part that <see cref="IsOver"/>.</summary>
    internal virtual void Close()
    {
    }

    /// <summary>
    /// Makes the rows for the next picture. This is code of the program, so nobody waits for it: when another thread makes them
    /// now, the old ones are good enough.
    /// </summary>
    internal void Refresh(int width, int height, ColorMode colors)
    {
        if (_drawing.IsHeldByCurrentThread || !_drawing.TryEnter()) return;
        try
        {
            if (!_ended) Shown = PlainText.Draw(colors, () => Rows(width, height));
        }
        catch (Exception)
        {
            // The work changes this picture in the same moment, for example it adds a row to a table. The next
            // one is right again. A real fault in a component shows up at the end, in the thread of the work.
        }
        finally
        {
            _drawing.Exit();
        }
    }

    /// <summary>Makes the rows that stay in the output. After that there are no others.</summary>
    internal List<Row> Last(Func<List<Row>> rows)
    {
        bool alone = _drawing.TryEnter(MostWait);
        try
        {
            _ended = true;
            return rows();
        }
        finally
        {
            if (alone) _drawing.Exit();
        }
    }
}
