using Consolette.Rendering;

namespace Consolette.Showcase;

/// <summary>
/// Entry point of the showcase application. Handles --list, --page, --all, --serve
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

        if (args.Contains("--serve"))
        {
            return Serve(network: args.Contains("--network"));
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
        buffer.Print();
    }

    /// <summary>The same program as a page in the browser, for several people at the same time.</summary>
    private static int Serve(bool network)
    {
        DashboardPage.ShowsThisComputer = false;
        UI.Serve(App.Run, server =>
        {
            server.Title("Consolette");
            if (network) server.Network(); // phones and other computers too
        }).GetAwaiter().GetResult();
        return 0;
    }

    private static int RunInteractive()
    {
        App.Run();
        return 0;
    }
}
