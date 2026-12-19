namespace Consolette;

/// <summary>The keys that a program has added to a list or a table: "Ctrl+D" deletes the current item, and the list stays open.</summary>
internal sealed class OwnKeys<TList, T>
{
    private readonly record struct OwnKey(string Name, string What, Action<TList>? OnList, Action<TList, T>? OnItem);

    private readonly List<OwnKey> _keys = [];

    public bool Any => _keys.Count > 0;

    /// <summary>The names for the line below the list, in the order of the program.</summary>
    public (string Key, string What)[] Names { get; private set; } = [];

    /// <summary>Adds a key, or gives another meaning to one that is there already.</summary>
    public void Add(string name, string what, Action<TList>? onList, Action<TList, T>? onItem)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (onList is null && onItem is null) throw new ArgumentNullException(nameof(onItem));
        if (name.Length > 1)
        {
            if (KeyText.Read(name) is not { } key) throw new ArgumentException($"\"{name}\" is not the name of a key. Examples: \"Ctrl+D\", \"Alt+R\", \"Delete\", \"F5\".", nameof(name));
            if (IsTaken(key.Key, key.Modifiers)) throw new ArgumentException($"The list needs {name} for itself. Use a key such as \"Ctrl+D\", \"Alt+R\", \"Delete\" or \"F5\".", nameof(name));
        }

        _keys.RemoveAll(one => string.Equals(one.Name, name, name.Length == 1 ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase));
        _keys.Add(new OwnKey(name, what ?? string.Empty, onList, onItem));
        Names = [.. _keys.Select(one => (one.Name, one.What))];
    }

    /// <summary>What to do for this key, or null when it is not one of the program. A key for an item does nothing without one.</summary>
    /// <param name="typing">The user writes a text now, so a letter belongs to it.</param>
    public Action? For(ConsoleKeyInfo pressed, TList list, bool hasItem, T? item, bool typing)
    {
        foreach (OwnKey key in _keys)
        {
            if (!KeyText.Matches(key.Name, pressed) || (typing && IsTyped(key.Name))) continue;
            return key.OnList is { } all ? () => all(list) : hasItem ? () => key.OnItem!(list, item!) : static () => { };
        }

        return null;
    }

    /// <summary>A letter cannot be a key while letters filter the list. The programmer hears it before anybody is asked.</summary>
    public void Check(bool typingFilters)
    {
        if (!typingFilters) return;
        foreach (OwnKey key in _keys)
        {
            if (IsTyped(key.Name))
                throw new InvalidOperationException($"\"{key.Name}\" cannot be a key of this list, because typing filters it. Use \"Ctrl+{char.ToUpperInvariant(key.Name[^1])}\", or switch the filter off with .Filter(false).");
        }
    }

    private static bool IsTyped(string name) => name.Length == 1
        || (KeyText.Read(name) is var (key, modifiers) && (modifiers & ~ConsoleModifiers.Shift) == 0 && key is >= ConsoleKey.D0 and <= ConsoleKey.Z);

    /// <summary>The keys that move, choose and end. In a terminal Ctrl+M is the same as Enter, Ctrl+I as Tab and Ctrl+H as Backspace.</summary>
    private static bool IsTaken(ConsoleKey key, ConsoleModifiers modifiers) => key switch
    {
        ConsoleKey.Escape or ConsoleKey.Tab or ConsoleKey.Backspace => true,
        ConsoleKey.Enter or ConsoleKey.Spacebar or ConsoleKey.UpArrow or ConsoleKey.DownArrow or ConsoleKey.LeftArrow or ConsoleKey.RightArrow
            or ConsoleKey.Home or ConsoleKey.End or ConsoleKey.PageUp or ConsoleKey.PageDown => modifiers == 0,
        ConsoleKey.C or ConsoleKey.M or ConsoleKey.J or ConsoleKey.I or ConsoleKey.H => modifiers == ConsoleModifiers.Control,
        _ => false,
    };
}
