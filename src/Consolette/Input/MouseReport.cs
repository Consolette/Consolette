using System.Globalization;

namespace Consolette;

/// <summary>What the mouse has done.</summary>
internal enum MouseAction
{
    /// <summary>The left button went down.</summary>
    Press,

    /// <summary>The pointer went to another place while the left button is down.</summary>
    Drag,

    /// <summary>The left button went up.</summary>
    Release,

    /// <summary>The wheel was turned away from the user.</summary>
    WheelUp,

    /// <summary>The wheel was turned to the user.</summary>
    WheelDown,

    /// <summary>The right button went down.</summary>
    Menu,

    /// <summary>The pointer went to another place, and the left button is not down.</summary>
    Move,
}

/// <summary>
/// One message of the terminal about the mouse. Column and row are counted from 0. It travels as a key with a number, so it takes the same way as
/// all keys: through the console of .NET, /dev/tty, a connection and the keys of a test.
/// </summary>
internal readonly record struct MouseReport(MouseAction Action, int Column, int Row, ConsoleModifiers Modifiers = 0)
{
    /// <summary>Asks the terminal for clicks, for movements with the button down and for places beyond column 223, and takes it back.</summary>
    public const string On = "\e[?1000h\e[?1002h\e[?1006h", Off = "\e[?1006l\e[?1003l\e[?1002l\e[?1000l";

    /// <summary>Asks for every movement, also without a button. For most terminals all of this is one setting, so afterwards clicks are asked for again.</summary>
    public const string Follow = "\e[?1003h", Unfollow = "\e[?1003l\e[?1000h\e[?1002h";

    public bool IsWheel => Action is MouseAction.WheelUp or MouseAction.WheelDown;

    // No keyboard has a key with this number and a character. A few laptops send the number alone.
    private const ConsoleKey Sign = (ConsoleKey)255;
    private const int Places = 256;

    private static readonly Lock Gate = new();
    private static MouseReport[]? _waiting; // made at the first click
    private static int _next;

    /// <summary>
    /// Reads what stands between ESC [ and the last letter, for example <c>&lt;0;12;5</c> and M, or m for a button that goes up. Null for everything
    /// that means nothing here: the middle button, the right one that goes up, or numbers that make no sense.
    /// </summary>
    public static MouseReport? Read(string text, char last)
    {
        if (last is not ('M' or 'm') || text.Length == 0 || text[0] != '<') return null;
        string[] parts = text[1..].Split(';');
        if (parts.Length != 3 || !Number(parts[0], out int button) || !Number(parts[1], out int column) || !Number(parts[2], out int row)) return null;
        if (column < 1 || row < 1) return null;
        ConsoleModifiers held = ((button & 4) != 0 ? ConsoleModifiers.Shift : 0) | ((button & 8) != 0 ? ConsoleModifiers.Alt : 0)
            | ((button & 16) != 0 ? ConsoleModifiers.Control : 0);
        MouseAction? action = (button & ~28) switch
        {
            0 or 32 when last == 'm' => MouseAction.Release,
            _ when last == 'm' => null,
            0 => MouseAction.Press,
            2 => MouseAction.Menu,
            32 => MouseAction.Drag,
            34 or 35 => MouseAction.Move,
            64 => MouseAction.WheelUp,
            65 => MouseAction.WheelDown,
            _ => null,
        };
        return action is { } done ? new MouseReport(done, column - 1, row - 1, held) : null;
    }

    /// <summary>The key that carries this message.</summary>
    public ConsoleKeyInfo ToKey()
    {
        lock (Gate)
        {
            _waiting ??= new MouseReport[Places];
            int place = _next;
            _next = (_next + 1) % Places;
            _waiting[place] = this;
            return new ConsoleKeyInfo((char)(place + 1), Sign, false, false, false);
        }
    }

    /// <summary>
    /// A program can be busy while the pointer moves, and then only the last place counts. True when this movement has taken the place of the one in
    /// <paramref name="unread"/>, so it needs no key of its own.
    /// </summary>
    public bool Replaces(ConsoleKeyInfo unread)
    {
        if (Action is not (MouseAction.Drag or MouseAction.Move) || Of(unread)?.Action != Action) return false;
        lock (Gate) _waiting![unread.KeyChar - 1] = this;
        return true;
    }

    /// <summary>The message in this key, or null for a real key.</summary>
    public static MouseReport? Of(ConsoleKeyInfo key)
    {
        if (key.Key != Sign || key.KeyChar is '\0' or > (char)Places) return null;
        lock (Gate) return _waiting?[key.KeyChar - 1];
    }

    private static bool Number(string text, out int value) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
