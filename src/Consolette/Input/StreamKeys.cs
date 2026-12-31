using Consolette.Rendering;

namespace Consolette;

/// <summary>Keys that come as bytes over a connection, in the way that every terminal sends them.</summary>
/// <param name="stream">Has the bytes. Null: somebody brings them with <see cref="Take"/>.</param>
internal sealed class StreamKeys(Stream? stream = null) : IKeySource
{
    private const int Moment = 200; // whoever looks for keys does it more often, also when it draws in between

    /// <summary>So many keys can wait. Whoever sends more while the program works has to wait until some of them are read.</summary>
    private const int Most = 1_000_000;

    // What a browser says when somebody copies or cuts with its keys or its menu. No terminal has these keys.
    private static readonly ConsoleKeyInfo Copies = new('\0', ConsoleKey.CrSel, false, false, false), Cuts = new('\0', ConsoleKey.ExSel, false, false, false);

    private readonly KeyDecoder _keys = new();
    private readonly object _gate = new(); // others wait with it until a key comes, and a Lock cannot do that
    private Action? _stopped;
    private Timer? _again;
    private bool _reads, _ended, _isNew;
    private bool _saidEnd; // a question has begun after the last key
    private long _lookedAt = -Moment;

    /// <summary>A part of a text is marked, and the keys are for it. Then Ctrl+C copies it and ends nothing.</summary>
    public bool IsForText { get; set; }

    /// <summary>True while a window at the other end wants clicks.</summary>
    public bool TellsMouse
    {
        set { lock (_gate) _keys.TellsMouse = value; }
    }

    /// <summary>True when so many keys wait that no more should be brought.</summary>
    public bool IsFull
    {
        get { lock (_gate) return _keys.Count >= Most && !_ended; }
    }

    /// <summary>True when no more keys come.</summary>
    public bool HasEnded
    {
        get { lock (_gate) return _ended; }
    }

    /// <summary>True when somebody has pressed Ctrl+C, and no question, no window and no command is there that could take it.</summary>
    public bool WantsEnd
    {
        get { lock (_gate) return _stopped is null && _keys.CtrlC > 0 && !KeyTurn.IsRead(this); }
    }

    /// <summary>
    /// A question or a window begins. When no more keys come, it is cancelled, as after Ctrl+C. A program can catch that and ask again, for example in a
    /// loop around its menu, and would do it for ever. So the next one hears that nobody is there.
    /// </summary>
    public void Begin()
    {
        lock (_gate)
        {
            if (!_ended || _keys.HasKey) return;
            if (_saidEnd) throw new TerminalGoneException();
            _saidEnd = true;
        }
    }

    public bool PeekKey()
    {
        lock (_gate)
        {
            Start();
            _keys.Pause();
            _lookedAt = Environment.TickCount64;
            return _keys.HasKey || _ended;
        }
    }

    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        key = default;
        while (!PeekKey())
        {
            if (cancellationToken.IsCancellationRequested) return false;
            Wait(16);
        }

        lock (_gate)
        {
            if (!_keys.HasKey) return false; // the connection has ended
            key = _keys.Next();
            // Only now it is known whether a text is marked. Without one it is no key, or a Ctrl+C that nobody has pressed would end the program.
            if (key == Copies) key = IsForText ? new ConsoleKeyInfo('\x03', ConsoleKey.C, false, false, true) : default;
            else if (key == Cuts) key = IsForText ? new ConsoleKeyInfo('\x18', ConsoleKey.X, false, false, true) : default;
            return true;
        }
    }

    /// <summary>Takes a key for something that moves. Ctrl+C is not for it: it stays there for whoever ends the work.</summary>
    public bool TryReadNow(out ConsoleKeyInfo key)
    {
        lock (_gate)
        {
            key = default;
            Start();
            _keys.Pause();
            if (!_keys.HasKey || _keys.CtrlC > 0) return false;
            key = _keys.Next();
            if (key == Copies || key == Cuts) key = default;
            return key != default;
        }
    }

    /// <summary>Ends as soon as something new comes. Keys that somebody else has to read do not end it again and again.</summary>
    public void Wait(int milliseconds)
    {
        lock (_gate)
        {
            if (!_isNew) Monitor.Wait(_gate, milliseconds);
            _isNew = false;
        }
    }

    /// <summary>Takes the second sign of a line end that has two, when it is there already.</summary>
    public void DropLineFeed()
    {
        lock (_gate)
        {
            if (_keys.NextIs('\n')) _keys.Next();
        }
    }

    /// <summary>
    /// Calls <paramref name="stopped"/> when the connection ends, and when somebody presses Ctrl+C while nobody looks for keys. Who looks for them gets it in
    /// its turn, because it can copy a marked text. A connection that ends with keys that nobody has read yet calls nothing: these keys still have
    /// something to say.
    /// </summary>
    public void Listen(Action stopped)
    {
        lock (_gate)
        {
            _stopped += stopped;
            Start();
        }

        Tell();
    }

    /// <summary>Ends <see cref="Listen"/>.</summary>
    public void Forget(Action stopped)
    {
        lock (_gate) _stopped -= stopped;
    }

    /// <summary>The Ctrl+C has ended a window, so the next question does not get it.</summary>
    public void DropCtrlC()
    {
        lock (_gate) _keys.DropCtrlC();
    }

    public void GiveBack(IReadOnlyList<ConsoleKeyInfo> early)
    {
        lock (_gate) _keys.PutBack(early);
    }

    /// <summary>Takes the next bytes. <paramref name="whole"/>: no key goes on behind them, so an Esc at the end is the key Esc and waits for nothing.</summary>
    public void Take(ReadOnlySpan<byte> bytes, bool whole)
    {
        lock (_gate)
        {
            if (_ended) return;
            _keys.Add(bytes);
            if (whole) _keys.Finish();
            _isNew = true;
            Monitor.PulseAll(_gate);
        }

        Tell();
    }

    /// <summary>Somebody copies or cuts with the keys or the menu of a browser. It waits behind the other keys, which can mark a text or replace it.</summary>
    public void Copy(bool cuts)
    {
        lock (_gate)
        {
            if (_ended) return;
            _keys.Add(cuts ? Cuts : Copies);
            _isNew = true;
            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>No more keys come. What nobody has read yet can still be read.</summary>
    public void End()
    {
        lock (_gate)
        {
            _keys.Finish();
            _ended = _isNew = true;
            Monitor.PulseAll(_gate);
        }

        Tell();
    }

    private void Start()
    {
        if (_reads || stream is null) return;
        _reads = true;
        _ = Task.Run(() => Read(stream));
    }

    private void Tell()
    {
        Action? stopped;
        lock (_gate)
        {
            if (_stopped is null) return;
            if (!_ended || _keys.HasKey)
            {
                int pressed = _keys.CtrlC;
                if (pressed == 0 || (pressed == 1 && IsForText)) return;
                if (Environment.TickCount64 - _lookedAt < Moment)
                {
                    _again ??= new Timer(_ => Tell());
                    _again.Change(Moment, Timeout.Infinite);
                    return;
                }
            }

            stopped = _stopped;
        }

        stopped();
    }

    private async Task Read(Stream from)
    {
        var buffer = new byte[1024];
        try
        {
            while (await from.ReadAsync(buffer).ConfigureAwait(false) is > 0 and var count)
            {
                Take(buffer.AsSpan(0, count), whole: false);
                while (IsFull) await Task.Delay(50).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // A connection that breaks is one that has ended.
        }

        End();
    }
}
