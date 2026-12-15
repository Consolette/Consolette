namespace Consolette.Showcase;

/// <summary>
/// The program: the menu and the pages share one window. Esc goes back to the menu, which still has the same
/// selection and search. A page stays alive, so it is as the user left it.
/// </summary>
public static class App
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(100);

    /// <summary>Runs until the user quits with q, Esc in the menu, or Ctrl+C.</summary>
    public static void Run()
    {
        var menu = new MenuPage();
        ShowcasePage page = menu;
        UI.FullScreen(screen =>
        {
            while (true)
            {
                screen.Show(() => page.View(screen.Width, screen.Height));
                // A page that moves is drawn again without a key.
                if ((page.IsAnimated ? screen.ReadKey(Frame) : screen.ReadKey()) is not { } key) continue;

                if (page == menu)
                {
                    menu.HandleKey(key);
                    if (menu.IsClosed) return;
                    page = menu.TakeOpened() ?? page;
                }
                else if (key.Key == ConsoleKey.Escape && !page.HandlesEscape)
                {
                    page = menu;
                }
                else if (page.IsTyping)
                {
                    page.HandleKey(key);
                    if (page.TakeClosed()) page = menu;
                }
                else if (key.Key == ConsoleKey.Q)
                {
                    return;
                }
                else if (key.Key == ConsoleKey.T)
                {
                    Look.Next(key.Modifiers.HasFlag(ConsoleModifiers.Shift) ? -1 : 1);
                }
                else
                {
                    page.HandleKey(key);
                }
            }
        });
    }
}
