using Consolette.Input;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Full-screen interactive menu with search. Navigated with arrows, selected with Enter.
/// </summary>
public sealed class MenuPage
{
    private int _selectedIndex;
    private string _searchText = string.Empty;
    private bool _running = true;
    private readonly List<ShowcasePage> _filteredPages;

    public MenuPage()
    {
        _filteredPages = [.. Pages.All];
    }

    public ShowcasePage? Run()
    {
        using var session = TerminalSession.Begin();
        using var cts = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, session.CtrlC);

        var reader = new ConsoleInputReader();
        var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        var (width, height) = TerminalDetection.GetSize();
        var prevBuffer = ScreenBuffer.Create(width, height);
        var diff = new FrameDiff();

        // Take over the screen without destroying it: the alternate screen buffer
        // (when the terminal supports it) preserves everything the user had, and
        // the cursor is saved so it can be handed back exactly where it was.
        output.WriteAscii("\x1b[?1049h\x1b[s");

        try
        {
            _running = true;
            while (_running && !linked.Token.IsCancellationRequested)
            {
                var buffer = RenderFrame();

                // Compute diff and write
                diff.Compute(prevBuffer, buffer, TerminalDetection.DetectColorMode(true));
                output.Write(diff.Bytes);
                output.Flush();

                // Swap buffers
                (prevBuffer, buffer) = (buffer, prevBuffer);

                if (reader.TryReadKey(out var key, linked.Token))
                {
                    HandleKey(key);
                }
                else
                {
                    Thread.Sleep(16);
                }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            // Give the screen and the cursor back: leave the alternate buffer,
            // restore the saved position and continue on a fresh line so the shell
            // prompt starts at column 1.
            output.WriteAscii("\x1b[u\x1b[?1049l\r\n");
            output.Flush();
        }
        return _selectedIndex >= 0 && _selectedIndex < _filteredPages.Count
            ? _filteredPages[_selectedIndex]
            : null;
    }

    private ScreenBuffer RenderFrame()
    {
        var theme = ThemeManager.Current;
        var (width, height) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(width, height);

        // Title
        buffer.WriteText(2, 1, "Consolette Showcase", theme.HeadingStyle);
        buffer.WriteText(2, 2, "Type to search, arrows to navigate, Enter to select, Esc/q to quit", theme.MutedStyle);

        // Search box
        buffer.WriteText(2, 4, "> ", theme.AccentStyle);
        buffer.WriteText(4, 4, _searchText.Length > 0 ? _searchText : "search...", _searchText.Length > 0 ? theme.TextStyle : theme.MutedStyle);

        // Separator
        int sepWidth = Math.Min(width - 4, 60);
        buffer.WriteText(2, 6, new string('─', sepWidth), theme.MutedStyle);

        // Page list
        int row = 8;
        for (int i = 0; i < _filteredPages.Count && row < height - 2; i++)
        {
            var page = _filteredPages[i];
            bool selected = i == _selectedIndex;
            UiStyle style = selected ? theme.AccentStyle : theme.TextStyle;
            string prefix = selected ? "▶ " : "  ";

            string line = prefix + page.Name.PadRight(14) + page.Title;
            buffer.WriteText(2, row, line, style);

            if (selected && !string.IsNullOrEmpty(page.Description))
            {
                buffer.WriteText(4, row + 1, page.Description, theme.MutedStyle);
                row += 2;
            }
            else
            {
                row++;
            }
        }

        if (_filteredPages.Count == 0)
        {
            buffer.WriteText(4, 8, "No pages match your search.", theme.MutedStyle);
        }

        // Footer
        buffer.WriteText(2, height - 2, $"{_selectedIndex + 1}/{_filteredPages.Count}", theme.MutedStyle);

        return buffer;
    }

    private void HandleKey(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.Escape:
                // Esc always quits, even with a typed search.
                _running = false;
                break;
            case ConsoleKey.Q when string.IsNullOrEmpty(_searchText):
                _running = false;
                break;
            case ConsoleKey.UpArrow:
                if (_selectedIndex > 0) _selectedIndex--;
                break;
            case ConsoleKey.DownArrow:
                if (_selectedIndex < _filteredPages.Count - 1) _selectedIndex++;
                break;
            case ConsoleKey.Enter:
                // Selected — exit menu
                _running = false;
                break;
            case ConsoleKey.Backspace:
                if (_searchText.Length > 0)
                {
                    _searchText = _searchText[..^1];
                    FilterPages();
                }
                break;
            default:
                if (!char.IsControl(key.KeyChar))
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
        _filteredPages.AddRange(Pages.All.Where(p =>
            string.IsNullOrEmpty(_searchText) ||
            p.Name.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
            p.Title.Contains(_searchText, StringComparison.OrdinalIgnoreCase) ||
            p.Description.Contains(_searchText, StringComparison.OrdinalIgnoreCase)));

        if (_selectedIndex >= _filteredPages.Count)
            _selectedIndex = Math.Max(0, _filteredPages.Count - 1);
    }
}
