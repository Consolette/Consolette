namespace Consolette;

/// <summary>Keys as people write them: "o", "?", "Ctrl+P", "Alt+Enter", "Alt+.", "F5", "Shift+Tab", "Del".</summary>
internal static class KeyText
{
    /// <summary>True when the user pressed this key, or one of several with a blank between them: "F5 r".</summary>
    public static bool Matches(string name, ConsoleKeyInfo key)
    {
        if (string.IsNullOrEmpty(name)) return false;
        const ConsoleModifiers Both = ConsoleModifiers.Control | ConsoleModifiers.Alt;
        // One character is what is typed. Shift belongs to it: "?" and "G" work on every keyboard.
        if (name.Length == 1 && name[0] is not ('↑' or '↓' or '←' or '→')) return key.KeyChar == name[0] && (key.Modifiers & Both) is 0 or Both;
        if (!TryRead(name, out ConsoleModifiers modifiers, out string rest)) return name.Contains(' ') && name.Split(' ').Any(one => Matches(one, key));
        if (Key(rest) is { } wanted) return key.Key == wanted && key.Modifiers == modifiers;

        // A sign such as "+" or "ö" can need Shift on one keyboard and not on another one.
        if ((key.Modifiers | ConsoleModifiers.Shift) != (modifiers | ConsoleModifiers.Shift)) return false;
        return char.ToUpperInvariant(key.KeyChar) == char.ToUpperInvariant(rest[0]) || (key.KeyChar == '\0' && SignKey(rest[0]) == key.Key);
    }

    /// <summary>
    /// True for the keys that open a menu in every program: Shift+F10 and the one with a small menu on it. Many terminals call that one F16, and the one
    /// of macOS calls Shift+F10 F18.
    /// </summary>
    public static bool IsMenu(ConsoleKeyInfo key) =>
        key is { Key: ConsoleKey.F10, Modifiers: ConsoleModifiers.Shift } or { Key: ConsoleKey.Applications or ConsoleKey.F16 or ConsoleKey.F18, Modifiers: 0 };

    /// <summary>Returns the name, or throws when nobody can press such a key. Then the mistake is seen at once, and not in a list of keys that do nothing.</summary>
    public static string Checked(string? name, string parameter)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        return IsKey(name) || (name.Contains(' ') && name.Split(' ').All(IsKey)) ? name : throw Unknown(name, parameter);
    }

    private static bool IsKey(string name) => name.Length == 1 || (name.Length > 1 && TryRead(name, out _, out _));

    /// <summary>The error for a name that is not a key.</summary>
    public static ArgumentException Unknown(string name, string parameter) =>
        new($"The key \"{name}\" is not known. Keys are written like o, Ctrl+S, Alt+Enter, Shift+Tab, F5 or Del.", parameter);

    /// <summary>The key with this name, or null when there is none, or when it is a sign that has another place on every keyboard.</summary>
    public static (ConsoleKey Key, ConsoleModifiers Modifiers)? Read(string name) =>
        TryRead(name, out ConsoleModifiers modifiers, out string rest) && Key(rest) is { } key ? (key, modifiers) : null;

    /// <summary>What the terminal would send for this name, or null when it is not the name of one key. Of "F5 r" it is the first one.</summary>
    public static ConsoleKeyInfo? ToPress(string name)
    {
        if (name.IndexOf(' ') is > 0 and var end) name = name[..end];
        if (name.Length == 0 || !TryRead(name, out ConsoleModifiers modifiers, out string rest)) return null;
        bool control = (modifiers & ConsoleModifiers.Control) != 0, shift = (modifiers & ConsoleModifiers.Shift) != 0;
        ConsoleKey key = Key(rest) ?? SignKey(rest[0]) ?? ConsoleKey.None;
        char typed = key switch
        {
            ConsoleKey.Enter => '\r',
            ConsoleKey.Tab => '\t',
            ConsoleKey.Escape => '\e',
            ConsoleKey.Backspace => '\b',
            ConsoleKey.Spacebar => ' ',
            >= ConsoleKey.A and <= ConsoleKey.Z when control => (char)(key - ConsoleKey.A + 1),
            _ when control || rest.Length > 1 || key is >= ConsoleKey.LeftArrow and <= ConsoleKey.DownArrow => '\0',
            _ => shift ? char.ToUpperInvariant(rest[0]) : rest[0],
        };
        return new ConsoleKeyInfo(typed, key, shift || char.IsAsciiLetterUpper(typed), (modifiers & ConsoleModifiers.Alt) != 0, control);
    }

    /// <summary>Takes "Ctrl+Alt+Del" apart. The rest is the name of a key or one character.</summary>
    private static bool TryRead(string name, out ConsoleModifiers modifiers, out string rest)
    {
        (modifiers, rest) = (0, name);
        while (rest.IndexOf('+') is > 0 and var plus && plus < rest.Length - 1)
        {
            ConsoleModifiers? modifier = rest[..plus].Trim().ToLowerInvariant() switch
            {
                "ctrl" or "control" or "strg" => ConsoleModifiers.Control,
                "alt" or "option" => ConsoleModifiers.Alt,
                "shift" => ConsoleModifiers.Shift,
                _ => null,
            };
            if (modifier is not { } one) return false;
            modifiers |= one;
            rest = rest[(plus + 1)..].Trim();
        }

        return rest.Length == 1 || Key(rest) is not null;
    }

    /// <summary>The keys that have these signs on every keyboard. Windows gives no character when Ctrl is held.</summary>
    private static ConsoleKey? SignKey(char sign) => sign switch
    {
        '+' => ConsoleKey.OemPlus,
        '-' => ConsoleKey.OemMinus,
        ',' => ConsoleKey.OemComma,
        '.' => ConsoleKey.OemPeriod,
        _ => null,
    };

    private static ConsoleKey? Key(string name)
    {
        if (name.Length == 1)
        {
            char c = char.ToUpperInvariant(name[0]);
            if (char.IsAsciiLetterUpper(c)) return (ConsoleKey)c;
            if (char.IsAsciiDigit(c)) return (ConsoleKey)c;
        }

        return name.ToLowerInvariant() switch
        {
            "enter" or "return" => ConsoleKey.Enter,
            "esc" or "escape" => ConsoleKey.Escape,
            "tab" => ConsoleKey.Tab,
            "space" => ConsoleKey.Spacebar,
            "backspace" => ConsoleKey.Backspace,
            "del" or "delete" => ConsoleKey.Delete,
            "ins" or "insert" => ConsoleKey.Insert,
            "home" => ConsoleKey.Home,
            "end" => ConsoleKey.End,
            "pgup" or "pageup" => ConsoleKey.PageUp,
            "pgdn" or "pagedown" => ConsoleKey.PageDown,
            "up" or "↑" => ConsoleKey.UpArrow,
            "down" or "↓" => ConsoleKey.DownArrow,
            "left" or "←" => ConsoleKey.LeftArrow,
            "right" or "→" => ConsoleKey.RightArrow,
            ['f', .. var number] when int.TryParse(number, out int f) && f is >= 1 and <= 24 => ConsoleKey.F1 + (f - 1),
            _ => null,
        };
    }
}
