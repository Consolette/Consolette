namespace Consolette;

// The menu of a row.
public abstract partial class GridPrompt<TSelf, T, TResult>
{
    private ItemMenu<T>? _menu;

    /// <summary>
    /// A menu for every row: <c>.OnMenu((menu, server) => menu.Add("Restart", () => Restart(server)))</c>. The right button of the mouse opens it at the pointer,
    /// see <see cref="UiScreen.Mouse"/>, and Shift+F10 opens it everywhere for the current row. It is filled each time it opens, and an empty one does not open.
    /// The grid stays open, and your code can change it.
    /// </summary>
    public TSelf OnMenu(Action<Menu, T> fill)
    {
        _menu = new ItemMenu<T>(fill ?? throw new ArgumentNullException(nameof(fill)));
        return (TSelf)this;
    }

    /// <summary>The same with the grid, so an entry can change it: <c>.OnMenu((menu, grid, server) => menu.Add("Delete", () => grid.Remove(server)))</c>.</summary>
    public TSelf OnMenu(Action<Menu, TSelf, T> fill)
    {
        ArgumentNullException.ThrowIfNull(fill);
        return OnMenu((menu, item) => fill(menu, (TSelf)this, item));
    }

    private protected override bool HasMenu => _menu is not null;

    private protected override bool Offers(UiClick click) =>
        _menu is not null && !_help && PlaceOf(click.Item) >= 0;

    private protected override bool MenuClicked(UiClick click)
    {
        if (!Offers(click)) return false;
        int place = PlaceOf(click.Item);
        if (Seen.IsMarked(place)) Move(view => view with { Place = place }); // the menu can be for all marked rows
        else Go(place);
        return _menu!.Open(click.MenuAt);
    }

    private protected override Action? TakeMenu()
    {
        if (_menu is null || Seen is not { } view || RowFor(view) is not (>= 0 and var row)) return null;
        T item = view.Rows.Items[row];
        return _menu.Take(item, NameOf(item), Reader, () => UiScreen.PlaceOf(this, row), run => _work = () =>
        {
            UiScreen.Begin(run, ReadAgain);
            TakeOver();
        });
    }
}
