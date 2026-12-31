using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The keys that a test or a film presses: <c>keys => keys.Type("Ann").Enter().Down(2).Enter()</c>. The program gets the next one each time
/// it waits for a key.
/// </summary>
public sealed class UiKeys : IInputReader
{
    /// <summary>A key, a message of the mouse, or what is between two keys: a look at the screen, or some time.</summary>
    private readonly record struct Step(ConsoleKeyInfo Key = default, Func<Recording, MouseReport>? Point = null, Action<Recording>? Look = null, TimeSpan Wait = default);

    private static readonly TimeSpan Frame = TimeSpan.FromSeconds(0.1);

    private readonly Queue<Step> _steps = new();
    private readonly MemoryOutput _screen;
    private readonly UiOutput? _outside;
    private TimeSpan _waited; // so much of the next step has passed
    private bool _hasEnded; // the program
    private ExceptionDispatchInfo? _failed;

    internal UiKeys(MemoryOutput screen, UiOutput? outside) => (_screen, _outside) = (screen, outside);

    /// <summary>Types a text.</summary>
    public UiKeys Type(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (char c in text)
        {
            ConsoleKey key = c switch
            {
                ' ' => ConsoleKey.Spacebar,
                '\r' or '\n' => ConsoleKey.Enter,
                '\t' => ConsoleKey.Tab,
                >= '0' and <= '9' => ConsoleKey.D0 + (c - '0'),
                _ when char.IsAsciiLetter(c) => ConsoleKey.A + (char.ToUpperInvariant(c) - 'A'),
                _ => ConsoleKey.None,
            };
            _steps.Enqueue(new Step(new ConsoleKeyInfo(c, key, char.IsAsciiLetterUpper(c), alt: false, control: false)));
        }

        return this;
    }

    /// <summary>Presses a key, several times if you like.</summary>
    public UiKeys Press(ConsoleKey key, int times = 1, ConsoleModifiers with = ConsoleModifiers.None)
    {
        char typed = key switch
        {
            ConsoleKey.Enter => '\r',
            ConsoleKey.Escape => '\x1b',
            ConsoleKey.Backspace => '\b',
            ConsoleKey.Tab => '\t',
            ConsoleKey.Spacebar => ' ',
            >= ConsoleKey.A and <= ConsoleKey.Z when with.HasFlag(ConsoleModifiers.Control) => (char)(key - ConsoleKey.A + 1),
            >= ConsoleKey.A and <= ConsoleKey.Z => (char)(key - ConsoleKey.A + (with.HasFlag(ConsoleModifiers.Shift) ? 'A' : 'a')),
            >= ConsoleKey.D0 and <= ConsoleKey.D9 => (char)(key - ConsoleKey.D0 + '0'),
            _ => '\0',
        };
        var info = new ConsoleKeyInfo(typed, key, with.HasFlag(ConsoleModifiers.Shift), with.HasFlag(ConsoleModifiers.Alt), with.HasFlag(ConsoleModifiers.Control));
        for (int i = 0; i < times; i++) _steps.Enqueue(new Step(info));
        return this;
    }

    /// <summary>Presses Enter.</summary>
    public UiKeys Enter() => Press(ConsoleKey.Enter);

    /// <summary>Presses Escape.</summary>
    public UiKeys Escape() => Press(ConsoleKey.Escape);

    /// <summary>Presses the space bar.</summary>
    public UiKeys Space() => Press(ConsoleKey.Spacebar);

    /// <summary>Presses Tab.</summary>
    public UiKeys Tab(int times = 1) => Press(ConsoleKey.Tab, times);

    /// <summary>Presses Backspace.</summary>
    public UiKeys Backspace(int times = 1) => Press(ConsoleKey.Backspace, times);

    /// <summary>Presses the arrow up.</summary>
    public UiKeys Up(int times = 1) => Press(ConsoleKey.UpArrow, times);

    /// <summary>Presses the arrow down.</summary>
    public UiKeys Down(int times = 1) => Press(ConsoleKey.DownArrow, times);

    /// <summary>Presses the arrow to the left.</summary>
    public UiKeys Left(int times = 1) => Press(ConsoleKey.LeftArrow, times);

    /// <summary>Presses the arrow to the right.</summary>
    public UiKeys Right(int times = 1) => Press(ConsoleKey.RightArrow, times);

    /// <summary>
    /// Clicks on this text, in a window with <see cref="UiScreen.Mouse"/>: <c>keys.Click("Save")</c>. The first place from the top that shows it is
    /// taken. When it is not there, the test ends with a message that shows the window.
    /// </summary>
    public UiKeys Click(string text, int times = 1)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        // The second click hits the same place, also when the first one has changed the window.
        (int Column, int Row)? place = null;
        return Point(times, window => (place ??= Find(window, text)) is var (column, row) ? new MouseReport(MouseAction.Press, column, row) : default);
    }

    /// <summary>Clicks on a place of the window. Column and row are counted from 0.</summary>
    public UiKeys Click(int column, int row, int times = 1) => Point(times, _ => new MouseReport(MouseAction.Press, column, row));

    /// <summary>Clicks with the right button on this text, for a menu: <c>keys.RightClick("api-1").Click("Restart")</c>.</summary>
    public UiKeys RightClick(string text) => At(text, MouseAction.Menu);

    /// <summary>Clicks with the right button on a place of the window. Column and row are counted from 0.</summary>
    public UiKeys RightClick(int column, int row) => Point(1, _ => new MouseReport(MouseAction.Menu, column, row));

    /// <summary>Moves the pointer to this text without a click: <c>keys.RightClick("api-1").Point("Restart").Enter()</c>.</summary>
    public UiKeys Point(string text) => At(text, MouseAction.Move);

    /// <summary>Moves the pointer to a place of the window without a click. Column and row are counted from 0.</summary>
    public UiKeys Point(int column, int row) => Point(1, _ => new MouseReport(MouseAction.Move, column, row));

    private UiKeys At(string text, MouseAction action)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        return Point(1, window => Find(window, text) is var (column, row) ? new MouseReport(action, column, row) : default);
    }

    /// <summary>
    /// Marks a typed text or rows of a table with the mouse, in a window with <see cref="UiScreen.Mouse"/>: <c>keys.Drag("first word", "last word")</c>. The
    /// button goes down on the first letter of <paramref name="from"/> and up on the last one of <paramref name="to"/>.
    /// </summary>
    public UiKeys Drag(string from, string to)
    {
        ArgumentException.ThrowIfNullOrEmpty(from);
        ArgumentException.ThrowIfNullOrEmpty(to);
        ((int Column, int Row) From, (int Column, int Row) To)? way = null; // as it was when the button went down
        return Drag(window => way ??= (Find(window, from), Find(window, to) is var (column, row) ? (column + Math.Max(1, CharacterWidth.Width(to)) - 1, row) : default));
    }

    /// <summary>Moves the mouse with its button down from one place of the window to another one. Columns and rows are counted from 0.</summary>
    public UiKeys Drag(int column, int row, int toColumn, int toRow) => Drag(_ => ((column, row), (toColumn, toRow)));

    private UiKeys Drag(Func<Recording, ((int Column, int Row) From, (int Column, int Row) To)> way)
    {
        const int Moves = 4; // between the press and the end, so that the program sees places on the way
        for (int i = 0; i <= Moves + 1; i++)
        {
            int moves = Math.Min(i, Moves);
            MouseAction action = i == 0 ? MouseAction.Press : i <= Moves ? MouseAction.Drag : MouseAction.Release;
            Point(1, window => way(window) is var (from, to)
                ? new MouseReport(action, from.Column + (to.Column - from.Column) * moves / Moves, from.Row + (to.Row - from.Row) * moves / Moves) : default);
        }

        return this;
    }

    /// <summary>The first place from the top that shows this text.</summary>
    internal (int Column, int Row) Find(Recording window, string text)
    {
        string[] rows = window.Text.Split('\n');
        int row = Array.FindIndex(rows, line => line.Contains(text, StringComparison.Ordinal));
        if (row < 0) Fail(new InvalidOperationException($"Cannot click on \"{text}\", it is not on the screen.{Shown(window)}"));
        return (CharacterWidth.Width(rows[row][..rows[row].IndexOf(text, StringComparison.Ordinal)]), row);
    }

    /// <summary>Turns the wheel over a place of the window, down with a number above 0 and up with one below.</summary>
    public UiKeys Wheel(int column, int row, int steps = 1) =>
        Point(Math.Abs(steps), _ => new MouseReport(steps < 0 ? MouseAction.WheelUp : MouseAction.WheelDown, column, row));

    /// <summary>One message of the mouse, several times if you like. The window says where.</summary>
    internal UiKeys Point(int times, Func<Recording, MouseReport> where)
    {
        for (int i = 0; i < times; i++) _steps.Enqueue(new Step(Point: where));
        return this;
    }

    /// <summary>
    /// Waits before the next key, as a person does: clocks go on, short messages go away, and a time limit can end. In a test this time passes at once, in a
    /// film it takes as long as it says, so the work of other threads is in it too.
    /// </summary>
    public UiKeys Wait(double seconds)
    {
        if (seconds > 0) _steps.Enqueue(new Step(Wait: TimeSpan.FromSeconds(seconds)));
        return this;
    }

    /// <summary>Looks at the window at this moment, for a check between two keys.</summary>
    public UiKeys Look(Action<Recording> look)
    {
        ArgumentNullException.ThrowIfNull(look);
        _steps.Enqueue(new Step(Look: look));
        return this;
    }

    /// <summary>Checks that the window shows this text at this moment. If not, the test ends with a message that shows the window.</summary>
    public UiKeys See(string text) => Look(window =>
    {
        if (!window.Contains(text)) throw new InvalidOperationException($"\"{text}\" is not on the screen.{Shown(window)}");
    });

    private string Name => _screen.IsTest ? "the test" : "the film";

    /// <summary>The next key for the program.</summary>
    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        do cancellationToken.ThrowIfCancellationRequested();
        while (LetTimePass()); // who asks for a key does not look at the time

        if (_steps.Count == 0) Fail(new InvalidOperationException($"The program waits for a key, but {Name} has no more keys.{Shown(_screen.Window())}"));
        Step step = _steps.Dequeue();
        key = step.Point is { } point ? point(_screen.Window()).ToKey() : step.Key;
        _screen.BeforeKey(key);
        return true;
    }

    /// <summary>
    /// Lets the time of a <see cref="Wait"/> pass, but not much more than <paramref name="most"/>. True when some of it has passed: then the program looks
    /// what is different, and asks again. False when a key comes next.
    /// </summary>
    internal bool LetTimePass(TimeSpan? most = null)
    {
        LookNow();
        if (!_steps.TryPeek(out Step step) || step.Wait == default) return false;
        long rest = (step.Wait - _waited).Ticks;
        if (most is { } limit) rest = Math.Min(rest, Math.Max(limit.Ticks, step.Wait.Ticks / 1000)); // nobody looks at more than a thousand pictures
        _waited += _screen.IsTest || _hasEnded ? Pass(TimeSpan.FromTicks(rest)) : Work(TimeSpan.FromTicks(rest));
        if (_waited < step.Wait) return true;
        _waited = default;
        _steps.Dequeue();
        return true;
    }

    /// <summary>
    /// Nobody presses a key any more, so the time limit of a question is over at once and the test does not wait for it. False when there
    /// still is a key.
    /// </summary>
    internal bool LetTimeEnd(TimeSpan left)
    {
        LookNow();
        if (_steps.Count > 0) return false;
        Pass(left);
        return true;
    }

    /// <summary>
    /// Nobody knows what the threads of a program do and how long that takes, so a film really waits for them. It shows what moves meanwhile, so only a part of
    /// the time passes here. The result is how much it was.
    /// </summary>
    private static TimeSpan Work(TimeSpan time)
    {
        long began = Stopwatch.GetTimestamp();
        Thread.Sleep(time > Frame ? Frame : TimeSpan.FromMilliseconds(Math.Ceiling(time.TotalMilliseconds)));
        return Stopwatch.GetElapsedTime(began);
    }

    /// <summary>Lets the time pass at once. In a film only a part of it, as above.</summary>
    private TimeSpan Pass(TimeSpan time)
    {
        if (!_screen.IsTest && time > Frame) time = Frame;
        try
        {
            _screen.Pass(time);
        }
        catch (Exception e)
        {
            Fail(e); // of a timer: outside of a test nobody could catch it, and it would end the program
        }

        return time;
    }

    /// <summary>Does the looks that stand before the next key.</summary>
    internal void LookNow()
    {
        _failed?.Throw();
        _screen.Tick();
        while (_steps.TryPeek(out var step) && step.Look is { } look)
        {
            _steps.Dequeue();
            // What a test writes here belongs to the test, not to the program.
            try
            {
                UI.With(_outside, () => look(_screen.Window()));
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }
    }

    // A program may catch every error and go on, as UiApp does. The test fails with this one all the same.
    [DoesNotReturn]
    private void Fail(Exception e)
    {
        _failed = ExceptionDispatchInfo.Capture(e);
        _failed.Throw();
    }

    /// <summary>Says when the program ended although the test still has keys for it.</summary>
    internal void End()
    {
        _screen.Stop();
        _hasEnded = true;
        while (LetTimePass())
        {
            // The program does not see it any more, but a film goes on.
        }

        if (_steps.Count > 0)
            throw new InvalidOperationException($"The program ended, but {Name} has {_steps.Count} more {(_steps.Count == 1 ? "key" : "keys")} for it.{Shown(_screen.All())}");
    }

    private static string Shown(Recording window) => $" The screen shows:\n\n{(window.Height == 0 ? "(nothing)" : window.Text)}\n";
}
