using Consolette.Input;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Entry point of the showcase application. Handles --list, --page, --all
/// and the interactive full-screen mode.
/// </summary>
public static class Runner
{
    public static int Run(string[] args)
    {
        if (args.Contains("--list"))
        {
            ListPages();
            return 0;
        }

        int pageIndex = Array.IndexOf(args, "--page");
        if (pageIndex >= 0 && pageIndex + 1 < args.Length)
        {
            return PrintPage(args[pageIndex + 1]);
        }

        if (args.Contains("--all"))
        {
            return PrintAll();
        }

        if (args.Length > 0 && !args[0].StartsWith('-'))
        {
            return PrintPage(args[0]);
        }

        return RunInteractive();
    }

    private static void ListPages()
    {
        foreach (var page in Pages.All)
        {
            Console.WriteLine($"{page.Name,-12} {page.Title}");
        }
    }

    private static int PrintPage(string name)
    {
        ShowcasePage? page = Pages.Find(name);
        if (page is null)
        {
            Console.Error.WriteLine($"unknown page '{name}'. Available: {string.Join(", ", Pages.All.Select(p => p.Name))}");
            return 2;
        }

        // Special case: live-demo runs asynchronously
        if (page is LiveDemoPage liveDemo)
        {
            return RunLiveDemo(liveDemo);
        }

        RenderToConsole(page);
        return 0;
    }

    private static int PrintAll()
    {
        foreach (var page in Pages.All)
        {
            RenderToConsole(page);
            Console.Out.WriteLine();
        }

        return 0;
    }

    private static void RenderToConsole(ShowcasePage page)
    {
        (int width, int height) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(Math.Max(width, 40), Math.Max(height, 10));
        page.Render(buffer, new PageInput { Width = buffer.Width, Height = buffer.Height });
        PrintBuffer(buffer);
    }

    /// <summary>
    /// Prints a rendered buffer with purely relative output: it starts at the
    /// current cursor position, scrolls like Console.WriteLine when it needs more
    /// lines than are left on the screen, and ends at column 1 of a new line.
    /// No absolute positions, no screen clears, no cursor save/restore.
    /// </summary>
    private static void PrintBuffer(ScreenBuffer buffer)
    {
        if (TerminalDetection.IsOutputInteractive())
        {
            var output = new StreamTerminalOutput(Console.OpenStandardOutput());
            var diff = new FrameDiff();
            diff.SetEndWithNewline(true);
            diff.Compute(ScreenBuffer.Create(buffer.Width, buffer.Height), buffer, TerminalDetection.DetectColorMode(true));
            output.Write(diff.Bytes);
            output.Flush();
            return;
        }

        // Redirected: plain text without escape codes.
        var terminal = new TestTerminal(buffer.Width, buffer.Height);
        var plainDiff = new FrameDiff();
        plainDiff.Compute(ScreenBuffer.Create(buffer.Width, buffer.Height), buffer, ColorMode.None);
        terminal.Write(plainDiff.Bytes);
        foreach (string line in terminal.GetRows())
        {
            string trimmed = line.TrimEnd();
            if (trimmed.Length > 0)
            {
                Console.Out.WriteLine(trimmed);
            }
        }
    }

    private static int RunLiveDemo(LiveDemoPage page)
    {
        // The terminal session owns the cursor, colors and input mode; disposing
        // it (even on Ctrl+C or an exception) restores everything.
        using var session = TerminalSession.Begin();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, session.CtrlC);

        var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        try
        {
            page.RunLiveDemoAsync(output, linked.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            // Ctrl+C or timeout: expected.
        }

        return 0;
    }

    private static int RunInteractive()
    {
        var menu = new MenuPage();
        ShowcasePage? selected = menu.Run();

        if (selected is null)
            return 0;

        // If the selected page is a live demo, run it asynchronously
        if (selected is LiveDemoPage liveDemo)
            return RunLiveDemo(liveDemo);

        // Catalog pages are interactive: example list on the left, live
        // preview on the right. ←/→ changes the example, t the theme, c the
        // code pane, Esc goes back to the menu.
        if (selected is CatalogPage catalog)
            return RunCatalog(catalog);

        RenderToConsole(selected);
        return 0;
    }

    private static int RunCatalog(CatalogPage catalog)
    {
        using var session = TerminalSession.Begin();
        using var cts = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, session.CtrlC);

        var reader = new ConsoleInputReader();
        var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        var (width, height) = TerminalDetection.GetSize();
        var prevBuffer = ScreenBuffer.Create(width, height);
        var diff = new FrameDiff();
        bool running = true;
        output.WriteAscii("\x1b[?1049h");

        try
        {
            while (running && !linked.Token.IsCancellationRequested)
            {
                var buffer = ScreenBuffer.Create(width, height);
                catalog.Render(buffer, new PageInput { Width = width, Height = height });
                output.WriteAscii("\x1b[H");
                diff.Compute(prevBuffer, buffer, TerminalDetection.DetectColorMode(true));
                output.Write(diff.Bytes);
                output.Flush();
                (prevBuffer, buffer) = (buffer, prevBuffer);

                if (reader.TryReadKey(out var key, linked.Token))
                {
                    switch (key.Key)
                    {
                        case ConsoleKey.LeftArrow:
                            catalog.PrevExample();
                            break;
                        case ConsoleKey.RightArrow:
                            catalog.NextExample();
                            break;
                        case ConsoleKey.T:
                            catalog.NextTheme();
                            break;
                        case ConsoleKey.C:
                            catalog.ToggleCode();
                            break;
                        case ConsoleKey.Escape:
                            running = false;
                            break;
                    }
                }
                else
                {
                    Thread.Sleep(16);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Ctrl+C: leave.
        }
        finally
        {
            output.WriteAscii("\x1b[?1049l\r\n");
            output.Flush();
        }

        return 0;
    }
}