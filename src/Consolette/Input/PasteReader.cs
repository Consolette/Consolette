using System.Diagnostics;

namespace Consolette;

/// <summary>
/// Reads the keys of a question. While <see cref="On"/> is active, the terminal puts a mark before and
/// after a pasted text. What stands between the marks comes out as keys that have a character and no name, so a pasted
/// new line, tab or Ctrl+D never does what the key would do.
/// </summary>
internal sealed class PasteReader(IKeySource keys) : IKeySource
{
    public const string On = "\x1b[?2004h", Off = "\x1b[?2004l";

    private const string Start = "[200~", End = "[201~";
    private readonly Queue<ConsoleKeyInfo> _ready = new(); // the keys of something that was no mark
    private bool _pasting, _afterReturn, _marks;
    private long _last;

    /// <summary>The number of the paste that the last key belongs to, or 0.</summary>
    public int Paste { get; private set; }

    /// <summary>The last key was the end of a paste: now all of it is known.</summary>
    public bool EndsPaste { get; private set; }

    public bool PeekKey() => _ready.Count > 0 || keys.PeekKey();

    public void Wait(int milliseconds) => keys.Wait(milliseconds);

    /// <summary>
    /// True when the next key waits already, so this one can be the beginning of a paste. A terminal that has marked one marks them all, and then
    /// keys without marks were typed, however fast they arrive.
    /// </summary>
    public bool More => (_pasting || !_marks) && PeekKey();

    /// <summary>
    /// Reads one key. The key <c>default</c> means nothing: it stands for a mark, and with <see cref="Paste"/> 0 for the end of a paste.
    /// </summary>
    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        int before = Paste;
        // An Esc among these keys is always the last one, and a mark can begin with it.
        if (!_ready.TryDequeue(out key))
        {
            if (!keys.TryReadKey(out key, cancellationToken)) return false;
            // When the second mark never comes, for example over a bad connection, the keyboard must work again.
            if (_pasting && Stopwatch.GetElapsedTime(_last).TotalSeconds > 2) Turn(false);
            _last = Stopwatch.GetTimestamp();
        }

        // A terminal sends Esc and "[" together, so they can arrive as one key with Alt.
        bool both = key is { KeyChar: '[', Modifiers: ConsoleModifiers.Alt };
        key = (key.Key == ConsoleKey.Escape || both) && ReadMark(key, both ? 1 : 0, cancellationToken) ? default : Clean(key);
        EndsPaste = before != 0 && Paste == 0;
        return true;
    }

    /// <summary>
    /// Gives back what was read and not used, first of all the <paramref name="early"/> keys. The next question gets them, a pasted text with its marks.
    /// </summary>
    public void Return(List<(ConsoleKeyInfo Key, int Paste)> early)
    {
        var back = new List<ConsoleKeyInfo>();
        int paste = 0;
        foreach ((ConsoleKeyInfo key, int from) in early)
        {
            if (paste != 0 && from != paste) PutMark(End);
            if (from != 0 && from != paste) PutMark(Start);
            paste = from;
            if (key != default) back.Add(key);
        }

        if (paste != 0 && !_pasting) PutMark(End);
        back.AddRange(_ready);
        _ready.Clear();
        if (back.Count > 0) keys.GiveBack(back);

        void PutMark(string mark)
        {
            back.Add(new ConsoleKeyInfo('\x1b', ConsoleKey.Escape, false, false, false));
            foreach (char c in mark) back.Add(new ConsoleKeyInfo(c, ConsoleKey.None, false, false, false));
        }
    }

    /// <summary>Gives back only what was read behind something that was no mark.</summary>
    public void ReturnRest()
    {
        if (_ready.Count > 0) Return([]);
    }

    /// <summary>
    /// Whoever reads the keys ends in the middle of a pasted text. Its rest has no mark at the beginning any more, so the next one, for example
    /// the shell, would take the lines for commands. Nobody gets them.
    /// </summary>
    public void DropRest()
    {
        while (_pasting && Follows(50) && TryReadKey(out _, CancellationToken.None))
        {
        }
    }

    public void GiveBack(IReadOnlyList<ConsoleKeyInfo> early) => keys.GiveBack(early);

    private bool ReadMark(ConsoleKeyInfo first, int at, CancellationToken cancellationToken)
    {
        var read = new List<ConsoleKeyInfo>();
        string mark = _pasting ? End : Start;
        while (at < mark.Length && Follows(30) && keys.TryReadKey(out ConsoleKeyInfo next, cancellationToken))
        {
            read.Add(next);
            if (next.KeyChar != mark[at]) break;
            at++;
        }

        if (at == mark.Length)
        {
            Turn(!_pasting);
            return true;
        }

        read.ForEach(_ready.Enqueue); // the first key is used at once
        return false;
    }

    private void Turn(bool pasting) => (_pasting, _afterReturn, _marks, Paste) = (pasting, false, true, pasting ? KeyBurst.NewPaste() : 0);

    /// <summary>Waits a moment for the next key.</summary>
    private bool Follows(int milliseconds)
    {
        for (int waited = 0; !keys.PeekKey(); waited += 5)
        {
            if (waited >= milliseconds) return false;
            Thread.Sleep(5);
        }

        return true;
    }

    /// <summary>A key of a pasted text is only its character.</summary>
    private ConsoleKeyInfo Clean(ConsoleKeyInfo key)
    {
        if (!_pasting) return key;
        // Lines end with \r, \n or both.
        char c = key.KeyChar;
        bool second = c == '\n' && _afterReturn;
        _afterReturn = c == '\r';
        if (c == '\r') c = '\n';
        return !second && (c >= ' ' || c is '\n' or '\t') && c != '\x7f' ? new ConsoleKeyInfo(c, ConsoleKey.None, false, false, false) : default;
    }
}
