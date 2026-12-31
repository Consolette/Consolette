using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Ctrl+C for work that ends in its own way, when somebody at the other end of a connection presses it. There it is a key and no signal of the
/// system. The end of the connection does the same.
/// </summary>
internal sealed class RemoteStop : IDisposable
{
    private readonly StreamKeys? _keys; // null: nobody can press it here
    private readonly CancellationTokenSource _stop;
    private readonly bool _goesOn;
    private volatile bool _pressed;

    private RemoteStop(StreamKeys? keys, CancellationTokenSource stop, bool goesOn)
    {
        (_keys, _stop, _goesOn) = (keys, stop, goesOn);
        keys?.Listen(Press);
    }

    /// <summary>The key cancels <paramref name="stop"/> until the result is disposed. Null: the work runs for the console of the program.</summary>
    /// <remarks>
    /// What runs in a terminal in memory has other keys, so nothing ends it. A program can keep the picture for everybody, and the person who goes
    /// away while it is made must not leave a half of it to the others.
    /// </remarks>
    /// <param name="stop">Ends the work.</param>
    /// <param name="goesOn">The program goes on after the work. False: after the key the program ends too.</param>
    public static RemoteStop? For(CancellationTokenSource stop, bool goesOn) => RemoteTerminal.Now is not { } remote ? null
        : new RemoteStop(UI.TestKeys is null && UI.Output is not MemoryScreen ? remote.Keys : null, stop, goesOn);

    private void Press()
    {
        if (_pressed)
        {
            _keys!.Forget(Press); // the second one stays there, and because nobody takes it the program ends at once
            return;
        }

        _pressed = true;
        if (!KeyTurn.IsRead(_keys!)) _keys!.DropCtrlC(); // a question or a window reads it by itself
        try
        {
            _ = _stop.CancelAsync(); // not here: the work can take its time, and more keys come
        }
        catch (ObjectDisposedException)
        {
            // The work has ended in the same moment.
        }
    }

    public void Dispose()
    {
        _keys?.Forget(Press);
        if (_pressed && !_goesOn) _keys!.GiveBack([new ConsoleKeyInfo('\x03', ConsoleKey.C, false, false, true)]);
    }
}
