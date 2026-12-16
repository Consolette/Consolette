using System.Diagnostics;
using System.Text;

namespace Consolette;

/// <summary>
/// Turns the bytes that a Unix terminal sends into keys. .NET does this only for the standard input; it is needed
/// here when the input of the program is a pipe and the keys come from /dev/tty.
/// </summary>
internal sealed class KeyDecoder
{
    private readonly Queue<ConsoleKeyInfo> _keys = new();
    private readonly List<byte> _bytes = [];
    private long _last;

    public bool HasKey => _keys.Count > 0;

    public ConsoleKeyInfo Next() => _keys.Dequeue();

    public void Add(ReadOnlySpan<byte> bytes)
    {
        _bytes.AddRange(bytes);
        _last = Stopwatch.GetTimestamp();
        Decode(more: true);
    }

    /// <summary>Nothing came for a moment: an Esc that still waits for more is the key Esc.</summary>
    public void Pause()
    {
        if (_bytes.Count > 0 && Stopwatch.GetElapsedTime(_last).TotalMilliseconds > 30) Decode(more: false);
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

        if (_bytes[1] is (byte)'[' or (byte)'O') return Sequence(more);
        if (_bytes[1] == 0x1b)
        {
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
            case 0x0d or 0x0a: Put(ConsoleKey.Enter, '\r', held); return 1;
            case 0x09: Put(ConsoleKey.Tab, '\t', held); return 1;
            case 0x7f or 0x08: Put(ConsoleKey.Backspace, '\b', held); return 1;
            case 0x00: Put(ConsoleKey.Spacebar, '\0', held | ConsoleModifiers.Control); return 1;
            case < 0x1b: Put(ConsoleKey.A + (b - 1), (char)b, held | ConsoleModifiers.Control); return 1;
            case < 0x20: return 1;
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

    /// <summary>ESC [ numbers letter, or ESC O letter: arrows and the keys around them.</summary>
    private int Sequence(bool more)
    {
        int end = 2;
        while (end < _bytes.Count && _bytes[end] is >= 0x20 and < 0x40) end++;
        if (end >= _bytes.Count) return more ? 0 : _bytes.Count;

        int[] numbers = [.. Encoding.ASCII.GetString([.. _bytes.GetRange(2, end - 2)]).Split(';').Select(n => int.TryParse(n, out int value) ? value : 0)];
        int held = numbers.Length > 1 ? Math.Max(0, numbers[1] - 1) : 0;
        ConsoleModifiers modifiers = ((held & 1) != 0 ? ConsoleModifiers.Shift : 0) | ((held & 2) != 0 ? ConsoleModifiers.Alt : 0)
            | ((held & 4) != 0 ? ConsoleModifiers.Control : 0);
        if (_bytes[end] == '~' && numbers[0] is 200 or 201)
        {
            // The marks around a pasted text, letter by letter as .NET gives them. PasteReader reads them.
            foreach (char c in $"\x1b[{numbers[0]}~") Put(KeyOf(c), c);
            return end + 1;
        }

        ConsoleKey key = (char)_bytes[end] switch
        {
            'A' => ConsoleKey.UpArrow,
            'B' => ConsoleKey.DownArrow,
            'C' => ConsoleKey.RightArrow,
            'D' => ConsoleKey.LeftArrow,
            'H' => ConsoleKey.Home,
            'F' => ConsoleKey.End,
            'Z' => ConsoleKey.Tab,
            'M' => ConsoleKey.Enter,
            'S' => ConsoleKey.F4,
            '~' => numbers[0] switch
            {
                1 or 7 => ConsoleKey.Home,
                2 => ConsoleKey.Insert,
                3 => ConsoleKey.Delete,
                4 or 8 => ConsoleKey.End,
                5 => ConsoleKey.PageUp,
                6 => ConsoleKey.PageDown,
                14 => ConsoleKey.F4,
                _ => ConsoleKey.None,
            },
            _ => ConsoleKey.None,
        };
        if (key == ConsoleKey.Tab) modifiers |= ConsoleModifiers.Shift;
        if (key != ConsoleKey.None) Put(key, key == ConsoleKey.Tab ? '\t' : key == ConsoleKey.Enter ? '\r' : '\0', modifiers);
        return end + 1;
    }

    private void Put(ConsoleKey key, char character, ConsoleModifiers held = 0) => _keys.Enqueue(new ConsoleKeyInfo(character, key,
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
