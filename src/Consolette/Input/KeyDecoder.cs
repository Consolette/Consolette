using System.Runtime.InteropServices;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Turns the bytes that a Unix terminal sends into keys. .NET does this only for the standard input; it is needed
/// here when the input of the program is a pipe and the keys come from /dev/tty.
/// </summary>
internal sealed class KeyDecoder(TimeProvider? clock = null)
{
    /// <summary>Asks the terminal to tell Shift+Enter from Enter, and takes it back.</summary>
    public const string TellAll = "\e[>1u", TellLess = "\e[<u";

    private const int Longest = 100; // no code has more bytes, so one without an end does not take the whole memory
    private const int LongestAnswer = 1000; // only a text of the terminal is longer
    private const int Part = 4096; // every key moves the bytes behind it, so there are never many of them

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly KeyQueue _keys = new();
    private readonly List<byte> _bytes = [];
    private long _last;

    public bool HasKey => _keys.Count > 0;

    /// <summary>The keys that nobody has read yet.</summary>
    public int Count => _keys.Count;

    /// <summary>True while a window wants clicks. Without it a message about the mouse is no key, like every other message of the terminal.</summary>
    public bool TellsMouse
    {
        get;
        set
        {
            if (field && !value) _keys.DropClicks();
            field = value;
        }
    }

    /// <summary>True for the keys of this program's own terminal: what it says about itself can come between them, see <see cref="TerminalQuestion.IsMissing"/>.</summary>
    public bool TakesAnswers { get; init; }

    private bool IsAnswerMissing => TakesAnswers && TerminalQuestion.IsMissing;

    public ConsoleKeyInfo Next() => _keys.Next();

    /// <summary>True when the next key is this letter with Ctrl.</summary>
    public bool NextIsCtrl(ConsoleKey letter) => _keys.First is { } key && key.Key == letter && key.Modifiers == ConsoleModifiers.Control;

    public bool NextIs(char character) => _keys.First is { } key && key.KeyChar == character;

    /// <summary>How often somebody has pressed Ctrl+C and nobody has read it yet.</summary>
    public int CtrlC => _keys.CtrlC;

    /// <summary>Ctrl+C has ended something already, so it and what was typed before it is not for the next one.</summary>
    public void DropCtrlC()
    {
        while (_keys.CtrlC > 0) _keys.Next();
    }

    /// <summary>Puts a key behind the others that is a key already.</summary>
    public void Add(ConsoleKeyInfo key) => _keys.Add(key);

    /// <summary>Puts keys in front of the others.</summary>
    public void PutBack(IReadOnlyList<ConsoleKeyInfo> early) => _keys.PutBack(early);

    /// <summary>Takes everything that nobody has read.</summary>
    public List<ConsoleKeyInfo> TakeRest()
    {
        Finish();
        return _keys.TakeAll();
    }

    public void Add(ReadOnlySpan<byte> bytes)
    {
        _last = _clock.GetTimestamp();
        while (!bytes.IsEmpty)
        {
            int count = Math.Min(bytes.Length, Part);
            _bytes.AddRange(bytes[..count]);
            Decode(more: true);
            bytes = bytes[count..];
        }
    }

    /// <summary>Nothing came for a moment: an Esc that still waits for more is the key Esc.</summary>
    public void Pause()
    {
        if (_bytes.Count > 0 && _clock.GetElapsedTime(_last).TotalMilliseconds > Patience(_bytes, TellsMouse || (TakesAnswers && TerminalQuestion.IsExpected))) Decode(more: false);
    }

    /// <summary>
    /// So many milliseconds can lie between these bytes and the next ones of the same key. A slow line cuts a code anywhere, and so does
    /// every reader that takes a number of bytes at once. Half a second is for the beginning of a code or of a letter that nobody types by hand. Alt+[ is the same as the
    /// beginning of a code, so it answers later. An Esc that stands alone is the key Esc and answers at once, a little later only where something else that
    /// begins with it is expected: clicks, or an answer of the terminal.
    /// </summary>
    public static int Patience(List<byte> code, bool expectsMore)
    {
        int start = code.Count > 1 && code[1] == 0x1b ? 1 : 0;
        bool begun = code[0] >= 0x80 || (code[0] == 0x1b && code.Count > start + 1
            && (code[start + 1] == '[' || (code[start + 1] is (byte)'O' or (byte)']' or (byte)'_' && code.Count > start + 2)));
        return begun ? 500 : expectsMore ? 100 : 30;
    }

    /// <summary>Nothing more comes.</summary>
    public void Finish() => Decode(more: false);

    private void Decode(bool more)
    {
        while (_bytes.Count > 0)
        {
            int used = One(more);
            if (used == 0) return; // the rest of this key is still on its way
            _bytes.RemoveRange(0, used);
        }
    }

    /// <summary>Decodes the first key and returns the number of its bytes.</summary>
    private int One(bool more)
    {
        byte first = _bytes[0];
        if (first != 0x1b) return Plain(0, alt: false, more);
        if (_bytes.Count == 1)
        {
            if (more) return 0;
            Put(ConsoleKey.Escape, '\x1b');
            return 1;
        }

        if (_bytes[1] is (byte)'[' or (byte)'O') return Sequence(0, more);
        if (_bytes[1] is (byte)']' or (byte)'_' && IsAnswerMissing)
        {
            if (_bytes.Count == 2 && more) return 0;
            if (_bytes.Count > 2 && BeginsAnswer(_bytes)) return Answer(more);
        }

        if (_bytes[1] == 0x1b)
        {
            // Some terminals send Esc before the code of an arrow for Alt.
            if (_bytes.Count == 2 && more) return 0;
            if (_bytes.Count > 2 && _bytes[2] is (byte)'[' or (byte)'O') return Sequence(1, more);
            Put(ConsoleKey.Escape, '\x1b');
            return 1;
        }

        int length = Plain(1, alt: true, more);
        return length == 0 ? 0 : length + 1;
    }

    /// <summary>A character or a control key at this place.</summary>
    private int Plain(int at, bool alt, bool more)
    {
        byte b = _bytes[at];
        ConsoleModifiers held = alt ? ConsoleModifiers.Alt : 0;
        switch (b)
        {
            case 0x0d: Put(ConsoleKey.Enter, '\r', held); return 1;
            // Ctrl+J, named like .NET does it. A question for one line takes it as Enter too.
            case 0x0a: Put(ConsoleKey.Enter, '\n', held | ConsoleModifiers.Control); return 1;
            case 0x09: Put(ConsoleKey.Tab, '\t', held); return 1;
            case 0x7f or 0x08: Put(ConsoleKey.Backspace, '\b', held); return 1;
            case 0x00: Put(ConsoleKey.Spacebar, '\0', held | ConsoleModifiers.Control); return 1;
            case < 0x1b: Put(ConsoleKey.A + (b - 1), (char)b, held | ConsoleModifiers.Control); return 1;
            // Ctrl with \ ] ^ and _, named like .NET does it.
            case < 0x20: Put(ConsoleKey.D4 + (b - 0x1c), (char)b, held | ConsoleModifiers.Control); return 1;
            case < 0x80: Put(KeyOf((char)b), (char)b, held | (b is >= (byte)'A' and <= (byte)'Z' ? ConsoleModifiers.Shift : 0)); return 1;
        }

        int length = b >= 0xf0 ? 4 : b >= 0xe0 ? 3 : 2;
        if (_bytes.Count - at < length)
        {
            if (more) return 0;
            length = _bytes.Count - at;
        }

        foreach (char c in Encoding.UTF8.GetString([.. _bytes.GetRange(at, length)])) Put(ConsoleKey.None, c, held);
        return length;
    }

    /// <summary>The place of the last byte of a code that begins at <paramref name="start"/> with ESC [ or ESC O, or the number of bytes when it is not there yet.</summary>
    private static int EndOf(List<byte> code, int start)
    {
        int end = start + 2;
        // The console of Linux sends ESC [ [ A for F1.
        if (end < code.Count && code[start + 1] == '[' && code[end] == '[') return Math.Min(end + 1, code.Count);
        while (end < code.Count && code[end] is >= 0x20 and < 0x40) end++;
        return end;
    }

    /// <summary>True when nothing is missing in a code that begins with ESC [ or ESC O, or in an answer.</summary>
    public static bool IsWhole(List<byte> code) => code[1] is (byte)']' or (byte)'_' ? EndOfAnswer(code) > 0 || code.Count >= LongestAnswer : EndOf(code, 0) < code.Count;

    /// <summary>ESC ] and a number, or ESC _ and G: so begins what a terminal says about itself. Nobody types that in one moment.</summary>
    public static bool BeginsAnswer(List<byte> code) => code[1] == ']' ? code[2] is >= (byte)'0' and <= (byte)'9' : code[2] == 'G';

    /// <summary>
    /// The number of bytes of an answer, or 0 when its end is still on its way: BEL, or ESC and a backslash. When another control character comes before that,
    /// the rest of the answer got lost, and this one is a key.
    /// </summary>
    private static int EndOfAnswer(List<byte> code)
    {
        for (int i = 2; i < code.Count; i++)
        {
            if (code[i] >= ' ') continue;
            if (code[i] == 7) return i + 1;
            if (code[i] != 0x1b) return i;
            return i + 1 == code.Count ? 0 : code[i + 1] == '\\' ? i + 2 : i;
        }

        return 0;
    }

    private int Answer(bool more)
    {
        int end = EndOfAnswer(_bytes);
        if (end == 0 && more && _bytes.Count < LongestAnswer) return 0;
        if (end == 0) return _bytes.Count;
        TerminalQuestion.Take(CollectionsMarshal.AsSpan(_bytes)[..end]);
        return end;
    }

    /// <summary>
    /// ESC [ numbers letter, or ESC O letter: arrows and the keys around them. Returns the number of bytes. A code without a meaning gives no key.
    /// </summary>
    /// <param name="start">1 when one more Esc stands before it, which means Alt.</param>
    /// <param name="more">More bytes can come.</param>
    private int Sequence(int start, bool more)
    {
        int end = EndOf(_bytes, start);
        if (end >= _bytes.Count) return more && end - start < Longest ? 0 : _bytes.Count;

        bool bracket = _bytes[start + 1] == '[', isCut = _bytes[end] < ' ';
        char last = (char)_bytes[end];
        string text = Encoding.ASCII.GetString([.. _bytes.GetRange(start + 2, end - start - 2)]);
        // A code with a sign in front is a message of the terminal, for example of the mouse, and not a key.
        bool isMessage = text.Length > 0 && text[0] is '<' or '=' or '>' or '?', isAnswer = bracket && last is 'c' or 't' && IsAnswerMissing;
        if (start > 0 && (isMessage || isAnswer || isCut || (bracket && ((text.Length == 0 && last is 'I' or 'O') || (last == '~' && text is "200" or "201")))))
        {
            Put(ConsoleKey.Escape, '\x1b'); // pressed at the moment of a message, a change of the focus or a paste, and no sign for Alt
            return 1;
        }

        if (isCut) return end; // its rest is lost, and something else begins there
        if (isAnswer)
        {
            TerminalQuestion.Take(CollectionsMarshal.AsSpan(_bytes)[start..(end + 1)]);
            return end + 1;
        }

        if (isMessage)
        {
            if (TellsMouse && bracket && MouseReport.Read(text, last) is { } report) _keys.Add(report);
            return end + 1;
        }

        if (text == "[")
        {
            if (last is >= 'A' and <= 'E') Put(ConsoleKey.F1 + (last - 'A'), '\0');
            return end + 1;
        }

        int[] numbers = Array.ConvertAll(text.Split(';'), n => int.TryParse(n.Split(':')[0], out int value) ? value : 0);
        int held = numbers.Length > 1 ? Math.Max(0, numbers[1] - 1) : 0;
        ConsoleModifiers modifiers = ((held & 1) != 0 ? ConsoleModifiers.Shift : 0) | ((held & 2) != 0 || start > 0 ? ConsoleModifiers.Alt : 0)
            | ((held & 4) != 0 ? ConsoleModifiers.Control : 0);
        switch (last)
        {
            case '~' when numbers[0] is 200 or 201:
                // The marks around a pasted text, letter by letter as .NET gives them. PasteReader reads them.
                foreach (char c in $"\x1b[{numbers[0]}~") Put(KeyOf(c), c);
                break;
            // Any key with its number in Unicode: ESC [ 13 ; 2 u is Shift+Enter, and in the older way ESC [ 27 ; 2 ; 13 ~.
            case 'u' when bracket: Typed(numbers[0], modifiers); break;
            case '~' when numbers is [27, _, var number]: Typed(number, modifiers); break;
            // The block of numbers at the right side of the keyboard.
            case >= 'j' and <= 'y' when !bracket: Typed("*+,-./0123456789"[last - 'j'], modifiers); break;
            case 'M' when !bracket: Put(ConsoleKey.Enter, '\r', modifiers); break;
            case 'Z': Put(ConsoleKey.Tab, '\t', modifiers | ConsoleModifiers.Shift); break;
            // ESC [ 1 ; 5 R is not F3 but the place of the cursor.
            case >= 'P' and <= 'S' when !bracket || (last != 'R' && numbers[0] == 1): Put(ConsoleKey.F1 + (last - 'P'), '\0', modifiers); break;
            default:
                if (Named(last, numbers[0]) is { } key) Put(key, '\0', modifiers);
                break;
        }

        return end + 1;
    }

    private static ConsoleKey? Named(char last, int number) => last switch
    {
        'A' => ConsoleKey.UpArrow,
        'B' => ConsoleKey.DownArrow,
        'C' => ConsoleKey.RightArrow,
        'D' => ConsoleKey.LeftArrow,
        'H' => ConsoleKey.Home,
        'F' => ConsoleKey.End,
        '~' => number switch
        {
            1 or 7 => ConsoleKey.Home,
            2 => ConsoleKey.Insert,
            3 => ConsoleKey.Delete,
            4 or 8 => ConsoleKey.End,
            5 => ConsoleKey.PageUp,
            6 => ConsoleKey.PageDown,
            >= 11 and <= 15 => ConsoleKey.F1 + (number - 11),
            >= 17 and <= 21 => ConsoleKey.F6 + (number - 17),
            23 or 24 => ConsoleKey.F11 + (number - 23),
            // The keys of the old terminals behind F12. The one with a small menu on it sends 29.
            25 or 26 => ConsoleKey.F13 + (number - 25),
            28 or 29 => ConsoleKey.F15 + (number - 28),
            >= 31 and <= 34 => ConsoleKey.F17 + (number - 31),
            _ => null,
        },
        _ => null,
    };

    /// <summary>A key that types something, with everything that is held.</summary>
    private void Typed(int unicode, ConsoleModifiers held)
    {
        if (unicode is < 1 or > 0xffff || char.IsSurrogate((char)unicode)) return;
        var c = (char)unicode;
        bool control = (held & ConsoleModifiers.Control) != 0;
        if ((held & ConsoleModifiers.Shift) != 0) c = char.ToUpperInvariant(c);
        switch (c)
        {
            case '\r': Put(ConsoleKey.Enter, '\r', held); return;
            case '\t': Put(ConsoleKey.Tab, '\t', held); return;
            case '\x1b': Put(ConsoleKey.Escape, '\x1b', held); return;
            case '\b' or '\x7f': Put(ConsoleKey.Backspace, '\b', held); return;
            case >= '\ue000' and <= '\uf8ff': Numbered(unicode - 57399, held); return;
            case < ' ': return;
        }

        if (!control) Put(KeyOf(c), c, held);
        else if (c is '-' or '/' or '_') Put(ConsoleKey.D7, '\x1f', held); // Ctrl+_ in every way to type it
        else Put(KeyOf(c), char.ToUpperInvariant(c) is >= '@' and <= '_' and var letter ? (char)(letter & 0x1f) : '\0', held);
    }

    /// <summary>
    /// The keys at the right side of the keyboard and the one with a small menu on it, which have numbers of their own there. Shift alone and the like type nothing.
    /// </summary>
    private void Numbered(int number, ConsoleModifiers held)
    {
        const string signs = "0123456789./*-+";
        if (number == 57363 - 57399) Put(ConsoleKey.Applications, '\0', held);
        else if (number is >= 0 and < 15) Typed(signs[number], held);
        else if (number == 15) Put(ConsoleKey.Enter, '\r', held);
        else if (number is >= 18 and <= 27) Put(((ReadOnlySpan<ConsoleKey>)[ConsoleKey.LeftArrow, ConsoleKey.RightArrow, ConsoleKey.UpArrow, ConsoleKey.DownArrow,
            ConsoleKey.PageUp, ConsoleKey.PageDown, ConsoleKey.Home, ConsoleKey.End, ConsoleKey.Insert, ConsoleKey.Delete])[number - 18], '\0', held);
    }

    private void Put(ConsoleKey key, char character, ConsoleModifiers held = 0) => Add(new ConsoleKeyInfo(character, key,
        (held & ConsoleModifiers.Shift) != 0, (held & ConsoleModifiers.Alt) != 0, (held & ConsoleModifiers.Control) != 0));

    /// <summary>The key that types this character, as far as it is known. The prompts need only these.</summary>
    internal static ConsoleKey KeyOf(char c) => char.ToUpperInvariant(c) switch
    {
        ' ' => ConsoleKey.Spacebar,
        >= 'A' and <= 'Z' and var letter => ConsoleKey.A + (letter - 'A'),
        >= '0' and <= '9' and var digit => ConsoleKey.D0 + (digit - '0'),
        '\r' or '\n' => ConsoleKey.Enter,
        '\t' => ConsoleKey.Tab,
        '\b' or '\x7f' => ConsoleKey.Backspace,
        '\x1b' => ConsoleKey.Escape,
        _ => ConsoleKey.None,
    };
}
