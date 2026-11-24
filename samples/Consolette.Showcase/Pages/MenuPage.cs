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
        int listTop = 8;
        int listBottom = height - 2; // footer line

        // Title
        buffer.WriteText(2, 1, "Consolette Showcase", theme.HeadingStyle);
        buffer.WriteText(2, 2, "Type to search, arrows to navigate, Enter to open, q to quit", theme.MutedStyle);

        // Search box
        buffer.WriteText(2, 4, "> ", theme.AccentStyle);
        buffer.WriteText(4, 4, _searchText.Length > 0 ? _searchText : "search...", _searchText.Length > 0 ? theme.TextStyle : theme.MutedStyle);

        // Separator
        int sepWidth = Math.Min(Math.Max(width - 4, 1), 60);
        buffer.WriteText(2, 6, new string('─', sepWidth), theme.MutedStyle);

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

            string line = prefix + page.Name.PadRight(14) + page.Title;
            if (line.Length > width - 3) line = line[..(width - 3)];
            buffer.WriteText(2, row, line, style);
            row++;
        }

        if (_filteredPages.Count == 0)
        {
            buffer.WriteText(4, 8, "No pages match your search.", theme.MutedStyle);
        }

        // Footer: position and keys (Esc appears once a search is typed — Esc
        // clears the search in that case; q quits either way).
        string footer = _searchText.Length > 0
            ? $"{_selectedIndex + 1}/{_filteredPages.Count}   Esc clear   q quit"
            : $"{_selectedIndex + 1}/{_filteredPages.Count}   ↑/↓ move   Enter open   q quit";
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
        _filteredPages.AddRange(Pages.ForInteractiveApp().Where(p =>
            string.IsNullOrEmpty(_searchText) ||
            p.Name.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
            p.Title.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
            p.Description.Contains(_searchText, StringComparison.OrdinalIgnoreCase)));

        if (_selectedIndex >= _filteredPages.Count)
            _selectedIndex = Math.Max(0, _filteredPages.Count - 1);
        _scrollOffset = 0;
    }
}