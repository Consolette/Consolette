namespace Consolette;

/// <summary>Keys that come as bytes over a connection, in the way that every terminal sends them.</summary>
internal sealed class StreamKeys(Stream stream) : IKeySource
{
    private readonly KeyDecoder _keys = new();
    private readonly Lock _gate = new();
    private bool _reads, _ended;

    public bool PeekKey()
    {
        lock (_gate)
        {
            if (!_reads)
            {
                _reads = true;
                _ = Task.Run(Read);
            }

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

    private async Task Read()
    {
        var buffer = new byte[1024];
        try
        {
            while (await stream.ReadAsync(buffer).ConfigureAwait(false) is > 0 and var count)
            {
                lock (_gate) _keys.Add(buffer.AsSpan(0, count));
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
    }
}
