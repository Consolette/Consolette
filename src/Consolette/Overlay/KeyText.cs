namespace Consolette;

/// <summary>Keys as people write them: "o", "?", "Ctrl+P", "Alt+Enter", "F5", "Shift+Tab", "Del".</summary>
internal static class KeyText
{
    /// <summary>True when the user pressed this key.</summary>
    public static bool Matches(string name, ConsoleKeyInfo key)
    {
        if (string.IsNullOrEmpty(name)) return false;
        const ConsoleModifiers Both = ConsoleModifiers.Control | ConsoleModifiers.Alt;
        // One character is what is typed. Shift belongs to it: "?" and "G" work on every keyboard.
        if (name.Length == 1) return key.KeyChar == name[0] && (key.Modifiers & Both) is 0 or Both;
        return Read(name) is var (wanted, modifiers) && key.Key == wanted && key.Modifiers == modifiers;
    }

    /// <summary>The key with this name, or null when there is none.</summary>
    public static (ConsoleKey Key, ConsoleModifiers Modifiers)? Read(string name)
    {
        ConsoleModifiers modifiers = 0;
        string rest = name;
        while (rest.IndexOf('+') is > 0 and var plus && plus < rest.Length - 1)
        {
            ConsoleModifiers? modifier = rest[..plus].Trim().ToLowerInvariant() switch
            {
                "ctrl" or "control" or "strg" => ConsoleModifiers.Control,
                "alt" or "option" => ConsoleModifiers.Alt,
                "shift" => ConsoleModifiers.Shift,
                _ => null,
            };
            if (modifier is not { } one) return null;
            modifiers |= one;
            rest = rest[(plus + 1)..].Trim();
        }

        return Key(rest) is { } key ? (key, modifiers) : null;
    }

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
