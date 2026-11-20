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
    private bool _quit;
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
        // (when the terminal supports it) preserves everything the user had and
        // is restored exactly when we leave it. No cursor save/restore is needed.
        output.WriteAscii("\x1b[?1049h");

        try
        {
            _running = true;
            _quit = false;
            while (_running && !linked.Token.IsCancellationRequested)
            {
                var buffer = RenderFrame();

                // Compute diff and write. The alternate screen is ours, so the
                // diff may anchor at the frame's top-left (CSI H) instead of the
                // cursor's current position.
                output.WriteAscii("\x1b[H");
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
        catch (OperationCanceledException)
        {
            // Ctrl+C: treat as a quit, not a selection.
            _quit = true;
        }
        finally
        {
            // Give the screen back: leave the alternate buffer (the user's screen
            // reappears exactly as it was) and continue on a fresh line so the
            // shell prompt starts at column 1.
            output.WriteAscii("\x1b[?1049l\r\n");
            output.Flush();
        }

        // Quitting (q, Esc, Ctrl+C) must print nothing extra: only Enter selects.
        if (_quit || linked.Token.IsCancellationRequested ||
            _selectedIndex < 0 || _selectedIndex >= _filteredPages.Count)
        {
            return null;
        }

        return _filteredPages[_selectedIndex];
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
                _quit = true;
                _running = false;
                break;
            case ConsoleKey.Q when string.IsNullOrEmpty(_searchText):
                _quit = true;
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
