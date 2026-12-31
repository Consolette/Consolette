namespace Consolette;

/// <summary>
/// Keys that nobody has read yet, in their order. A pasted text has up to a million of them, so nothing here goes through all of them for one key.
/// </summary>
internal sealed class KeyQueue
{
    private const int Large = 4096;

    private readonly List<ConsoleKeyInfo> _keys = []; // the first ones have been read already
    private int _read;

    public int Count => _keys.Count - _read;

    /// <summary>So many of them are Ctrl+C.</summary>
    public int CtrlC { get; private set; }

    /// <summary>The first one, which stays there. Null when there is none.</summary>
    public ConsoleKeyInfo? First => Count > 0 ? _keys[_read] : null;

    /// <summary>The one that has come at last. Null when nobody waits for it any more.</summary>
    public ConsoleKeyInfo? Last => Count > 0 ? _keys[^1] : null;

    /// <summary>Takes the first one. There has to be one.</summary>
    public ConsoleKeyInfo Next()
    {
        ConsoleKeyInfo key = _keys[_read++];
        if (PromptLoop.IsCtrlC(key)) CtrlC--;
        if (_read > _keys.Count / 2) MoveUp(); // not after every key, because everything behind it moves
        return key;
    }

    public void Add(ConsoleKeyInfo key)
    {
        _keys.Add(key);
        if (PromptLoop.IsCtrlC(key)) CtrlC++;
    }

    /// <summary>Puts keys in front of the others.</summary>
    public void PutBack(IReadOnlyList<ConsoleKeyInfo> early)
    {
        MoveUp();
        _keys.InsertRange(0, early);
        foreach (ConsoleKeyInfo key in early) CtrlC += PromptLoop.IsCtrlC(key) ? 1 : 0;
    }

    /// <summary>Takes all of them.</summary>
    public List<ConsoleKeyInfo> TakeAll()
    {
        List<ConsoleKeyInfo> all = _keys.GetRange(_read, Count);
        _keys.Clear();
        (_read, CtrlC) = (0, 0);
        return all;
    }

    private void MoveUp()
    {
        _keys.RemoveRange(0, _read);
        _read = 0;
        if (_keys.Capacity > Large && _keys.Count < _keys.Capacity / 4) _keys.TrimExcess(); // a long text does not keep its place in the memory
    }
}
