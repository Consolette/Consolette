namespace Consolette;

// Another program gets the terminal for a while, for example an editor.
internal sealed partial class LiveStage
{
    private volatile KeyTurn? _lent; // who has given the terminal away
    private volatile LiveStage? _guest; // the stage for the code of that one
    private volatile bool _isLeft; // this was such a stage, and the terminal is not here any more
    private bool _looksLater; // something has begun to move while another program had the keys

    /// <summary>
    /// The stage for the code that asks. Who gives the terminal to another program gets a new one: for that code it is as if nothing had moved
    /// before, so it can write, ask and show something that moves.
    /// </summary>
    public LiveStage Here => _lent is { IsHere: true } && _guest is { } guest ? guest.Here : this;

    /// <summary>True for the code that writes to this stage. What others write goes to theirs.</summary>
    public bool Hears => owner is not { IsHere: false } && _lent is not { IsHere: true };

    /// <summary>
    /// Another program gets the terminal until <see cref="TakeBack"/>: nothing moves here, and what is written waits. <paramref name="turn"/> is
    /// the one of the code that has asked for it.
    /// </summary>
    public void Lend(KeyTurn turn, UiOutput output)
    {
        EndOver(now: true);
        Window window = Look(output);
        _toasts?.Hold();
        lock (_gate)
        {
            if (_parts.Count > 0) Hide(keepsLine: true);
            if (_screen is null) Open(output, window, keepsLine: true); // a window keeps what others write by itself
            _guest = new LiveStage(drawsByItself, isConsole, turn, keys) { Teller = _teller };
            _lent = turn;
            Tell(Teller?.Say(turn, default), output);
        }
    }

    /// <summary>The other program is over. What moved comes back with the next picture.</summary>
    public void TakeBack()
    {
        _guest?.Leave();
        lock (_gate)
        {
            if (_lent is { } lent) Tell(Teller?.Leave(lent), _target);
            (_lent, _guest, _startsFresh) = (null, null, true); // nobody knows where the cursor is now
            // Not after every pause: the other program can go on after it and read lines, and a look would take them away from it.
            if (_looksLater && _parts.Count > 0 && IsOurs && !IsCovered) QuietKeys.Begin();
            _looksLater = false;
            CloseWhenFree();
        }
    }

    /// <summary>
    /// A program is over that has run for somebody at the other end of a connection. What it did not end by itself gets its last picture, and
    /// nothing is drawn after it. At the console the end of the process does this.
    /// </summary>
    public void EndAll()
    {
        Rescue(ends: true);
        lock (_gate)
        {
            _over = true;
            _run?.Set();
            _run = null;
        }
    }

    private void StartFresh(int width)
    {
        if (_startsFresh) _painter.Put(UiOutput.FreshLine(width));
        _startsFresh = false;
    }

    /// <summary>What still moves here is not drawn any more. Its last line comes to the place where everybody writes.</summary>
    private void Leave()
    {
        lock (_gate)
        {
            if (_parts.Count > 0) Hide(keepsLine: false);
            WriteLast();
            Send();
            Tell(Teller?.Leave(this), _target);
            _guard?.Dispose();
            (_guard, _hidden, _isLeft) = (null, true, true);
        }
    }
}
