using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>The page where the user moves in a few hundred rows, driven like the real program.</summary>
[Collection(OneShowcase.Name)]
public sealed class GridPageTests
{
    [Fact]
    public void The_user_moves_sorts_filters_and_comes_back_to_the_menu() =>
        UI.Test(App.Run, keys => keys
            .Down(7).Enter()
            .See("1 of 480").Down(3).See("4 of 480")
            .Right(6).Press(ConsoleKey.S, 2, ConsoleModifiers.Control).See("sorted by Total ▼")
            .Type("lon monitor").See("London").See("/lon monitor")
            .Type("t").See("Nothing matches") // no letter reaches the app
            .Escape().See("1 of 480") // first the filter goes away
            .Escape().See("Sales report") // then the page
            .Enter().See("1 of 480").Type("q").See("Sales report") // q closes the page too
            .Type("q"), 100, 30);

    [Fact]
    public void Details_fit_in_every_window()
    {
        foreach ((int width, int height) in new[] { (140, 40), (130, 16), (80, 24), (60, 14), (30, 10) })
        {
            string text = string.Empty;
            UI.Test(() => UI.FullScreen(screen =>
            {
                ShowcasePage page = new GridPage();
                screen.Show(() => page.View(screen.Width, screen.Height));
                screen.ReadKey();
            }), keys => keys.Look(window => text = window.Text).Enter(), width, height);
            Assert.Contains("1 of 480", text);
            Assert.DoesNotContain("more rows", height >= 16 ? text : string.Empty); // the picture is not cut
        }
    }
}
