namespace Consolette;

// A pasted text in a window. It is a text and never a key, as in every question: the field with the focus gets it, and no letter of it is a command.
public sealed partial class UiScreen
{
    private PasteReader? _pastes; // reads the keys, when they come from a terminal
    private bool _marks; // this window has asked the terminal for marks around a pasted text
    private KeyBurst.State _burst; // what is known about the last key

    /// <summary>True when the terminal puts its marks around a pasted text as long as this window is open.</summary>
    internal bool MarksPastes => _marks || _outer is { MarksPastes: true };

    /// <summary>More letters of a pasted text are there already. Nobody needs a picture before the last one.</summary>
    private bool IsInPaste => _burst.Paste != 0 && _pastes!.PeekKey();

    /// <summary>
    /// An answer of the terminal, the mark before a pasted text, or a code that means nothing. Who waits for a key goes on waiting. Only the mark behind a pasted
    /// text goes to everybody, because now all of it is known.
    /// </summary>
    private bool IsNoKey => _pressed && _key == default && _pastes is not { EndsPaste: true };

    /// <summary>From now on the window reads the keys of this terminal. A window that never does it leaves the terminal as it is.</summary>
    private PasteReader ReadPastes(IKeySource keys)
    {
        if (!MarksPastes)
        {
            lock (_gate)
            {
                _marks = true;
                if (_open) WriteCodes(PasteReader.On);
            }
        }

        return new PasteReader(keys);
    }

    /// <summary>Reads one key and what is known about it.</summary>
    private bool Read(out ConsoleKeyInfo key)
    {
        if (_pastes is not { } keys) return _reader!.TryReadKey(out key, Stopped);
        bool pressed = keys.TryReadKey(out key, Stopped);
        keys.ReturnRest(); // what looked like a mark and was none belongs to whoever asks next, for example a question
        _burst = pressed ? _burst.Next(keys.More, keys.Paste) : default;
        return pressed;
    }

    /// <summary>Gives a key to a part. When it belongs to a pasted text the part knows it. A part without a text does not get the letters.</summary>
    private bool Hand(IKeyTaker part, ConsoleKeyInfo key)
    {
        KeyBurst.State burst = key == _key ? _burst : default;
        if (burst.Paste != 0 && part is not (IQuestion or { IsTyping: true })) return false;
        // While a part changes by a key no other thread draws it. Their pictures come right after it.
        return Handing(() => KeyBurst.Tell(burst, () => part.TakeKey(key)));
    }

    // ------------------------------------------------------------------ programs that read the keys themselves

    /// <summary>What is known about a key that a program has read and gives to a component itself, on whatever thread.</summary>
    private static KeyBurst.State BurstOf(ConsoleKeyInfo key) =>
        Front(GuideOutput.Without(UI.Output)) is Output { Screen: { } screen } && key == screen._key ? screen._burst : default;

    /// <summary>True for a letter of a pasted text. Where letters are commands it does nothing.</summary>
    internal static bool IsPasted(ConsoleKeyInfo key) => KeyBurst.IsPasted || BurstOf(key).Paste != 0;

    /// <summary>A component gets a key from the program and knows when it belongs to a pasted text.</summary>
    internal static T Give<T>(ConsoleKeyInfo key, Func<T> use) => BurstOf(key) is { Paste: not 0 } burst ? KeyBurst.Tell(burst, use) : use();
}
