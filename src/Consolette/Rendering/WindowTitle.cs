using System.Runtime.InteropServices;

namespace Consolette.Rendering;

/// <summary>
/// The title that a program gives to the window of its terminal. The old one comes back at the end of the program, also after Ctrl+C, "kill" and an error,
/// and while Ctrl+Z shows the shell.
/// </summary>
/// <param name="window">The terminal.</param>
/// <param name="isConsole">The one of this program. At the other end of a connection the title goes with the connection.</param>
internal sealed class WindowTitle(Func<UiOutput> window, bool isConsole = false)
{
    private const int MostBytes = 1000; // no tab shows more, and some terminals throw a longer code away
    private const int MostWait = 1000; // on a full computer a thread that has just written can need longer than a quarter of a second for its next step

    /// <summary>Who cannot keep the old title shows the usual one of the window for an empty title.</summary>
    private const string Keep = "\e[22;0t", GiveBack = "\e]0;\a\e[23;0t";

    /// <summary>A title can change with every file of the work, and nobody can read that.</summary>
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(100);

    /// <summary>Most programs end after a signal. Who is still there after this time goes on, and so does the title.</summary>
    private static readonly TimeSpan Doubt = TimeSpan.FromSeconds(1);

    private static WindowTitle? _console;

    private readonly Lock _gate = new();
    private string? _text, _shown; // what the program wants, and what the window shows of it
    private string? _before; // the old one, on Windows
    private ITimer? _wait; // until then nothing is written
    private (long From, TimeSpan For) _waits; // on a busy computer the timer rings late
    private int _listens;
    private bool _isAsleep, _isOver;

    /// <summary>The one for the console, whichever way leads to it.</summary>
    public static WindowTitle OfConsole
    {
        get
        {
            if (Volatile.Read(ref _console) is { } there) return there;
            var made = new WindowTitle(static () => UiOutput.Console.IsInteractive ? UiOutput.Console : UiOutput.Error, isConsole: true);
            return Interlocked.CompareExchange(ref _console, made, null) ?? made;
        }
    }

    /// <summary>The title of the program. Null: the window has its old one.</summary>
    public string? Text
    {
        get
        {
            lock (_gate) return _text;
        }
        set
        {
            string text = ScreenText.OneLine(value, MostBytes);
            if (text.Length > 0) Listen();
            lock (_gate)
            {
                _text = text.Length > 0 ? text : null;
                if (_text is null) Leave();
                else if (_wait is null || window().Clock.GetElapsedTime(_waits.From) >= _waits.For) Show();
            }
        }
    }

    /// <summary>Another program had the terminal and may have changed the title.</summary>
    public void Again()
    {
        lock (_gate)
        {
            if (_shown is null) return;
            _shown = string.Empty;
            Show();
        }
    }

    private void Show()
    {
        if (_isOver || _isAsleep || _text is null || _text == _shown) return;
        if (isConsole && OperatingSystem.IsWindows())
        {
            if (_shown is null) _before = Console.Title;
            Console.Title = _text;
        }
        else
        {
            window().WriteCodes($"{(_shown is null ? Keep : string.Empty)}\e]0;{_text}\a", unseen: true);
        }

        _shown = _text;
        Wait(Pause);
    }

    private void Leave()
    {
        if (_shown is null) return;
        _shown = null;
        if (isConsole && OperatingSystem.IsWindows()) Console.Title = _before ?? string.Empty;
        else window().WriteCodes(GiveBack, unseen: true);
    }

    private void Wait(TimeSpan time)
    {
        TimeProvider clock = window().Clock;
        _wait?.Dispose();
        _waits = (clock.GetTimestamp(), time);
        _wait = clock.CreateTimer(static me => ((WindowTitle)me!).GoOn(), this, time, Timeout.InfiniteTimeSpan);
    }

    private void GoOn()
    {
        lock (_gate)
        {
            _wait?.Dispose();
            _wait = null;
            Show();
        }
    }

    // ------------------------------------------------------------------ the end

    private void Listen()
    {
        if (!isConsole || Interlocked.Exchange(ref _listens, 1) != 0) return;
        Action<PosixSignalContext> signal = _ => End(isOver: false); // the program can still say that it goes on
        _ = new LastMoment(() => End(isOver: true), signal).On(PosixSignal.SIGINT, signal);
        _ = new ShellStop(() => Sleep(true), () => Sleep(false), isGuest: true);
    }

    internal void End(bool isOver)
    {
        if (!_gate.TryEnter(MostWait)) return; // another thread writes, and the terminal takes nothing
        try
        {
            _isOver = isOver;
            Leave();
            if (!isOver) Wait(Doubt);
        }
        finally
        {
            _gate.Exit();
        }
    }

    private void Sleep(bool isAsleep)
    {
        lock (_gate)
        {
            _isAsleep = isAsleep;
            if (isAsleep) Leave();
            else Show();
        }
    }
}
