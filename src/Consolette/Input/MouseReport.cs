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

    // Everything is in the number and in the character of the key. So a click waits as long as it has to, and it never becomes the one of somebody else
    // in the same process. No keyboard has keys with these numbers, and no program looks for one of these characters, as it does for "q". There are two
    // rows of such numbers: 24 from 195 and 13 from 233.
    private const int FirstKey = 195, Keys = 24, MoreKeys = 233, KeysThere = 13, FirstCharacter = 0x300, Characters = char.MaxValue + 1 - FirstCharacter, Actions = 7;

    /// <summary>The largest window whose places a key can say. It takes the largest screens with very small letters.</summary>
    public const int MostColumns = 900, MostRows = 345;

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
        // A way that has begun goes on along the edge. A click there would hit something else.
        if (action is not { } done || ((column > MostColumns || row > MostRows) && done is not (MouseAction.Drag or MouseAction.Release))) return null;
        return new MouseReport(done, Math.Min(column, MostColumns) - 1, Math.Min(row, MostRows) - 1, held);
    }

    /// <summary>The key that carries this message.</summary>
    public ConsoleKeyInfo ToKey()
    {
        int number = (((Math.Clamp(Row, 0, MostRows - 1) * MostColumns) + Math.Clamp(Column, 0, MostColumns - 1)) * Actions) + (int)Action;
        int key = number / Characters;
        return new ConsoleKeyInfo((char)(FirstCharacter + (number % Characters)), (ConsoleKey)(key < Keys ? FirstKey + key : MoreKeys + key - Keys),
            (Modifiers & ConsoleModifiers.Shift) != 0, (Modifiers & ConsoleModifiers.Alt) != 0, (Modifiers & ConsoleModifiers.Control) != 0);
    }

    /// <summary>The message in this key, or null for a real key.</summary>
    public static MouseReport? Of(ConsoleKeyInfo key)
    {
        int at = (int)key.Key switch
        {
            >= FirstKey and < FirstKey + Keys and var first => first - FirstKey,
            >= MoreKeys and < MoreKeys + KeysThere and var more => more - MoreKeys + Keys,
            _ => -1,
        };
        if (at < 0 || key.KeyChar < FirstCharacter) return null;
        int number = (at * Characters) + key.KeyChar - FirstCharacter, place = number / Actions;
        return place < MostRows * MostColumns ? new MouseReport((MouseAction)(number % Actions), place % MostColumns, place / MostColumns, key.Modifiers) : null;
    }

    private static bool Number(string text, out int value) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
