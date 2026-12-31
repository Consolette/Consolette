namespace Consolette;

/// <summary>A click on a part of a window, see <see cref="IKeyTaker.TakeClick"/>.</summary>
/// <param name="Item">What was hit, for example the number of a row, or -1 for the part itself.</param>
/// <param name="IsDouble">True for the second click of two quick ones in the same place.</param>
/// <param name="Modifiers">The keys that were held. Most terminals keep Shift for themselves.</param>
public readonly record struct UiClick(int Item, bool IsDouble = false, ConsoleModifiers Modifiers = 0)
{
    /// <summary>The question of a form or of a dialog that was hit. The form or the dialog gets the click and gives it to this one.</summary>
    internal IKeyTaker? Inner { get; init; }

    /// <summary>The click was at the right side of the text that was hit.</summary>
    internal bool IsBehind { get; init; }

    /// <summary>So many quick clicks came in the same place, with this one.</summary>
    internal int Times { get => field > 0 ? field : IsDouble ? 2 : 1; init; }
}

// The mouse. It is off until a program wants it, because a terminal that reports clicks does not mark text with the mouse in the normal way.
public sealed partial class UiScreen
{
    private const int Quick = 400; // milliseconds between two clicks that belong together
    private const int Longest = 2000; // the same with the work of the program after the first one
    internal const int RowsOfTheWheel = 3;

    [ThreadStatic] private static IQuestion? _question; // a question that lies on a window with a mouse and is drawn now

    private volatile bool _mouse;
    private ClickMap? _clicks;
    private (object Part, int Item, MouseReport At, long Time, int Times)? _last;
    private long _quiet; // the last look that has found no key

    // The parts of the picture that the user sees. When it was drawn twice, a part that is made new every time is there twice too, and the keys go
    // to the first one. Both stand in the same place of their lists.
    private List<IKeyTaker> _seenParts = [];

    /// <summary>
    /// From now on the parts of the window take clicks: <c>UI.FullScreen(screen => { screen.Mouse(); screen.Run(() => Page()); })</c>. The wheel
    /// scrolls the part below the pointer, and the pointer marks what is typed. To mark other text the user holds Shift, in some terminals Option or Fn.
    /// A program with a loop of its own needs only this: <see cref="ReadKey()"/> gives the key whose name was clicked, an arrow for the wheel, and
    /// after <see cref="UiComponent.OnClick(Action)"/> a key without a name. For lists and other parts it calls <see cref="Use"/>.
    /// </summary>
    public void Mouse(bool on = true)
    {
        lock (_gate)
        {
            if (_mouse == on) return;
            _mouse = on;
            if (_outer is { HasMouse: true }) return; // it goes on there
            Listen(on);
            if (_open && !_plain) WriteCodes(on ? MouseReport.On : MouseReport.Off);
        }

        Wake();
    }

    private bool HasMouse => _mouse || _outer is { HasMouse: true };

    /// <summary>True when the clicks begin and end with this window, and not with the one it lies in.</summary>
    private bool BringsMouse => _mouse && _outer is not { HasMouse: true };

    /// <summary>True when somebody can click in the picture that is drawn now.</summary>
    internal static bool IsForMouse => _question is not null || _meeting is { Screen.HasMouse: true };

    /// <summary>The question that is drawn now on a window with a mouse, or null.</summary>
    internal static IQuestion? Asked => _question;

    /// <summary>True when this part is in the picture that is drawn now and can get a click, also as a field of a form.</summary>
    internal static bool TakesClicks(IKeyTaker part) =>
        _question is { } question ? IsIn(question, part) : _meeting is { Screen.HasMouse: true } now && now.Parts.Exists(one => IsIn(one, part));

    private static bool IsIn(object holder, IKeyTaker part) => ReferenceEquals(holder, part) || (holder is IQuestion question && question.Holds(part));

    /// <summary>Draws a question that lies on this window, so that it takes clicks.</summary>
    internal List<Row> Ask(IQuestion question, Func<List<Row>> draw)
    {
        if (!HasMouse) return draw();
        IQuestion? before = _question;
        _question = question;
        try
        {
            return draw();
        }
        finally
        {
            _question = before;
        }
    }

    /// <summary>The key whose name was clicked, or null. A question has its own names, and while it is asked the ones of the window do not count.</summary>
    internal ConsoleKeyInfo? KeyAt(MouseReport report, IQuestion? question = null) =>
        report.Action == MouseAction.Press && _clicks?.At(report.Column, report.Row) is ({ } part, _, _) && part is KeyMark mark && mark.Question == question ? mark.Key : null;

    /// <summary>Gives a click or a turn of the wheel to the question that lies on this window. Other clicks do nothing as long as it is there.</summary>
    internal void Give(MouseReport report, IQuestion question)
    {
        if (report.Action is MouseAction.Drag or MouseAction.Release)
        {
            Drag(report, question);
            return;
        }

        if (_clicks?.At(report.Column, report.Row) is not var (part, item, behind) || !IsIn(question, part)) return;
        if (report.Action != MouseAction.Press)
        {
            for (int i = 0; i < question.WheelSteps; i++) question.Step(Arrow(report));
            return;
        }

        LetGo();
        question.Click(Click(part, item, report) with { Inner = ReferenceEquals(part, question) ? null : part, IsBehind = behind }, () =>
        {
            question.Step(new ConsoleKeyInfo('\r', ConsoleKey.Enter, false, false, false));
            return true;
        });
        Hold(part, report);
    }

    /// <summary>The arrow that a turn of the wheel stands for.</summary>
    internal static ConsoleKeyInfo Arrow(MouseReport report) =>
        new('\0', report.Action == MouseAction.WheelUp ? ConsoleKey.UpArrow : ConsoleKey.DownArrow, false, false, false);

    /// <summary>A click, and how many quick ones there were in the same place. Every second one is a double click.</summary>
    private UiClick Click(object part, int item, MouseReport report)
    {
        long now = _output.Clock.GetTimestamp();
        int times = _last is { } last && ReferenceEquals(last.Part, part) && IsSame(last.Item, last.At) && IsQuick(last.Time) ? last.Times + 1 : 1;
        _last = (part, item, report, now, times);
        return new UiClick(item, times % 2 == 0, report.Modifiers) { Times = times };

        // The second one waits while the program works after the first one. It came at any time after the last look that has found no key.
        bool IsQuick(long before) => Since(before, Math.Max(before, _quiet)) < Quick && Since(before, now) < Longest;

        double Since(long from, long to) => _output.Clock.GetElapsedTime(from, to).TotalMilliseconds;

        // In a text the first click brings the cursor, and behind the last letter that is a new place for the second one.
        bool IsSame(int before, MouseReport at) =>
            before == item || ((at.Column, at.Row) == (report.Column, report.Row) && ClickMap.IndexOf(before) is not null && ClickMap.IndexOf(item) is not null);
    }

    /// <summary>Tells the ones who read the keys that a message about the mouse is one now.</summary>
    private void Listen(bool on)
    {
        if (_connection is not null) _connection.TellsMouse = on;
        else if (_session is not null || IsInside)
        {
            TypedAhead.TellsMouse = on;
            if (OperatingSystem.IsWindows()) WindowsKeys.Listen(on);
        }
    }

    /// <summary>Gives a click or a turn of the wheel to the part in this place. False when nothing has changed.</summary>
    private bool Point(MouseReport report)
    {
        if (_clicks?.At(report.Column, report.Row) is not var (seen, item, behind)) return false;
        if (seen is ClickWork work) return report.Action == MouseAction.Press && Start(work.Run, report);
        if (Taker(seen) is not { } part) return false;
        if (report.Action != MouseAction.Press) return Turn(part, Arrow(report));

        IKeyTaker? inner = part is IQuestion holder && holder.Holds(seen) ? seen : null;
        UiClick click = Click(inner ?? part, item, report) with { Inner = inner, IsBehind = behind };
        bool moved = Focused() is not { } here || here != part;
        if (moved)
        {
            foreach (IKeyTaker other in _takers) other.HasFocus = other == part;
            _focus = part;
        }

        LetGo();
        bool used = Handing(() => part.TakeClick(click)) || moved;
        Hold(seen, report);
        return used;
    }

    /// <summary>What a program that reads the keys itself gets for a click or the wheel. A part of the picture gets it with <see cref="Use"/>.</summary>
    private ConsoleKeyInfo Clicked(ConsoleKeyInfo key)
    {
        if (MouseReport.Of(key) is not { } report) return key;
        IKeyTaker? seen = _clicks?.At(report.Column, report.Row)?.Part;
        if (report.Action != MouseAction.Press) return seen is null or ClickSpot || Taker(seen) is null ? Arrow(report) : key;
        if (seen is not ClickWork work) return key;
        Start(work.Run, report);
        return default;
    }

    /// <summary>Does the work of a component that was clicked. What waits goes on beside the window.</summary>
    private bool Start(Func<Task> work, MouseReport report)
    {
        if (_keys is { } keys) keys.Start(work, (report.Column, report.Row));
        else PromptLoop.OneStepBack(() => work().GetAwaiter().GetResult());
        return true;
    }

    private IKeyTaker? Taker(IKeyTaker seen)
    {
        if (_takers.Find(one => IsIn(one, seen)) is { } part) return part;
        int place = _seenParts.IndexOf(seen);
        return place >= 0 && place < _takers.Count && _takers[place].GetType() == seen.GetType() ? _takers[place] : null;
    }

    /// <summary>The wheel moves like the arrows, but in the part below the pointer.</summary>
    private bool Turn(IKeyTaker part, ConsoleKeyInfo arrow)
    {
        bool used = false;
        int steps = part is IQuestion question ? question.WheelSteps : RowsOfTheWheel;
        for (int i = 0; i < steps && Hand(part, arrow); i++) used = true;
        return used;
    }
}
