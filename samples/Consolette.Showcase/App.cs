using Consolette.Input;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// The single interactive application loop. One TerminalSession, one input
/// reader, one alternate-screen enter/exit pair: the menu and the pages are
/// views that render into buffers and handle keys. Esc returns to the menu
/// with the selection and search intact; pages stay alive so their state
/// survives. Animated pages redraw without a key press. Size changes are
/// detected each frame and the page is redrawn in the new size.
/// </summary>
public sealed class App
{
    private const int RedrawMs = 50;

    private readonly TerminalSession.Scope _session;
    private readonly StreamTerminalOutput _output;
    private readonly ConsoleInputReader _reader;
    private readonly MenuPage _menu;

    private ShowcasePage? _pendingPage;
    private bool _pendingQuit;

    public App(TerminalSession.Scope session, StreamTerminalOutput output, ConsoleInputReader reader)
    {
        _session = session;
        _output = output;
        _reader = reader;
        _menu = new MenuPage();
        _menu.Entered += page => _pendingPage = page;
        _menu.Quit += () => _pendingQuit = true;
    }

    /// <summary>Runs until the user quits (q or Ctrl+C).</summary>
    public void Run()
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_session.CtrlC);

        // Enter the alternate screen ONCE, at the very start.
        _output.WriteAscii("\x1b[?1049h");
        _output.Flush();

        var prevBuffer = ScreenBuffer.Create(1, 1); // forces a full first frame
        var diff = new FrameDiff();
        ShowcasePage? page = null;
        ColorMode mode = TerminalDetection.DetectColorMode(true);
        (int Width, int Height) size = default;
        bool dirty = true;

        try
        {
            while (!linked.Token.IsCancellationRequested)
            {
                var now = TerminalDetection.GetSize();
                if (now != size)
                {
                    size = now;
                    dirty = true;
                }

                // Draw only when something can have changed: a key, a new window
                // size, or an animated page.
                if (dirty || page is { IsAnimated: true })
                {
                    ScreenBuffer buffer = page is null ? RenderMenu() : RenderPage(page);

                    // Both buffers describe the whole screen, so the diff also blanks
                    // the cells the new frame leaves empty. Never clear the screen
                    // here: the diff would not repaint the unchanged cells.
                    diff.Compute(prevBuffer, buffer, mode);
                    if (diff.Length > 0)
                    {
                        _output.WriteAscii("\x1b[H");
                        _output.Write(diff.Bytes);
                        _output.Flush();
                    }

                    prevBuffer = buffer;
                    dirty = false;
                }

                // Wait for a key, but not longer than one frame.
                for (int waited = 0; waited < RedrawMs && !_reader.PeekKey(); waited += 10)
                {
                    linked.Token.ThrowIfCancellationRequested();
                    Thread.Sleep(10);
                }

                if (_reader.PeekKey())
                {
                    dirty = true;
                    if (!PumpKeys(linked.Token, ref page))
                    {
                        break; // quit requested
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Ctrl+C: quit quietly.
        }
        finally
        {
            // Leave the alternate screen ONCE, at the very end, and start on a
            // fresh line so the shell prompt is not glued to the last frame.
            _output.WriteAscii("\x1b[?1049l\r\n");
            _output.Flush();
        }
    }

    private ScreenBuffer RenderMenu() => _menu.RenderFrame();

    private ScreenBuffer RenderPage(ShowcasePage page)
    {
        var (width, height) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 20), Math.Max(height, 8));
        page.Render(buffer, new PageInput { Width = buffer.Width, Height = buffer.Height });
        return buffer;
    }

    /// <summary>
    /// Reads and routes one key. Returns false when the app should quit.
    /// </summary>
    private bool PumpKeys(CancellationToken linkedToken, ref ShowcasePage? currentPage)
    {
        // Drain all pending keys so a fast Esc/Enter sequence is not lost.
        while (_reader.PeekKey())
        {
            if (!_reader.TryReadKey(out var key, linkedToken))
            {
                break;
            }

            if (key.Key == ConsoleKey.C && (key.Modifiers & ConsoleModifiers.Control) != 0)
            {
                return false; // Ctrl+C quits from everywhere
            }

            if (currentPage is null)
            {
                _pendingQuit = false;
                _pendingPage = null;
                _menu.HandleKey(key);
                if (_pendingQuit) return false;
                if (_pendingPage is { } opened) currentPage = opened;
            }
            else
            {
                if (key.Key == ConsoleKey.Escape)
                {
                    // Back to the menu with the same selection and search text.
                    currentPage = null;
                    break;
                }

                // q quits from everywhere EXCEPT while the user types in a field.
                bool typing = currentPage is InputPage;
                if (key.Key == ConsoleKey.Q && !typing)
                {
                    return false;
                }

                currentPage.HandleKey(key);
            }
        }

        return true;
    }
}