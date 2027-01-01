using Consolette.Rendering;

namespace Consolette;

// The parts of the picture that take keys. They say that they are there while they are drawn, so it does not matter where they stand.
public sealed partial class UiScreen
{
    /// <summary>What is found while one picture is drawn.</summary>
    private sealed class Meeting(UiScreen screen, bool all, bool several, bool namesKeys)
    {
        public List<IKeyTaker> Parts { get; } = [];

        /// <summary>The lines that somebody can move. They come after all other parts.</summary>
        public List<SplitBorder> Borders { get; } = [];

        /// <summary>The splits whose lines somebody can move.</summary>
        public List<SplitSizes> Splits { get; } = [];

        /// <summary>The trees and the like in the order in which they were drawn.</summary>
        public List<ILevelView> Views { get; } = [];

        /// <summary>A view that was made new for this picture goes on where the one was that stood there before.</summary>
        public List<(ILevelView Old, ILevelView New)> Heirs { get; } = [];

        /// <summary>A component has a hint.</summary>
        public bool Hints { get; set; }

        /// <summary>The component with work, a menu or a hint that is drawn now. What is drawn meanwhile stands in it.</summary>
        public ComponentSpot? Spot { get; set; }

        /// <summary>The first component that has a menu.</summary>
        public ComponentSpot? Menu { get; set; }

        /// <summary>A question that is only a picture here has a menu.</summary>
        public bool Sleeps { get; set; }

        /// <summary>The components around the parts, or null when there is none.</summary>
        public Dictionary<IKeyTaker, ComponentSpot>? Around { get; set; }

        /// <summary>False in a program with its own loop that never calls <see cref="Use"/>: a question in it is only a picture.</summary>
        public bool All => all;

        public UiScreen Screen => screen;

        public bool Several => several;

        public bool NamesKeys => namesKeys;
    }

    [ThreadStatic] private static Meeting? _meeting;
    [ThreadStatic] private static bool _isStill;
    [ThreadStatic] private static int _active;

    private List<IKeyTaker> _takers = [];
    private List<ILevelView> _views = [];
    private readonly List<SplitSizes> _splits = []; // of every page that this window has shown
    private IKeyTaker? _focus;
    private bool _handsOut, _several;
    private volatile int _handing; // the thread that gives a key to a part, or 0

    /// <summary>Every component says that it is in the picture that is drawn now. So a part is found in every pane, stack and column.</summary>
    internal static void Meet(UiComponent component)
    {
        if (_meeting is not { } now) return;
        component.AppearsIn(now.Screen);
        if (component is not IKeyTaker part) return;
        if (!now.All && component is IQuestion question)
        {
            now.Sleeps |= question.HasMenu;
            return;
        }

        if (part is ILevelView view && !Meets(view, now)) return;
        if (!now.Parts.Contains(part)) now.Parts.Add(part);
        if (now.Spot is { } spot) (now.Around ??= [])[part] = spot;
        if (now.Several && part.HasFocus) _active++;
    }

    /// <summary>A line that somebody can move is in the picture.</summary>
    internal static void Meet(SplitBorder border)
    {
        if (_meeting is not { } now) return;
        if (!now.Borders.Contains(border)) now.Borders.Add(border);
        if (now.Several && border.HasFocus) _active++;
    }

    /// <summary>
    /// What the user has made of a split with these areas. One that is made new for every picture goes on where the last one was, also when another page was
    /// shown between them. Null when nobody can move anything in this picture.
    /// </summary>
    internal static SplitSizes? Moves(SplitSizes sizes, string areas)
    {
        if (_question is not null || _isStill || _meeting is not { All: true, Screen: { _plain: false } screen } now) return null;
        if (now.Splits.Contains(sizes)) return sizes; // it is drawn once more
        if (sizes.IsNew)
        {
            sizes.IsNew = false;
            if (screen._splits.Find(one => one.Areas == areas && !now.Splits.Contains(one)) is { } known) sizes = known;
            else screen._splits.Add(sizes);
        }

        sizes.Areas = areas;
        now.Splits.Add(sizes);
        return sizes;
    }

    private static bool Meets(ILevelView view, Meeting now)
    {
        if (!TakesKeys(view)) return false;
        view.Levels.Owner = view;
        if (now.Views.Contains(view)) return true;
        int before = now.Views.FindAll(other => other.GetType() == view.GetType()).Count;
        now.Views.Add(view);
        if (!view.IsNew) return true;
        List<ILevelView> last = now.Screen._views.FindAll(other => other.GetType() == view.GetType());
        if (before >= last.Count || now.Views.Contains(last[before])) return true;
        view.Continue(last[before]);
        now.Heirs.Add((last[before], view));
        return true;
    }

    /// <summary>
    /// True when the user can move through this view in the picture that is drawn now. Everywhere else, for example in a pipe, in a text and in a
    /// <see cref="Pager"/>, it is only a picture of all that is open.
    /// </summary>
    internal static bool TakesKeys(ILevelView view)
    {
        if (_isStill || !view.HasLevels) return false;
        return _meeting is { } now && (now.All || view.HasOwnKeys);
    }

    /// <summary>True when the picture is written as normal text after every key, for a screen reader or a very simple terminal.</summary>
    internal static bool IsSpoken => _meeting is { Screen._plain: true };

    /// <summary>False when the window has no colors, so a background cannot be seen there.</summary>
    internal static bool HasColors => _meeting?.Screen._output.Colors != ColorMode.None;

    /// <summary>Draws something that stays as it is: a text for a file, or what a <see cref="Pager"/> scrolls.</summary>
    internal static T Still<T>(Func<T> draw)
    {
        bool before = _isStill;
        _isStill = true;
        try
        {
            return draw();
        }
        finally
        {
            _isStill = before;
        }
    }

    /// <summary>The window that is drawn now, or null outside of one.</summary>
    internal static UiScreen? Drawing => _meeting?.Screen;

    /// <summary>True while the last picture is written into a pipe. Nobody can press a key there, so a list or a table is only what is in it.</summary>
    [field: ThreadStatic]
    internal static bool IsForPipe { get; private set; }

    /// <summary>True while the last line of the window names the keys, or nobody has keys, so the parts do not name them.</summary>
    internal static bool NamesKeys => IsForPipe || _meeting is { NamesKeys: true };

    /// <summary>True when letters are keys of the program, so a list or a table is filtered only after "/".</summary>
    internal static bool LettersAreTaken => _meeting?.Screen._keys is { HasLetters: true };

    /// <summary>True when there are several parts, so everybody has to see which one gets the keys.</summary>
    internal static bool ShowsFocus => _meeting is { Several: true };

    /// <summary>True when everybody has to hear it, in <see cref="UI.Plain"/>.</summary>
    internal static bool SaysFocus => _meeting is { Several: true, Screen._plain: true } && UI.Plain;

    // ------------------------------------------------------------------ for frames around the parts

    /// <summary>A mark for <see cref="HasFocusSince"/>.</summary>
    internal static int FocusMark => _active;

    /// <summary>True when the part with the keys was drawn since then. Only the innermost frame hears it.</summary>
    internal static bool HasFocusSince(int mark)
    {
        if (_active == mark) return false;
        _active = mark;
        return true;
    }

    /// <summary>The number of parts that were found so far.</summary>
    internal static int Met => _meeting?.Parts.Count ?? 0;

    /// <summary>Tab goes from the top to the bottom, also when something at the top is drawn last: the parts from this number on go to another place.</summary>
    internal static void Reorder(int from, int to)
    {
        if (_meeting is not { } now || to >= from || from >= now.Parts.Count) return;
        List<IKeyTaker> late = now.Parts.GetRange(from, now.Parts.Count - from);
        now.Parts.RemoveRange(from, late.Count);
        now.Parts.InsertRange(to, late);
    }

    // ------------------------------------------------------------------ the focus

    /// <summary>
    /// Gives a key to the part of the picture that has the focus: a list, a text field, a <see cref="Pager"/>, a <see cref="Section"/>, a part of your
    /// own. Tab goes to the next one. The picture is drawn again. Returns false when the key means nothing there, so the program can use it.
    /// </summary>
    public bool Use(ConsoleKeyInfo key)
    {
        if (!_handsOut)
        {
            _handsOut = true;
            if (_draw is not null) Draw(); // the questions in the picture work from now on
        }

        if (!IsUsed(key)) return false;
        Wake(); // the user sees it also when the program does not call Show again
        return true;
    }

    private bool IsUsed(ConsoleKeyInfo key)
    {
        if (ReportIn(key) is { } report)
        {
            Point(report);
            return true; // also when nothing is there, because the program cannot use such a key
        }

        _again = null;
        IKeyTaker? here = Focused();
        if ((here is not null && Hand(here, key)) || (KeyText.IsMenu(key) && OpenMenu(here)))
        {
            if (TakeAgain() is { } next) Point(next);
            return true;
        }

        if (key.Key != ConsoleKey.Tab || (key.Modifiers & ~ConsoleModifiers.Shift) != 0 || !HasTab) return false;
        // Where there are only lines that somebody can move, no part has the keys before the first one and after the last one.
        int count = _takers.Count + (_takers[0] is SplitBorder ? 1 : 0), place = here is null ? count - 1 : _takers.IndexOf(here);
        place = (place + (key.Modifiers == ConsoleModifiers.Shift ? count - 1 : 1)) % count;
        here?.HasFocus = false;
        _focus = place < _takers.Count ? _takers[place] : null;
        _focus?.HasFocus = true;
        return true;
    }

    /// <summary>Tab goes to another part.</summary>
    private bool HasTab => _several || (_takers.Count > 0 && _takers[0] is SplitBorder);

    private bool Handing(Func<bool> work)
    {
        (int before, UiScreen? works) = (_handing, _works);
        (_handing, _works) = (Environment.CurrentManagedThreadId, this);
        _drawing.Enter(); // somebody can be in the middle of a picture
        _drawing.Exit();
        try
        {
            return work();
        }
        finally
        {
            (_handing, _works) = (before, works);
        }
    }

    /// <summary>Gives the focus to this part, for example after Enter in a menu: <c>screen.Focus(text)</c>.</summary>
    public void Focus(IKeyTaker part)
    {
        ArgumentNullException.ThrowIfNull(part);
        part.HasFocus = true; // the next picture takes it from the other one
        Wake();
    }

    /// <summary>The part with the focus. The program can give it to another one, also between two pictures.</summary>
    private IKeyTaker? Focused()
    {
        IKeyTaker? here = null;
        foreach (IKeyTaker part in _takers)
        {
            if (part.HasFocus && (here is null || here == _focus)) here = part;
        }

        return here;
    }

    /// <summary>Draws and finds the parts. When the focus has changed by that, it is drawn again, because everybody has to see where it is.</summary>
    private T WithParts<T>(Func<T> draw)
    {
        (Meeting? meeting, int active) = (_meeting, _active);
        try
        {
            T picture = Meeting();
            if (Settle()) picture = Meeting();
            _seenParts = _meeting!.Parts;
            (_menu, _around, _sleeps, _hints) = (_meeting.Menu, _meeting.Around, _meeting.Sleeps, _meeting.Hints);
            return picture;
        }
        finally
        {
            (_meeting, _active) = (meeting, active);
        }

        T Meeting()
        {
            (_meeting, _active) = (new Meeting(this, _handsOut, _several, _keys is { IsShown: true }), 0);
            T picture = draw();
            _meeting.Parts.AddRange(_meeting.Borders);
            return picture;
        }
    }

    /// <summary>Exactly one of the parts has the focus. Returns true when another picture is needed.</summary>
    private bool Settle()
    {
        List<IKeyTaker> found = _meeting!.Parts, before = Inherited(_meeting);
        int own = found.Count - _meeting.Borders.Count; // a line gets the focus only from Tab
        bool several = found.Count > 1 && own > 0, changed = several != _several;
        int place = _focus is null ? 0 : Math.Max(0, before.IndexOf(_focus));
        foreach (IKeyTaker part in before)
        {
            if (part.HasFocus && !found.Contains(part)) part.HasFocus = false;
        }

        (_takers, _several) = (found, several);
        // What stands now in the place of the old one is its successor.
        _focus = Focused() ?? (own == 0 ? null : found[Math.Min(place, own - 1)]);
        foreach (IKeyTaker part in found)
        {
            if (part.HasFocus == (part == _focus) && before.Contains(part)) continue;
            part.HasFocus = part == _focus;
            changed = true;
        }

        return changed;
    }

    /// <summary>The parts of the last picture. A view that was made new stands there already in the place of the old one.</summary>
    private List<IKeyTaker> Inherited(Meeting now)
    {
        _views = now.Views;
        if (now.Heirs.Count == 0) return _takers;
        List<IKeyTaker> before = [.. _takers]; // another thread can look at the parts now
        foreach ((ILevelView old, ILevelView heir) in now.Heirs)
        {
            if (now.Parts.Contains(old) || before.IndexOf(old) is not (>= 0 and var place))
            {
                heir.HasFocus = false;
                continue;
            }

            before[place] = heir;
            if (_focus == old) _focus = heir;
            old.HasFocus = false;
        }

        return before;
    }

    private static void PrintForPipe(Func<UiComponent> draw)
    {
        bool before = IsForPipe;
        IsForPipe = true;
        try
        {
            UI.Print(draw());
        }
        finally
        {
            IsForPipe = before;
        }
    }

    /// <summary>Goes on with what the questions in the picture load beside the keys. True while it is not finished.</summary>
    private bool Load()
    {
        bool works = false;
        foreach (IKeyTaker part in _takers) works |= part is IQuestion { Stage: PromptStage.Open } question && question.Proceed(now: false);
        return works;
    }
}
