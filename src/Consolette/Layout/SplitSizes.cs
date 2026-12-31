namespace Consolette;

/// <summary>What the user has made of the lines of a <see cref="Split"/>. A split that is made new for the next picture goes on with it.</summary>
internal sealed class SplitSizes
{
    private readonly Dictionary<string, SplitBorder> _borders = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The sizes that were changed, by the names of the areas. Every change makes a new object, so another thread can read it at any time.</summary>
    public Dictionary<string, int> Given { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The names of all areas, by which a window finds it again.</summary>
    public string Areas { get; set; } = string.Empty;

    /// <summary>False as soon as it was in a picture of a window.</summary>
    public bool IsNew { get; set; } = true;

    /// <summary>The line behind this area. It is always the same object, because it can have the focus.</summary>
    public SplitBorder Behind(string area)
    {
        if (!_borders.TryGetValue(area, out SplitBorder? border)) _borders[area] = border = new SplitBorder(this);
        return border;
    }

    /// <summary>These areas have the sizes from now on.</summary>
    public void Take(IEnumerable<KeyValuePair<string, int>> sizes)
    {
        var given = new Dictionary<string, int>(Given, StringComparer.OrdinalIgnoreCase);
        foreach ((string name, int size) in sizes)
        {
            if (size > 0) given[name] = size;
        }

        Given = given;
    }

    /// <summary>These areas are as the program has made them.</summary>
    public void Forget(IEnumerable<string> names)
    {
        var given = new Dictionary<string, int>(Given, StringComparer.OrdinalIgnoreCase);
        foreach (string name in names) given.Remove(name);
        Given = given;
    }
}

/// <summary>
/// A line between two areas that the user can move. It is a part of the window like a list, but the focus comes only with Tab, and who moves it with
/// the mouse keeps the focus where it is.
/// </summary>
internal sealed class SplitBorder(SplitSizes sizes) : IKeyTaker
{
    /// <summary>An area beside or above the others: how big it is in the last picture, and the smallest size that somebody can give it.</summary>
    public readonly record struct Part(string Name, int Size, int Least, bool HasShare);

    private Part[] _parts = [];
    private int _before; // the number of the area before this line
    private (int Size, int Place)? _held; // of that area when the button went down, and where that was

    public bool HasFocus { get; set; }

    /// <summary>The line stands between areas side by side.</summary>
    public bool IsUpright { get; private set; }

    /// <summary>The user moves it now, so everybody has to see it.</summary>
    public bool IsActive => HasFocus || _held is not null;

    public IEnumerable<(string Key, string Text)> Keys => IsUpright ? [("←→", "size"), ("Enter", "original size")] : [("↑↓", "size"), ("Enter", "original size")];

    /// <summary>Says how big the areas are in the picture that is drawn now.</summary>
    public void Stand(Part[] parts, int before, bool isUpright) => (_parts, _before, IsUpright) = (parts, before, isUpright);

    public bool TakeKey(ConsoleKeyInfo key)
    {
        if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0) return false;
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow when IsUpright:
            case ConsoleKey.UpArrow when !IsUpright: MoveTo(_parts[_before].Size - 1); break;
            case ConsoleKey.RightArrow when IsUpright:
            case ConsoleKey.DownArrow when !IsUpright: MoveTo(_parts[_before].Size + 1); break;
            case ConsoleKey.Home: MoveTo(0); break;
            case ConsoleKey.End: MoveTo(int.MaxValue); break;
            case ConsoleKey.Enter: Forget(); break;
            default: return false;
        }

        return true;
    }

    public bool TakeClick(UiClick click)
    {
        if (click.IsDouble) Forget();
        else _held = (_parts[_before].Size, IsUpright ? click.Column : click.Row);
        return true;
    }

    public bool TakeDrag(UiDrag drag)
    {
        if (_held is not { } held) return false;
        if (drag.IsOver) _held = null;
        return MoveTo(held.Size + (IsUpright ? drag.Column : drag.Row) - held.Place) || drag.IsOver;
    }

    private void Forget() => sizes.Forget(_parts.Select(part => part.Name));

    /// <summary>The area before the line gets this size, and the one behind it the rest. Every other area stays as it is.</summary>
    private bool MoveTo(int size)
    {
        Part before = _parts[_before], after = _parts[_before + 1];
        int both = before.Size + after.Size;
        size = Math.Clamp(size, Math.Min(before.Least, before.Size), both - Math.Min(after.Least, after.Size));
        if (size == before.Size) return false;
        (_parts[_before], _parts[_before + 1]) = (before with { Size = size }, after with { Size = both - size }); // the next key can come before the next picture
        // One area that takes what is left does that also with another line.
        bool shares = _parts.Count(part => part.HasShare) > 1;
        sizes.Take(_parts.Where((part, i) => part.HasShare ? shares : i == _before || i == _before + 1).Select(part => KeyValuePair.Create(part.Name, part.Size)));
        return true;
    }
}
