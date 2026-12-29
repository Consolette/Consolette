namespace Consolette;

/// <summary>Keys that come as bytes over a connection, in the way that every terminal sends them.</summary>
internal sealed class StreamKeys(Stream stream) : IKeySource
{
    private readonly KeyDecoder _keys = new();
    private readonly Lock _gate = new();
    private Action? _stopped;
    private bool _reads, _ended;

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
    /// Calls <paramref name="stopped"/> as soon as somebody presses Ctrl+C or the connection ends, also when nobody waits for a key. A connection that
    /// ends with keys that nobody has read yet calls nothing: these keys still have something to say.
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
        lock (_gate) stopped = _keys.HasCtrlC || (_ended && !_keys.HasKey) ? _stopped : null;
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
