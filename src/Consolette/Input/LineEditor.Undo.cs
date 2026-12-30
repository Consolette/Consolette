namespace Consolette;

/// <summary>
/// Says how fast the keys arrive. Nobody types several keys between two pictures, so they are one paste, and undo takes all of it back. A terminal that
/// marks a pasted text says it exactly.
/// </summary>
internal static class KeyBurst
{
    /// <summary>What is known about one key.</summary>
    public readonly record struct State(bool Begins, bool GoesOn, int Paste)
    {
        /// <summary>The same for the key after it. <paramref name="more"/>: one more waits already.</summary>
        public State Next(bool more, int paste)
        {
            bool goesOn = (Begins || GoesOn) && paste == Paste; // the mark at the end of a paste is its end
            return new(more && !goesOn, goesOn, paste);
        }
    }

    /// <summary>The key that this thread works on.</summary>
    [ThreadStatic] public static State Now;

    private static int _pastes;

    /// <summary>This key begins a paste.</summary>
    public static bool Begins => Now.Begins;

    /// <summary>This key belongs to the paste of the key before it.</summary>
    public static bool GoesOn
    {
        get => Now.GoesOn;
        set => Now = Now with { GoesOn = value };
    }

    /// <summary>The number of the marked paste that this key belongs to, or 0 for a key that somebody pressed.</summary>
    public static int Paste
    {
        get => Now.Paste;
        set => Now = Now with { Paste = value };
    }

    /// <summary>The key comes from a pasted text and not from a finger, so it is a letter and never a command.</summary>
    public static bool IsPasted => Paste != 0;

    /// <summary>The key was not typed one after the other with the ones before it.</summary>
    public static bool IsFast => Begins || GoesOn || IsPasted;

    public static int NewPaste() => Interlocked.Increment(ref _pastes);

    /// <summary>Tells about the key that was read now. <paramref name="more"/>: the next one waits already.</summary>
    public static void Next(bool more, int paste = 0) => Now = Now.Next(more, paste);

    /// <summary>All keys were read. The next one is typed.</summary>
    public static void End() => Now = default;

    /// <summary>Does something with a key and what is known about it.</summary>
    public static T Tell<T>(State key, Func<T> use)
    {
        State before = Now;
        Now = key;
        try
        {
            return use();
        }
        finally
        {
            Now = before;
        }
    }
}

// Undo and redo: one step for each word, each paste and each cut.
internal sealed partial class LineEditor
{
    /// <summary>Nobody takes back more steps. Every step keeps the whole text, so a very long one has fewer of them.</summary>
    private const int MostSteps = 200, MostLetters = 10_000_000;

    private readonly record struct Moment(string Text, int Cursor, int Anchor);

    /// <summary>What the last edit did. The next one of the same kind belongs to the same step.</summary>
    private enum Edit
    {
        None,
        Type,
        Erase,
        Cut,
        Replace,
    }

    private readonly List<Moment> _undo = [], _redo = [];
    private Edit _last;

    /// <summary>Keeps the text as it is now, when the next edit begins a new step.</summary>
    private void Remember(Edit edit, bool joins)
    {
        if (joins && edit == _last) return;
        _last = edit;
        if (_undo.Count == MostSteps || (long)_undo.Count * Length > MostLetters) _undo.RemoveAt(0);
        _undo.Add(new Moment(Text, Cursor, _anchor));
        _redo.Clear();
    }

    /// <summary>A typed letter begins a new step at the start of a word. A paste is one step.</summary>
    private void RememberTyping(char c)
    {
        if (_last == Edit.Type && (KeyBurst.GoesOn || (!KeyBurst.Begins && (char.IsWhiteSpace(c) || !char.IsWhiteSpace(CharBefore))))) return;
        Remember(Edit.Type, joins: false);
    }

    /// <summary>Puts another text here, as one step. <paramref name="joins"/>: it belongs to the replacement before it.</summary>
    public void Replace(string text, int cursor, bool joins = false)
    {
        Remember(Edit.Replace, joins);
        _typed.Clear();
        _text = text;
        (_cursor, _anchor) = (Math.Clamp(cursor, 0, text.Length), -1);
        Changes++;
    }

    private bool Undo() => Back(_undo, _redo);

    private bool Redo() => Back(_redo, _undo);

    private bool Back(List<Moment> from, List<Moment> to)
    {
        _last = Edit.None;
        if (from.Count == 0) return false;
        to.Add(new Moment(Text, Cursor, _anchor));
        (_text, _cursor, _anchor) = from[^1]; // what was marked then is marked again
        from.RemoveAt(from.Count - 1);
        Changes++;
        return true;
    }

    /// <summary>
    /// Ctrl+_ as in a shell (.NET names it Ctrl+7 on macOS and Linux) and Alt+Z take back, Alt+Shift+Z does it again. Ctrl+Z stops a program on macOS and Linux, so it arrives
    /// only on Windows. Null: another key.
    /// </summary>
    private bool? TakeBack(ConsoleKeyInfo key, bool alt, bool control)
    {
        if (key.KeyChar == '\x1f' || (key.Key == ConsoleKey.D7 && control && !alt)) return Undo();
        if (key.Key != ConsoleKey.Z || alt == control) return null;
        return (key.Modifiers & ConsoleModifiers.Shift) != 0 || key.KeyChar == 'Z' ? Redo() : Undo();
    }
}
