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
        bool interactive = TerminalDetection.IsOutputInteractive();
        if (interactive)
        {
            // Each page renders in the same anchored region; clear it between
            // pages so they don't stack on top of each other.
            Console.Clear();
        }

        foreach (var page in Pages.All)
        {
            RenderToConsole(page);
            if (!interactive) Console.WriteLine();
        }

        return 0;
    }

    private static void RenderToConsole(ShowcasePage page)
    {
        (int width, int height) = TerminalDetection.GetSize();
        var buffer = ScreenBuffer.Create(width, height);
        page.Render(buffer, new PageInput { Width = width, Height = height });
        PrintBuffer(buffer);
    }

    private static void PrintBuffer(ScreenBuffer buffer)
    {
        if (TerminalDetection.IsOutputInteractive())
        {
            var output = new StreamTerminalOutput(Console.OpenStandardOutput());

            // Anchor the frame below the cursor's current line so the text already on
            // screen (the prompt, command output) is never overwritten, save the
            // cursor so it can be handed back after the run, and end with a newline
            // so the next shell prompt starts at column 1.
            output.SaveCursor();
            var diff = new FrameDiff();
            diff.SetTargetRowOffset(1);
            diff.SetEndWithNewline(true);
            diff.Compute(ScreenBuffer.Create(buffer.Width, buffer.Height + 1), buffer, TerminalDetection.DetectColorMode(true));
            output.Write(diff.Bytes);
            output.RestoreCursor();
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

        RenderToConsole(selected);
        return 0;
    }
}