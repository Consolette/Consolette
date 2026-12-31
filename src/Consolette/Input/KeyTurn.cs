using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// The right to read the keys of a terminal. At any time exactly one question or window has it: the one on top. Others wait in the
/// order in which they came. What is asked inside a question, by a key of the program or while an answer is checked, goes on top of
/// that question, or both would wait for each other for ever. On a window everybody can ask, one after the other.
/// </summary>
internal sealed class KeyTurn : IDisposable
{
    /// <summary>One terminal. It is also the lock for everything here.</summary>
    private sealed class Desk
    {
        public KeyTurn? Top;
        public readonly List<KeyTurn> Waiting = [];
    }

    private const int Pause = 50;
    private const int Echo = 300; // for so long Ctrl+C can still be the one that has ended another program

    private static readonly Desk Console = new();
    private static readonly ConditionalWeakTable<object, Desk> Others = [];
    private static readonly AsyncLocal<KeyTurn?> Current = new();
    private static long _backAt = -Echo;

    private readonly Desk _desk;
    private readonly KeyTurn? _outer; // the question or window whose code asks this one
    private readonly bool _isWindow;
    private readonly string _name;
    private int _thread; // the one that waits, or 0
    private KeyTurn? _below;
    private int _works;
    private bool _isOpen, _isAside, _isStopped;
    private volatile bool _isWanted;
    private volatile bool _isLent; // another program has the terminal
    private volatile bool _isOver; // the code of this window has ended

    private KeyTurn(object? terminal, bool isWindow, string name, int thread)
    {
        (terminal as StreamKeys)?.Begin();
        (_desk, _isWindow, _name, _thread) = (DeskOf(terminal), isWindow, name, thread);
        _outer = Current.Value;
        while (_outer is { _isOpen: false }) _outer = _outer._outer;
        lock (_desk) _desk.Waiting.Add(this);
    }

    /// <summary>Takes the picture of this question away, because another one is asked inside it.</summary>
    public Action? Aside { get; set; }

    /// <summary>Brings it back.</summary>
    public Action? Back { get; set; }

    /// <summary>Takes the terminal back from another program, see <see cref="Lend"/>.</summary>
    public Action? TakeBack { get; set; }

    /// <summary>What has lent the terminal shows something that moves. So no other program is there now, and Ctrl+C is for this one.</summary>
    public bool IsShowing { get; set; }

    /// <summary>True for the code that runs inside of this one, and for everything that it has started.</summary>
    public bool IsHere => Current.Value is { } now && (now == this || now.IsInside(this));

    /// <summary>True when another program has the console now, and somebody else has lent it.</summary>
    public static bool IsAway => Volatile.Read(ref Console.Top) is { _isLent: true, IsHere: false };

    /// <summary>
    /// True when Ctrl+C is for another program that has the console now. When it has ended that program, it can arrive here a moment later.
    /// </summary>
    public static bool IsCtrlCForOthers => Volatile.Read(ref Console.Top) is { _isLent: true } top
        ? !top.IsShowing && !top.IsLeft
        : Environment.TickCount64 - Volatile.Read(ref _backAt) < Echo;

    /// <summary>True when the loop of this question has to call <see cref="LetOthers"/>.</summary>
    public bool IsWanted => _isWanted || _isAside;

    /// <summary>True when the keys belong to this one now.</summary>
    public bool HasKeys => Volatile.Read(ref _desk.Top) == this;

    // ------------------------------------------------------------------ to come and to go

    /// <summary>Waits until this question or window can have the keys.</summary>
    /// <param name="terminal">What gives the keys, or null for the console of the program.</param>
    /// <param name="isWindow">Others can ask on top of it at any time.</param>
    /// <param name="name">The name of the question, for the exception.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    public static KeyTurn Take(object? terminal, bool isWindow, string name, CancellationToken cancellationToken)
    {
        var turn = new KeyTurn(terminal, isWindow, name, Environment.CurrentManagedThreadId);
        try
        {
            while (!turn.Enter(Pause)) cancellationToken.ThrowIfCancellationRequested();
        }
        catch
        {
            turn.Dispose();
            throw;
        }

        turn.Begin();
        return turn;
    }

    /// <summary>
    /// Takes the keys for another program. Before that somebody answers the question that is open. Until this is disposed only the code that has
    /// called it can ask something, and what it has started.
    /// </summary>
    public static KeyTurn Lend(object? terminal)
    {
        KeyTurn turn = Take(terminal, isWindow: false, string.Empty, CancellationToken.None);
        lock (turn._desk) (turn._isLent, turn._works, turn._thread) = (true, 1, 0); // this thread can do something else before it is disposed
        return turn;
    }

    /// <summary>Gets in line for a window without blocking the thread: call <see cref="Enter"/> until it is true.</summary>
    public static KeyTurn AskForWindow(object? terminal) => new(terminal, isWindow: true, string.Empty, thread: 0);

    /// <summary>True as soon as the keys belong to this one.</summary>
    public bool Enter(int wait = 0)
    {
        lock (_desk)
        {
            if (!_isStopped && !IsNext() && wait > 0) Monitor.Wait(_desk, wait);
            if (!_isStopped && !IsNext()) return false;
            _desk.Waiting.Remove(this);
            if (_isStopped) throw PromptLoop.Quietly(_name);
            (_below, _desk.Top, _isOpen) = (_desk.Top, this, true);
            _below?.StepAside();
            return true;
        }
    }

    /// <summary>What this code asks from now on is asked inside of this one.</summary>
    public void Begin() => Current.Value = this;

    /// <summary>The code that comes now does not belong to this one any more.</summary>
    public void Leave()
    {
        if (Current.Value == this) Current.Value = _outer;
    }

    public void Dispose()
    {
        lock (_desk)
        {
            _desk.Waiting.Remove(this);
            if (_desk.Top == this) _desk.Top = _below;
            for (KeyTurn? turn = _desk.Top; _isOpen && turn is not null; turn = turn._below)
            {
                if (turn._below == this) turn._below = _below;
            }

            if (_isOpen && _isLent && _desk == Console) Volatile.Write(ref _backAt, Environment.TickCount64);
            _isOpen = false;
            Monitor.PulseAll(_desk);
        }

        Leave();
    }

    /// <summary>After Ctrl+C nobody wants to see the questions that still wait.</summary>
    public void StopWaiting()
    {
        lock (_desk)
        {
            foreach (KeyTurn turn in _desk.Waiting) turn._isStopped = true;
            Monitor.PulseAll(_desk);
        }
    }

    // ------------------------------------------------------------------ while it is open

    /// <summary>Reads a key, but only while it belongs to this one. Nobody can come on top in between.</summary>
    public bool Read(Func<bool> read)
    {
        lock (_desk) return _desk.Top == this && read();
    }

    /// <summary>
    /// Reads a key for something that moves. It gets one only when there is no question, no window and no other program. Who has lent the
    /// terminal can show something that moves too. <paramref name="terminal"/>: what gives the keys, or null for the console of the program.
    /// </summary>
    public static bool ReadWhenFree(object? terminal, Func<bool> read)
    {
        Desk desk = DeskOf(terminal);
        lock (desk) return desk.Top is null or { _isLent: true, IsHere: true } && read();
    }

    /// <summary>Waits for the end of a look that <see cref="ReadWhenFree"/> has begun. It takes no time, the limit is for a terminal that hangs.</summary>
    public static void WaitForLook(object? terminal)
    {
        Desk desk = DeskOf(terminal);
        if (Monitor.TryEnter(desk, 1000)) Monitor.Exit(desk);
    }

    /// <summary>True while a question or a window has the keys of this connection.</summary>
    public static bool IsRead(object terminal) => Others.TryGetValue(terminal, out Desk? desk) && Volatile.Read(ref desk.Top) is not null;

    private static Desk DeskOf(object? terminal) => terminal is null ? Console : Others.GetOrCreateValue(terminal);

    /// <summary>Runs code of the program for this question. What it asks goes on top, from this thread and from every other one.</summary>
    public void Work(Action code)
    {
        lock (_desk) _works++;
        try
        {
            code();
        }
        finally
        {
            EndWork();
        }
    }

    /// <summary>Lets everybody ask who was started inside of this question, and goes on after the last answer.</summary>
    public void LetOthers()
    {
        lock (_desk) _works++;
        EndWork();
    }

    private void EndWork()
    {
        EndForgotten();
        lock (_desk)
        {
            WaitForOthers();
            _works--;
            _isWanted = false;
            if (!_isAside) return;
            _isAside = false;
        }

        Back?.Invoke();
    }

    /// <summary>Somebody has lent the terminal in code that is over now, and has not taken it back: <c>UI.Pause()</c> without "using".</summary>
    public void EndForgotten()
    {
        while (Current.Value is { _isOpen: true, TakeBack: { } forgotten } turn && turn != this && turn.IsInside(this)) forgotten();
    }

    /// <summary>The code of this window is over. Waits for the questions of others that lie on it, and for their programs.</summary>
    public void End()
    {
        _isOver = true;
        EndForgotten();
        WaitForOthers();
    }

    /// <summary>The same without blocking the thread.</summary>
    public Task EndAsync()
    {
        _isOver = true;
        return WaitForOthersAsync();
    }

    /// <summary>True when the window is over in which the terminal was lent.</summary>
    private bool IsLeft
    {
        get
        {
            KeyTurn? turn = _outer;
            while (turn is { _isOver: false }) turn = turn._outer;
            return turn is not null;
        }
    }

    /// <summary>Waits until nothing lies on top any more, and nobody wants to come.</summary>
    public void WaitForOthers()
    {
        lock (_desk)
        {
            while (HasOthers) Monitor.Wait(_desk, Pause);
        }
    }

    private async Task WaitForOthersAsync()
    {
        while (true)
        {
            lock (_desk)
            {
                if (!HasOthers) return;
            }

            await Task.Delay(Pause / 3).ConfigureAwait(false);
        }
    }

    private bool HasOthers
    {
        get
        {
            if (!_isOpen) return false;
            if (_desk.Top != this) return true;
            Monitor.PulseAll(_desk);
            return _desk.Waiting.Exists(static turn => turn.MayEnter());
        }
    }

    // ------------------------------------------------------------------ who is next

    private bool IsNext()
    {
        foreach (KeyTurn turn in _desk.Waiting)
        {
            if (turn.MayEnter()) return turn == this;
        }

        return false;
    }

    private bool MayEnter()
    {
        if (_desk.Top is not { _isWindow: false } top) return true;
        if (_thread != 0 && top._thread == _thread) return true; // its loop stands still until this one is answered
        if (!IsInside(top)) return false;
        if (top._works > 0) return true;
        top._isWanted = true; // its loop lets this one in as soon as it can
        return false;
    }

    private bool IsInside(KeyTurn other)
    {
        for (KeyTurn? turn = _outer; turn is not null; turn = turn._outer)
        {
            if (turn == other) return true;
        }

        return false;
    }

    private void StepAside()
    {
        if (_isAside || Aside is null) return;
        _isAside = true;
        Aside();
    }
}
