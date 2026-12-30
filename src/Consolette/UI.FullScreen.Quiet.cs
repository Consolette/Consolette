namespace Consolette;

// What the user types waits for the program. The terminal shows it as long as nobody reads it, and in a window it would destroy the picture.
public sealed partial class UiScreen
{
    private readonly bool _hidesKeys; // the keys come from the terminal of this program
    private bool _hasShown; // the terminal has shown keys for a moment, so they can stand in the picture

    /// <summary>
    /// For every program that is started .NET makes the terminal as it was before, because that program could ask something. So the window looks again
    /// and again. It does not wait for somebody who writes to the terminal, or the looks of a clock would pile up behind a terminal that stands still.
    /// </summary>
    private void KeepQuiet()
    {
        if (!_hidesKeys || !_gate.TryEnter()) return;
        try
        {
            if (_open && QuietKeys.Keep()) _hasShown = true;
        }
        finally
        {
            _gate.Exit();
        }
    }

    /// <summary>Looks for a key. When the terminal has shown it, the whole picture is drawn again.</summary>
    private bool Waits(IKeySource keys)
    {
        bool waits = keys.PeekKey();
        if (!_hasShown) return waits;
        lock (_gate) (_hasShown, _dirty) = (false, _dirty || waits);
        return waits;
    }
}
