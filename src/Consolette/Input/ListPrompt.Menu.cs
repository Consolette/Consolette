namespace Consolette;

// The menu of an item.
public abstract partial class ListPrompt<TSelf, T, TResult>
{
    private ItemMenu<T>? _menu;

    /// <summary>
    /// A menu for every item: <c>.OnMenu((menu, server) => menu.Add("Restart", () => Restart(server)))</c>. In a window the right button of the mouse opens it at the
    /// pointer, see <see cref="UiScreen.Mouse"/>, and Shift+F10 opens it everywhere for the current item. It is filled each time it opens, and an empty one does
    /// not open. The list stays open, and your code can change it.
    /// </summary>
    public TSelf OnMenu(Action<Menu, T> fill)
    {
        _menu = new ItemMenu<T>(fill ?? throw new ArgumentNullException(nameof(fill)));
        return (TSelf)this;
    }

    /// <summary>The same with the list, so an entry can change it: <c>.OnMenu((menu, list, name) => menu.Add("Delete", () => list.Remove(name)))</c>.</summary>
    public TSelf OnMenu(Action<Menu, TSelf, T> fill)
    {
        ArgumentNullException.ThrowIfNull(fill);
        return OnMenu((menu, item) => fill(menu, (TSelf)this, item));
    }

    private protected override bool HasMenu => _menu is not null;

    private protected override bool Offers(UiClick click) => _menu is not null && HitBy(click) is { HasValue: true };

    private protected override bool MenuClicked(UiClick click)
    {
        if (!Offers(click)) return false;
        Node? before = _at;
        _at = HitBy(click);
        _numberTyped = 0;
        Moved(before);
        return _menu!.Open(click.MenuAt);
    }

    private protected override Action? TakeMenu() => _at is { HasValue: true } here
        ? _menu?.Take(here.Value, NameOf(here.Value), Reader, () => UiScreen.PlaceOf(Owner ?? this, Array.IndexOf(_clickable, here)), run => _work = () => UiScreen.Begin(run, ReadAgain))
        : null;
}
