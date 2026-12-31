namespace Consolette;

// Menus: the right button of the mouse opens the one of what it hits, and a key the one of the part with the focus.
public sealed partial class UiScreen
{
    [ThreadStatic] private static UiScreen? _works; // the window that does the work of one of its parts now

    private ComponentSpot? _menu; // the first component of the last picture that has a menu
    private Dictionary<IKeyTaker, ComponentSpot>? _around; // the components around the parts of the last picture
    private bool _marked; // the picture has marks also when nobody can click, because a menu opens beside what it belongs to
    private bool _follows; // the terminal tells every movement now
    private MouseReport? _again; // the press that has closed a menu and opens the next one
    private bool _sleeps; // a question in the picture has a menu, and works as soon as the program calls Use

    // ------------------------------------------------------------------ while a picture is drawn

    /// <summary>True when this component has to be found again in the picture that is drawn now, for a click, for its menu or for its hint.</summary>
    internal static bool Marks(ComponentSpot spot)
    {
        if (_question is not null || _meeting is not { } now) return false;
        now.Hints |= spot.Hint is not null;
        bool always = spot.Menu is not null || spot.Hint is not null; // a key opens the one and shows the other
        now.Screen._marked |= always;
        return always || now.Screen.HasMouse;
    }

    /// <summary>The component with work, a menu or a hint around what is drawn now, or null.</summary>
    internal static ComponentSpot? Around => _meeting?.Spot;

    /// <summary>Draws what stands in this component. So a part knows what is around it.</summary>
    internal static T Inside<T>(ComponentSpot? spot, Func<T> draw)
    {
        if (spot is null || _meeting is not { } now) return draw();
        ComponentSpot? outer = now.Spot;
        (spot.Outer, now.Spot) = (outer, spot);
        if (spot.Menu is not null) now.Menu ??= spot;
        try
        {
            return draw();
        }
        finally
        {
            now.Spot = outer;
        }
    }

    // ------------------------------------------------------------------ opening

    /// <summary>The right button, or Ctrl and a click for a mouse with one button.</summary>
    private static bool WantsMenu(MouseReport report) => report.Action == MouseAction.Menu || report is { Action: MouseAction.Press, Modifiers: ConsoleModifiers.Control };

    /// <summary>The nearest component with a menu: this one, or one around it.</summary>
    private ComponentSpot? MenuAround(IKeyTaker seen) => Nearest(seen, static one => one.Menu is not null);

    /// <summary>The component with what is asked for that is nearest to what was hit: this one, or one around it.</summary>
    private ComponentSpot? Nearest(IKeyTaker seen, Func<ComponentSpot, bool> has)
    {
        ComponentSpot? spot = seen as ComponentSpot;
        if (spot is null && _around is not null && Taker(seen) is { } part)
        {
            int place = _takers.IndexOf(part); // a part that is made new for every picture is another one there
            _around.TryGetValue(place < _seenParts.Count ? _seenParts[place] : part, out spot);
        }

        return spot?.With(has);
    }

    /// <summary>True when what was hit can have a menu.</summary>
    private bool HasMenu(MouseReport report) =>
        _sleeps || (Hit(report) is var (seen, _, _) && (MenuAround(seen) is not null || Taker(seen) is IQuestion { HasMenu: true }));

    /// <summary>The same for a part of the picture, whatever its item is. In a menu that is open the right button works like the other one.</summary>
    private bool HasMenu(IKeyTaker part) => part is IQuestion { HasMenu: true } or IQuestion { IsMenu: true } || MenuAround(part) is not null;

    /// <summary>Opens the menu of what was hit: the one of an item, or of the nearest component around it. False when there is none.</summary>
    private bool OpenMenu(IKeyTaker seen, int item, MouseReport report)
    {
        (int, int) at = (report.Column, report.Row);
        if (Taker(seen) is IQuestion { HasMenu: true } question)
        {
            UiClick click = new(item) { Inner = question.Holds(seen) ? seen : null, MenuAt = at };
            if (question.Offers(click))
            {
                GiveFocus((IKeyTaker)question);
                Typed();
                return Handing(() => ((IKeyTaker)question).TakeClick(click));
            }
        }

        return OpenMenu(MenuAround(seen), at);
    }

    /// <summary>Opens the menu for the key: of the component around the part with the focus, or the first one in the picture.</summary>
    private bool OpenMenu(IKeyTaker? here)
    {
        ComponentSpot? spot = (here is null ? null : MenuAround(here)) ?? _menu;
        return OpenMenu(spot, spot is null ? null : _clicks?.PlaceOf(spot) is var (column, row) ? (column + Aside, row) : null);
    }

    /// <summary>When nothing stands in the menu, the one of the next component around it opens.</summary>
    private bool OpenMenu(ComponentSpot? spot, (int Column, int Row)? at)
    {
        for (; spot is not null; spot = spot.Outer?.With(static one => one.Menu is not null))
        {
            if (spot.Menu!(this, at)) return true;
        }

        return false;
    }

    private const int Aside = 2; // so many columns a menu stands to the right of the beginning of what it belongs to

    /// <summary>Asks the menu of a component and does what the user chooses. False when nothing stands in it.</summary>
    internal bool Ask(Action<Menu> fill, (int Column, int Row)? at)
    {
        Typed();
        MenuEntry? entry = null;
        bool opened = false;
        PromptLoop.OneStepBack(() => opened = Menu.Ask(fill, at, null, string.Empty, out entry));
        if (entry is not null) Start(entry.Action);
        return opened;
    }

    /// <summary>The place for the menu of an item that has the cursor. Null when it is not in a window, or not visible there.</summary>
    internal static (int Column, int Row)? PlaceOf(IKeyTaker part, int item) =>
        Of(UI.Output)?._clicks?.PlaceOf(part, item) is var (column, row) ? (column + Aside, row) : null;

    /// <summary>
    /// Does what somebody has chosen in the menu of a list or of a table. When that is a part of a window that runs by itself, the window goes on
    /// meanwhile. <paramref name="changed"/> comes as soon as the work waits, and once more at its end.
    /// </summary>
    internal static void Begin(Func<Task> work, Action changed)
    {
        if (_works?._keys is { } keys)
        {
            keys.Start(work, changed: changed);
            return;
        }

        PromptLoop.OneStepBack(() => work().GetAwaiter().GetResult());
        changed();
    }

    /// <summary>Does the work of a question that is asked now. It is no part of a window, so nothing goes on beside it.</summary>
    internal static void Alone(Action work)
    {
        UiScreen? before = _works;
        _works = null;
        try
        {
            work();
        }
        finally
        {
            _works = before;
        }
    }

    // ------------------------------------------------------------------ a menu is open, or something has a hint

    /// <summary>Asks the terminal for every movement, but only as long as an entry of a menu shows where the pointer is, or a component has a hint.</summary>
    private void Follow()
    {
        if (Wanted() == _follows) return;
        lock (_gate)
        {
            bool follows = Wanted();
            if (follows == _follows) return;
            _follows = follows;
            if (OthersFollow) return;
            if (_connection is null && OperatingSystem.IsWindows()) WindowsKeys.Follow(follows);
            if (_open && !_plain) WriteCodes(follows ? MouseReport.Follow : HasMouse ? MouseReport.Unfollow : string.Empty);
        }

        bool Wanted() => HasMouse && (_layers.Length > 0 ? Array.Exists(_layers, layer => layer.Follows) : _hints);
    }

    /// <summary>A window below this one, or on it, wants every movement too.</summary>
    private bool OthersFollow
    {
        get
        {
            for (UiScreen? below = _outer; below is not null; below = below._outer)
            {
                if (below._follows) return true;
            }

            for (UiScreen? above = _inner; above is not null; above = above._inner)
            {
                if (above._follows) return true;
            }

            return false;
        }
    }

    /// <summary>A press beside a menu closes it. With the right button another one opens there.</summary>
    private void PressedBeside(IQuestion menu, MouseReport report)
    {
        if (report.Action is not (MouseAction.Press or MouseAction.Menu)) return;
        if (WantsMenu(report)) _again = report;
        menu.Step(new ConsoleKeyInfo('\x1b', ConsoleKey.Escape, false, false, false));
    }

    /// <summary>The press that has closed a menu, given out once.</summary>
    internal MouseReport? TakeAgain()
    {
        MouseReport? again = _again;
        _again = null;
        return again;
    }
}
