namespace Consolette;

/// <summary>
/// Reads the keys for a text with several lines. While <see cref="On"/> is active, the terminal puts a mark before and
/// after a pasted text. What stands between the marks comes out as keys that have a character and no name, so a pasted
/// new line, tab or Ctrl+D never does what the key would do.
/// </summary>
internal sealed class PasteReader(IKeySource keys) : IKeySource
{
    public const string On = "\x1b[?2004h", Off = "\x1b[?2004l";

    private const string Start = "[200~", End = "[201~";
    private readonly Queue<ConsoleKeyInfo> _ready = new();
    private bool _pasting, _afterReturn;

    public bool PeekKey() => _ready.Count > 0 || keys.PeekKey();

    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        while (_ready.Count == 0)
        {
            // When the second mark never comes, for example over a bad connection, the keyboard must work again.
            if (_pasting && !Follows(2000)) _pasting = false;
            if (!keys.TryReadKey(out key, cancellationToken)) return false;
            // A terminal sends Esc and "[" together, so they can arrive as one key with Alt.
            bool both = key is { KeyChar: '[', Modifiers: ConsoleModifiers.Alt };
            if (key.Key == ConsoleKey.Escape || both) ReadMark(key, both ? 1 : 0, cancellationToken);
            else Put(key);
        }

        key = _ready.Dequeue();
        return true;
    }

    private void ReadMark(ConsoleKeyInfo first, int at, CancellationToken cancellationToken)
    {
        var read = new List<ConsoleKeyInfo> { first };
        string mark = _pasting ? End : Start;
        while (at < mark.Length && Follows(30) && keys.TryReadKey(out ConsoleKeyInfo next, cancellationToken))
        {
            read.Add(next);
            if (next.KeyChar != mark[at]) break;
            at++;
        }

        if (at < mark.Length) read.ForEach(Put);
        else (_pasting, _afterReturn) = (!_pasting, false);
    }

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

    private void Put(ConsoleKeyInfo key)
    {
        if (!_pasting)
        {
            _ready.Enqueue(key);
            return;
        }

        // Lines end with \r, \n or both.
        char c = key.KeyChar;
        bool second = c == '\n' && _afterReturn;
        _afterReturn = c == '\r';
        if (c == '\r') c = '\n';
        if (!second && (c >= ' ' || c is '\n' or '\t') && c != '\x7f') _ready.Enqueue(new ConsoleKeyInfo(c, ConsoleKey.None, false, false, false));
    }
}
