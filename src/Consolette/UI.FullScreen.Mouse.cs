namespace Consolette;

/// <summary>A click on a part of a window, see <see cref="IKeyTaker.TakeClick"/>.</summary>
/// <param name="Item">What was hit, for example the number of a row, or -1 for the part itself.</param>
/// <param name="IsDouble">True for the second click of two quick ones in the same place.</param>
/// <param name="Modifiers">The keys that were held. Most terminals keep Shift for themselves.</param>
public readonly record struct UiClick(int Item, bool IsDouble = false, ConsoleModifiers Modifiers = 0)
{
    /// <summary>The column that was hit, counted from the left side of the part.</summary>
    public int Column { get; init; }

    /// <summary>The row that was hit, counted from the top of the part.</summary>
    public int Row { get; init; }

    /// <summary>The question of a form or of a dialog that was hit. The form or the dialog gets the click and gives it to this one.</summary>
    internal IKeyTaker? Inner { get; init; }

    /// <summary>The click was at the right side of the text that was hit.</summary>
    internal bool IsBehind { get; init; }

    /// <summary>So many quick clicks came in the same place, with this one.</summary>
    internal int Times { get => field > 0 ? field : IsDouble ? 2 : 1; init; }

    /// <summary>It is no click, but wants the menu of what was hit at this place of the window.</summary>
    internal (int Column, int Row)? MenuAt { get; init; }
}

/// <summary>The pointer moves with the button down after a click on a part of a window, see <see cref="IKeyTaker.TakeDrag"/>.</summary>
/// <param name="Column">The column of the pointer, counted from where the left side of the part was at the click. It can be outside, also below 0.</param>
/// <param name="Row">The row of the pointer, counted from where the top of the part was.</param>
/// <param name="IsOver">The button is up again, or something has come between. This one is the last.</param>
public readonly record struct UiDrag(int Column, int Row, bool IsOver);

// The mouse. It is off until a program wants it, because a terminal that reports clicks does not mark text with the mouse in the normal way.
public sealed partial class UiScreen
{
    private const int Quick = 400; // milliseconds between two clicks that belong together
    private const int Longest = 2000; // the same with the work of the program after the first one
    internal const int RowsOfTheWheel = 3;

    [ThreadStatic] private static IQuestion? _question; // a question that lies on a window and is drawn now, when somebody has to find its parts again
    [ThreadStatic] private static bool _isPointed; // that window has a mouse

    private volatile bool _mouse;
    private ClickMap? _clicks;
    private (object Part, int Item, MouseReport At, long Time, int Times)? _last;
    private long _quiet; // the last look that has found no key
    private GivenClicks? _given;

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
            Follow();
        }

        Wake();
    }

    private bool HasMouse => _mouse || _outer is { HasMouse: true };

    /// <summary>True when the clicks begin and end with this window, and not with the one it lies in.</summary>
    private bool BringsMouse => _mouse && _outer is not { HasMouse: true };

    /// <summary>True when somebody can click in the picture that is drawn now.</summary>
    internal static bool IsForMouse => _question is not null ? _isPointed : _meeting is { Screen.HasMouse: true };

    /// <summary>The question that is drawn now on a window, or null.</summary>
    internal static IQuestion? Asked => _question;

    /// <summary>
    /// True when this part is in the picture that is drawn now and can get a click, also as a field of a form. Without a mouse it is true for a part with
    /// a menu: that opens beside its row.
    /// </summary>
    internal static bool TakesClicks(IKeyTaker part)
    {
        if (_question is { } question) return IsIn(question, part);
        if (_meeting is not { } now) return false;
        if (now.Screen.HasMouse) return now.Parts.Exists(one => IsIn(one, part));
        if (!now.Parts.Exists(one => one is IQuestion { HasMenu: true } && IsIn(one, part))) return false;
        return now.Screen._marked = true;
    }

    private static bool IsIn(object holder, IKeyTaker part) => ReferenceEquals(holder, part) || (holder is IQuestion question && question.Holds(part));

    /// <summary>Draws a question that lies on this window, so that it takes clicks and its menu opens beside a row.</summary>
    internal List<Row> Ask(IQuestion question, Func<List<Row>> draw)
    {
        bool mouse = HasMouse;
        if (!mouse && !question.HasMenu) return OnTop(draw);
        (IQuestion? before, bool pointed) = (_question, _isPointed);
        (_question, _isPointed, _marked) = (question, mouse, true);
        try
        {
            return OnTop(draw);
        }
        finally
        {
            (_question, _isPointed) = (before, pointed);
        }
    }

    /// <summary>What stands in this place of the picture. Null when nothing there takes a click, and without a mouse.</summary>
    private (IKeyTaker Part, int Item, bool IsBehind)? Hit(MouseReport report) => HasMouse ? _clicks?.At(report.Column, report.Row) : null;

    /// <summary>The key whose name was clicked, or null. A question has its own names, and while it is asked the ones of the window do not count.</summary>
    internal ConsoleKeyInfo? KeyAt(MouseReport report, IQuestion? question = null) =>
        report.Action == MouseAction.Press && Hit(report) is ({ } part, _, _) && part is KeyMark mark && mark.Question == question ? mark.Key : null;

    /// <summary>Gives a click or a turn of the wheel to the question that lies on this window. Other clicks do nothing as long as it is there.</summary>
    internal void Give(MouseReport report, IQuestion question)
    {
        if (report.Action is MouseAction.Drag or MouseAction.Release)
        {
            Drag(report, question);
            return;
        }

        // A menu is filled up to its edge, so what stands behind it is beside it.
        if (Hit(report) is not var (part, item, behind) || !IsIn(question, part) || (behind && question.IsMenu))
        {
            if (question.IsMenu) PressedBeside(question, report);
            return;
        }

        if (report.IsWheel)
        {
            for (int i = 0; i < question.WheelSteps; i++) question.Step(Arrow(report));
            return;
        }

        IKeyTaker? inner = ReferenceEquals(part, question) ? null : part;
        if (report.Action == MouseAction.Move)
        {
            question.Hover(new UiClick(item) { Inner = inner });
            return;
        }

        if (!question.IsMenu && WantsMenu(report))
        {
            UiClick wish = new(item) { Inner = inner, MenuAt = (report.Column, report.Row) };
            if (question.Offers(wish))
            {
                Typed();
                question.Click(wish, null);
                return;
            }

            if (report.Action == MouseAction.Menu) return;
        }

        LetGo();
        question.Click(Click(part, item, report) with { Inner = inner, IsBehind = behind }, () =>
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

    /// <summary>Gives a click or a turn of the wheel to the part in this place.</summary>
    private void Point(MouseReport report)
    {
        for (MouseReport? next = report; next is { } now; next = TakeAgain())
        {
            _again = null;
            if (Hit(now) is not var (seen, item, behind)) continue;
            if ((WantsMenu(now) && OpenMenu(seen, item, now)) || !(now.IsWheel || now.Action == MouseAction.Press)) continue;
            if (seen is ComponentSpot spot) _ = now.Action == MouseAction.Press && Click(spot, now);
            else if (Taker(seen) is not { } part) continue;
            else if (now.IsWheel) Turn(part, Arrow(now));
            else Click(part, seen, item, behind, now);
        }
    }

    /// <summary>Does the work of a component that was clicked, or of the one around it. False when there is none.</summary>
    private bool Click(ComponentSpot spot, MouseReport report)
    {
        if (spot.With(static one => one.Run is not null) is not { } work) return false;
        Start(work.Run!, (report.Column, report.Row));
        return true;
    }

    private void Click(IKeyTaker part, IKeyTaker seen, int item, bool behind, MouseReport report)
    {
        IKeyTaker? inner = part is IQuestion holder && holder.Holds(seen) ? seen : null;
        (int column, int row) = _clicks!.CornerOf(seen, report.Column, report.Row);
        UiClick click = Click(inner ?? part, item, report) with { Inner = inner, IsBehind = behind, Column = report.Column - column, Row = report.Row - row };
        if (part is not SplitBorder) GiveFocus(part); // who moves a line with the mouse goes on where the keys were
        LetGo();
        Handing(() => part.TakeClick(click));
        Hold(inner ?? part, report, (column, row));
    }

    private void GiveFocus(IKeyTaker part)
    {
        if (Focused() == part) return;
        foreach (IKeyTaker other in _takers) other.HasFocus = other == part;
        _focus = part;
    }

    private ConsoleKeyInfo Given(MouseReport report) => (_given ??= new GivenClicks()).KeyOf(report);

    private MouseReport? ReportIn(ConsoleKeyInfo key) => MouseReport.Of(key) ?? _given?.Of(key);

    /// <summary>What the mouse says in a key of the window that is used now, or null for a real key.</summary>
    internal static MouseReport? ReportOf(ConsoleKeyInfo key) => MouseReport.Of(key) ?? Of(UI.Output)?.ReportIn(key);

    /// <summary>What a program that reads the keys itself gets for a click or the wheel. A part of the picture gets it with <see cref="Use"/>.</summary>
    private ConsoleKeyInfo Clicked(ConsoleKeyInfo key)
    {
        if (MouseReport.Of(key) is not { } report) return key;
        if (_keys is not null) return Given(report); // the window looks itself what was hit
        IKeyTaker? seen = Hit(report)?.Part;
        if (report.IsWheel) return seen is null or ClickSpot || Taker(seen) is null ? Arrow(report) : Given(report);
        if (seen is not ComponentSpot spot || !((WantsMenu(report) && OpenMenu(spot, 0, report)) || Click(spot, report))) return Given(report);
        if (TakeAgain() is { } next) Point(next);
        return default;
    }

    /// <summary>Does the work of a component that was clicked, or what somebody has chosen in its menu. What waits goes on beside the window.</summary>
    private void Start(Func<Task> work, (int Column, int Row)? place = null)
    {
        if (_keys is { } keys) keys.Start(work, place);
        else PromptLoop.OneStepBack(() => work().GetAwaiter().GetResult());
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
