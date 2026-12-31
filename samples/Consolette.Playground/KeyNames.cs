namespace Consolette.Playground;

/// <summary>Reads the name of a key, as a web page or a person writes it: "a", "Enter", "ArrowDown", "Ctrl+E", " ".</summary>
internal static class KeyNames
{
    public static ConsoleKeyInfo Parse(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ConsoleModifiers with = ConsoleModifiers.None;
        string rest = name;
        while (rest.IndexOf('+', StringComparison.Ordinal) is > 0 and var at && at < rest.Length - 1)
        {
            with |= rest[..at].ToLowerInvariant() switch
            {
                "ctrl" or "control" => ConsoleModifiers.Control,
                "alt" => ConsoleModifiers.Alt,
                "shift" => ConsoleModifiers.Shift,
                _ => throw Unknown(name),
            };
            rest = rest[(at + 1)..];
        }

        if (rest.Length == 1) return Typed(rest[0], with);
        ConsoleKey key = rest.ToLowerInvariant() switch
        {
            "enter" => ConsoleKey.Enter,
            "escape" or "esc" => ConsoleKey.Escape,
            "tab" => ConsoleKey.Tab,
            "space" => ConsoleKey.Spacebar,
            "backspace" => ConsoleKey.Backspace,
            "delete" => ConsoleKey.Delete,
            "arrowup" or "up" => ConsoleKey.UpArrow,
            "arrowdown" or "down" => ConsoleKey.DownArrow,
            "arrowleft" or "left" => ConsoleKey.LeftArrow,
            "arrowright" or "right" => ConsoleKey.RightArrow,
            "home" => ConsoleKey.Home,
            "end" => ConsoleKey.End,
            "pageup" => ConsoleKey.PageUp,
            "pagedown" => ConsoleKey.PageDown,
            ['f', .. var digits] when int.TryParse(digits, out int number) && number is >= 1 and <= 12 => ConsoleKey.F1 + (number - 1),
            _ => throw Unknown(name),
        };
        char typed = key switch
        {
            ConsoleKey.Enter => '\r',
            ConsoleKey.Escape => '\x1b',
            ConsoleKey.Tab => '\t',
            ConsoleKey.Spacebar => ' ',
            ConsoleKey.Backspace => '\b',
            _ => '\0',
        };
        return Info(typed, key, with);
    }

    private static ConsoleKeyInfo Typed(char c, ConsoleModifiers with)
    {
        ConsoleKey key = char.ToUpperInvariant(c) switch
        {
            ' ' => ConsoleKey.Spacebar,
            >= 'A' and <= 'Z' and var letter => ConsoleKey.A + (letter - 'A'),
            >= '0' and <= '9' and var digit => ConsoleKey.D0 + (digit - '0'),
            _ => ConsoleKey.None,
        };
        // "D" is typed with Shift. "Ctrl+D" is only the usual way to write it, and with Shift it is "Ctrl+Shift+D".
        bool isLetter = key is >= ConsoleKey.A and <= ConsoleKey.Z;
        if (isLetter && (with & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0) c = (with & ConsoleModifiers.Shift) != 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c);
        else if (char.IsAsciiLetterUpper(c)) with |= ConsoleModifiers.Shift;
        // With Ctrl a letter is one of the first signs of the alphabet of computers.
        bool isCode = isLetter && (with & ConsoleModifiers.Control) != 0;
        return Info(isCode ? (char)(key - ConsoleKey.A + 1) : c, key, with);
    }

    private static ConsoleKeyInfo Info(char typed, ConsoleKey key, ConsoleModifiers with) =>
        new(typed, key, (with & ConsoleModifiers.Shift) != 0, (with & ConsoleModifiers.Alt) != 0, (with & ConsoleModifiers.Control) != 0);

    private static ArgumentException Unknown(string name) => new($"There is no key \"{name}\".", nameof(name));
}
