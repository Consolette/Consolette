using Consolette.Input;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Full-screen interactive menu with search. A view: the app owns the loop and
/// the input reader; the menu renders itself and handles keys.
/// </summary>
public sealed class MenuPage
{
    private int _selectedIndex;
    private string _searchText = string.Empty;
    private int _scrollOffset;
    private readonly List<ShowcasePage> _filteredPages;

    public MenuPage()
    {
        _filteredPages = [.. Pages.ForInteractiveApp()];
    }

    /// <summary>The page under the selection, or null when the list is empty.</summary>
    public ShowcasePage? Selected =>
        _selectedIndex >= 0 && _selectedIndex < _filteredPages.Count ? _filteredPages[_selectedIndex] : null;

    public string SearchText => _searchText;

    /// <summary>Raises when Enter is pressed on a page (the app opens it).</summary>
    public event Action<ShowcasePage>? Entered;

    /// <summary>Raises on q or Ctrl+C (the app quits).</summary>
    public event Action? Quit;

    public ScreenBuffer RenderFrame()
    {
        UiTheme theme = ThemeManager.Current;
        (int width, int height) = Consolette.Rendering.TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 20), Math.Max(height, 8));
        var hintStyle = theme.MutedStyle.WithDim();
        int listBottom = height - 2; // footer line

        // A small window (fewer than 14 rows) has no room for the title, the
        // help line and the separator: the list starts right below the search.
        bool compact = height < 14;
        int listTop = compact ? 3 : 8;

        if (!compact)
        {
            // Title
            buffer.WriteText(2, 1, "Consolette Showcase", theme.HeadingStyle);
            buffer.WriteText(2, 2, "Type to search, arrows to navigate, Enter to open, q to quit", theme.MutedStyle);
        }

        // Search box
        buffer.WriteText(2, compact ? 1 : 4, "> ", theme.AccentStyle);
        buffer.WriteText(4, compact ? 1 : 4, _searchText.Length > 0 ? _searchText : "search...", _searchText.Length > 0 ? theme.TextStyle : theme.MutedStyle);

        if (!compact)
        {
            // Separator
            int sepWidth = Math.Min(Math.Max(width - 4, 1), 60);
            buffer.WriteText(2, 6, new string('─', sepWidth), theme.MutedStyle);
        }

        // Page list with scrolling when it does not fit
        int visibleRows = Math.Max(1, listBottom - listTop);
        if (_selectedIndex < _scrollOffset)
            _scrollOffset = _selectedIndex;
        if (_selectedIndex >= _scrollOffset + visibleRows)
            _scrollOffset = _selectedIndex - visibleRows + 1;

        int row = listTop;
        for (int i = _scrollOffset; i < _filteredPages.Count && row < listBottom; i++)
        {
            ShowcasePage page = _filteredPages[i];
            bool selected = i == _selectedIndex;
            UiStyle style = selected ? theme.AccentStyle : theme.TextStyle;
            string prefix = selected ? "▶ " : "  ";

            // The name column is wide enough for the longest page name
            // ("howto-progress" is 14) so names never touch their titles.
            string line = prefix + page.Name.PadRight(16) + page.Title;
            if (line.Length > width - 3) line = line[..(width - 3)];
            buffer.WriteText(2, row, line, style);
            row++;
        }

        if (_filteredPages.Count == 0)
        {
            buffer.WriteText(4, listTop, "No pages match your search.", theme.MutedStyle);
        }

        // Footer: position and keys (Esc appears once a search is typed — Esc
        // clears the search in that case; q quits either way). With nothing to
        // select the position is 0/0, not 1/0.
        int position = _filteredPages.Count == 0 ? 0 : _selectedIndex + 1;
        string footer = _searchText.Length > 0
            ? $"{position}/{_filteredPages.Count}   Esc clear   q quit"
            : $"{position}/{_filteredPages.Count}   ↑/↓ move   Enter open   q quit";
        buffer.WriteText(2, height - 1, footer, hintStyle);

        return buffer;
    }

    public void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.C && (key.Modifiers & ConsoleModifiers.Control) != 0)
        {
            Quit?.Invoke();
            return;
        }

        switch (key.Key)
        {
            case ConsoleKey.Escape:
                // With a typed search, Esc clears it; otherwise Esc quits.
                if (_searchText.Length > 0)
                {
                    _searchText = string.Empty;
                    FilterPages();
                }
                else
                {
                    Quit?.Invoke();
                }
                break;
            case ConsoleKey.Q when string.IsNullOrEmpty(_searchText):
                Quit?.Invoke();
                break;
            case ConsoleKey.UpArrow:
                if (_selectedIndex > 0) _selectedIndex--;
                break;
            case ConsoleKey.DownArrow:
                if (_selectedIndex < _filteredPages.Count - 1) _selectedIndex++;
                break;
            case ConsoleKey.Enter:
                if (Selected is { } page)
                {
                    Entered?.Invoke(page);
                }
                break;
            case ConsoleKey.Backspace:
                if (_searchText.Length > 0)
                {
                    _searchText = _searchText[..^1];
                    FilterPages();
                }
                break;
            default:
                if (!char.IsControl(key.KeyChar) && key.KeyChar >= ' ')
                {
                    _searchText += key.KeyChar;
                    FilterPages();
                }
                break;
        }
    }

    private void FilterPages()
    {
        _filteredPages.Clear();
        if (string.IsNullOrEmpty(_searchText))
        {
            _filteredPages.AddRange(Pages.ForInteractiveApp());
        }
        else
        {
            // Search order: pages whose name starts with the search come
            // first, then pages whose title or description match.
            var matches = Pages.ForInteractiveApp()
                .Where(p => p.Name.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
                            p.Title.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
                            p.Description.Contains(_searchText, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var byStartsWith = matches
                .Where(p => p.Name.StartsWith(_searchText, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var rest = matches
                .Where(p => !p.Name.StartsWith(_searchText, StringComparison.OrdinalIgnoreCase))
                .ToList();
            _filteredPages.AddRange(byStartsWith);
            _filteredPages.AddRange(rest);
        }

        if (_selectedIndex >= _filteredPages.Count)
            _selectedIndex = Math.Max(0, _filteredPages.Count - 1);
        _scrollOffset = 0;
    }
}
