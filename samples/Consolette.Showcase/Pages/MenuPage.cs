namespace Consolette.Showcase;

/// <summary>The menu: all pages with a search, and beside the list a picture of the selected page.</summary>
public sealed class MenuPage : ShowcasePage
{
    private const int ListWidth = 24;

    private List<ShowcasePage> _found = [.. Pages.All];
    private int _selected;
    private bool _searching;
    private ShowcasePage? _opened;

    public override string Name => "menu";
    public override string Title => "Consolette Showcase";
    public override string Description => "All components, whole screens and recipes.";

    /// <summary>The page under the selection, or null when nothing was found.</summary>
    public ShowcasePage? Selected => _selected < _found.Count ? _found[_selected] : null;

    public string SearchText { get; private set; } = string.Empty;

    /// <summary>True after q or Esc.</summary>
    public bool IsClosed { get; private set; }

    public override bool IsAnimated => Selected?.IsAnimated == true;

    /// <summary>The page that Enter has opened, only once.</summary>
    public ShowcasePage? TakeOpened()
    {
        ShowcasePage? opened = _opened;
        _opened = null;
        return opened;
    }

    public override void HandleKey(ConsoleKeyInfo key)
    {
        bool search = _searching || SearchText.Length > 0;
        switch (key.Key)
        {
            case ConsoleKey.Escape when search: Search(string.Empty, false); break;
            case ConsoleKey.Escape: IsClosed = true; break;
            case ConsoleKey.Q when !search: IsClosed = true; break;
            case ConsoleKey.UpArrow: Move(-1); break;
            case ConsoleKey.DownArrow: Move(1); break;
            case ConsoleKey.PageUp: Move(-10); break;
            case ConsoleKey.PageDown: Move(10); break;
            case ConsoleKey.Home: Move(-_found.Count); break;
            case ConsoleKey.End: Move(_found.Count); break;
            case ConsoleKey.LeftArrow: Look.Next(-1); break;
            case ConsoleKey.RightArrow: Look.Next(1); break;
            case ConsoleKey.Enter: _opened = Selected; break;
            case ConsoleKey.Backspace when SearchText.Length > 0: Search(SearchText[..^1], true); break;
            case var _ when key.KeyChar == '/' && !search: _searching = true; break;
            case var _ when !char.IsControl(key.KeyChar) && key.KeyChar >= ' ': Search(SearchText + key.KeyChar, true); break;
        }
    }

    /// <summary>A click chooses the page, and one more opens it.</summary>
    private void Click(int index)
    {
        if (index == _selected) _opened = Selected;
        else _selected = index;
    }

    private void Move(int step) => _selected = Math.Clamp(_selected + step, 0, Math.Max(0, _found.Count - 1));

    private void Search(string text, bool searching)
    {
        ShowcasePage? before = Selected;
        (SearchText, _searching) = (text, searching);
        // Pages whose name starts with the text come first.
        _found = [.. Pages.All
            .Where(p => Has(p.Name) || Has(p.Title) || Has(p.Description) || Has(p.Group))
            .OrderBy(p => p.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase) ? 0 : 1)];
        _selected = text.Length > 0 ? 0 : Math.Max(0, _found.FindIndex(page => page == before)); // the best one, and later the same page in the whole list
        bool Has(string value) => value.Contains(text, StringComparison.OrdinalIgnoreCase);
    }

    public override UiComponent Draw(int width, int height)
    {
        bool roomy = height >= 14, wide = width >= 72 && roomy;
        int room = Math.Max(10, width - ListWidth - 5), rows = Math.Max(1, height - (roomy ? 4 : 3));

        var screen = new Split("head", "search", "main", "foot").Style(SplitStyles.None)
            .Area("head", head => head.Size(roomy ? 2 : 1))
            .Area("search", search => search.Size(1))
            .Area("main", main => main.Columns("list", "line", "preview"))
            .Area("line", line => line.Size(2).Show(wide))
            .Area("preview", preview => preview.Show(wide))
            .Area("foot", foot => foot.Size(1))
            .Show("head", Head(width))
            .Show("search", SearchLine().Pad(1, 0))
            .Show("list", List(wide ? ListWidth : width - 2, rows, !wide).Pad(1, 0))
            .Show("line", new Stack([.. Enumerable.Repeat<UiComponent>(UI.Line().Muted("│"), rows)]))
            .Show("foot", _searching || SearchText.Length > 0
                ? Keys(width, ("↑/↓", "move"), ("Enter", "open"), ("Esc", "clear the search"))
                : Keys(width, ("↑/↓", "move"), ("Enter", "open"), ("/", "search"), ("←/→", "theme"), (":", "go to"), ("q", "quit")));
        if (wide) screen.Area("list", list => list.Size(ListWidth + 2)).Show("preview", new Place(PreviewOf(Selected, room, rows)).Pad(0, 0, 1, 0).OnClick(() => _opened = Selected));
        return screen.Height(height);
    }

    private static Grid Head(int width)
    {
        var name = UI.Line().Gradient("Consolette Showcase").Shorten().Pad(1);
        if (width < 60) return new Grid().Row(name);
        int components = Catalog.Catalog.Entries.Count, examples = Catalog.Catalog.All.Count;
        return new Grid().Columns("*", GridColumn.Auto.Right())
            .Row(name, UI.Line().Muted($"{components} components, {examples} examples   ").Accent(Look.Name).Pad(1));
    }

    private StyledLine SearchLine()
    {
        var line = UI.Line().Accent("❯ ").Shorten();
        if (SearchText.Length > 0) return line.Text(SearchText).Accent("▏").Muted(_found.Count == 1 ? " 1 page" : $" {_found.Count} pages");
        return _searching ? line.Accent("▏") : line.Muted("type to search");
    }

    /// <summary>The rows around the selection. A group has its name above.</summary>
    private Stack List(int width, int rows, bool describe)
    {
        if (_found.Count == 0) return new Stack(UI.Line().Muted("Nothing found."));
        var lines = new List<UiComponent>();
        int at = 0, names = Math.Min(_found.Max(p => p.Title.Length), width / 2);
        string group = string.Empty;
        foreach ((int i, ShowcasePage page) in _found.Index())
        {
            if (SearchText.Length == 0 && page.Group != group)
            {
                if (lines.Count > 0) lines.Add("");
                lines.Add(UI.Line().Muted(page.Group));
                group = page.Group;
            }

            if (i == _selected) at = lines.Count;
            string text = describe && width >= 50 ? page.Title.PadRight(names) + "  " + page.Description : page.Title;
            lines.Add(ListLine.Of(text, i == _selected, width).OnClick(() => Click(i)));
        }

        // The first page is shown together with the name of its group.
        int first = at <= rows / 2 ? 0 : Math.Clamp(at - rows / 2, 0, Math.Max(0, lines.Count - rows));
        return new Stack([.. lines.Skip(first).Take(rows)]);
    }

    private static Stack PreviewOf(ShowcasePage? page, int width, int height)
    {
        if (page is null) return new Stack();
        var head = UI.Line().Bold(page.Title).Muted("  " + page.Description);
        return new Stack(head, "", page.Preview(width, Math.Max(1, height - head.Measure(width).Height - 1)));
    }
}
