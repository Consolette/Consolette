namespace Consolette;

/// <summary>
/// Ctrl+C while a list runs that can take back its steps. The first one cancels all lists that run, and when they have taken back
/// what they did, the last one ends the program. The second one ends it at once. A program that handles the key by itself keeps it.
/// </summary>
internal sealed class CtrlCWatch : IDisposable
{
    private static readonly Lock Gate = new();
    private static readonly List<CtrlCWatch> Open = [];
    private static Thread? _caller; // the thread that calls all handlers of the key, after it was pressed

    private readonly CancellationToken _outside;
    private readonly CancellationTokenSource _stop;
    private readonly RemoteStop? _remote; // the list runs for somebody at the other end of a connection

    /// <param name="outside">The token of the program. When it is cancelled too, the program ends by itself.</param>
    public CtrlCWatch(CancellationToken outside)
    {
        _outside = outside;
        _stop = CancellationTokenSource.CreateLinkedTokenSource(outside);
        _remote = RemoteStop.For(_stop, goesOn: false);
        if (_remote is not null) return;
        lock (Gate)
        {
            if (Open.Count == 0) Console.CancelKeyPress += Pressed;
            Open.Add(this);
            if (_caller is not null) _stop.Cancel();
        }
    }

    public CancellationToken Token => _stop.Token;

    private static void Pressed(object? sender, ConsoleCancelEventArgs e)
    {
        if (CopyKey.Takes(e)) return;
        lock (Gate)
        {
            if (e.Cancel || e.SpecialKey != ConsoleSpecialKey.ControlC || _caller is not null || Open.Count == 0) return;
            e.Cancel = true;
            _caller = Thread.CurrentThread;
            foreach (CtrlCWatch watch in Open) _ = watch._stop.CancelAsync(); // on another thread, because the end of the list waits for this one
        }
    }

    /// <summary>The list is over. After the key the last one ends the program.</summary>
    public void Dispose()
    {
        if (_remote is not null)
        {
            _remote.Dispose();
            _stop.Dispose();
            return;
        }

        Thread? caller;
        lock (Gate)
        {
            caller = _caller;
            if (caller is null) _stop.Dispose();
            Open.Remove(this);
            if (Open.Count > 0) return;
            Console.CancelKeyPress -= Pressed;
            _caller = null;
        }

        if (caller is null) return;
        // The handler that cancels the token of the program can come after the one here.
        if (_outside is { CanBeCanceled: true, IsCancellationRequested: false }) caller.Join(TimeSpan.FromSeconds(2));
        if (!_outside.IsCancellationRequested) Environment.Exit(CommandRunner.Cancelled);
    }
}
