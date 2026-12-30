namespace Consolette;

/// <summary>Keys that come as bytes over a connection, in the way that every terminal sends them.</summary>
internal sealed class StreamKeys(Stream stream) : IKeySource
{
    private const int Moment = 200; // whoever looks for keys does it more often, also when it draws in between

    private readonly KeyDecoder _keys = new();
    private readonly Lock _gate = new();
    private Action? _stopped;
    private Timer? _again;
    private bool _reads, _ended;
    private long _lookedAt = -Moment;

    /// <summary>A part of a text is marked, and the keys are for it. Then Ctrl+C copies it and ends nothing.</summary>
    public bool IsForText { get; set; }

    /// <summary>True while a window at the other end wants clicks.</summary>
    public bool TellsMouse
    {
        set { lock (_gate) _keys.TellsMouse = value; }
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
            Thread.Sleep(5);
        }

        lock (_gate)
        {
            if (!_keys.HasKey) return false; // the connection has ended
            key = _keys.Next();
            return true;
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

    private void Start()
    {
        if (_reads) return;
        _reads = true;
        _ = Task.Run(Read);
    }

    private void Tell()
    {
        Action? stopped;
        lock (_gate)
        {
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

        stopped?.Invoke();
    }

    public void GiveBack(IReadOnlyList<ConsoleKeyInfo> early)
    {
        lock (_gate) _keys.PutBack(early);
    }

    private async Task Read()
    {
        var buffer = new byte[1024];
        try
        {
            while (await stream.ReadAsync(buffer).ConfigureAwait(false) is > 0 and var count)
            {
                lock (_gate) _keys.Add(buffer.AsSpan(0, count));
                Tell();
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException)
        {
            // A connection that breaks is one that has ended.
        }

        lock (_gate)
        {
            _keys.Finish();
            _ended = true;
        }

        Tell();
    }
}
