namespace Consolette;

/// <summary>The menu of a list or of a table: for the item that was hit with the right button, or for the one with the cursor.</summary>
/// <param name="fill">What the program puts into the menu of an item.</param>
internal sealed class ItemMenu<T>(Action<Menu, T> fill)
{
    private bool _opens;
    private (int Column, int Row)? _at;

    /// <summary>The name of the key for the line below the list.</summary>
    public static (string Key, string What)[] Names => [("Shift+F10", "menu")];

    /// <summary>The menu opens as soon as the key or the click is used, at this place of the window or beside the item.</summary>
    public bool Open((int Column, int Row)? at = null)
    {
        (_opens, _at) = (true, at);
        return true;
    }

    /// <summary>What opens the menu, given out once, or null.</summary>
    /// <param name="item">The item with the cursor.</param>
    /// <param name="name">Its name. Where the menu does not stand beside the item, it says what it is for.</param>
    /// <param name="reader">Where the keys of the list come from.</param>
    /// <param name="place">The place of the item in a window, or null.</param>
    /// <param name="chosen">Gets the work of the entry that the user has chosen.</param>
    public Action? Take(T item, string name, IInputReader? reader, Func<(int Column, int Row)?> place, Action<Func<Task>> chosen)
    {
        if (!_opens) return null;
        _opens = false;
        return () =>
        {
            Menu.Ask(menu => fill(menu, item), _at ?? place(), reader, name, out MenuEntry? entry);
            if (entry is not null) chosen(entry.Action);
        };
    }
}
