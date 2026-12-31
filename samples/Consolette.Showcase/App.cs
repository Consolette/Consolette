namespace Consolette.Showcase;

/// <summary>
/// The program: the menu and the pages share one window. Esc goes back to the menu, which still has the same
/// selection and search. A page stays alive, so it is as the user left it.
/// </summary>
public static class App
{
    /// <summary>As often as the library draws what moves. Slower, and a fast spinner would leave out pictures.</summary>
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(50);

    /// <summary>Runs until the user quits with q, Esc in the menu, or Ctrl+C.</summary>
    public static void Run()
    {
        Pages.Renew();
        var menu = new MenuPage();
        ShowcasePage page = menu;
        Palette commands = Commands(Open, menu);
        UI.FullScreen(screen =>
        {
            screen.Mouse();
            using var ctrlC = new CtrlC();
            while (true)
            {
                screen.Show(() => page.View(screen.Width, screen.Height));
                ctrlC.IsKey = page.HasMark;
                // A page that moves is drawn again without a key.
                if ((page.IsAnimated ? screen.ReadKey(Frame) : screen.ReadKey()) is not { } key) continue;

                // Ctrl+P works everywhere. ":" does too, but where the user types an answer it is a letter.
                if (commands.OpenWith(page.IsTyping ? ["Ctrl+P"] : ["Ctrl+P", ":"]).Run(key)) continue;

                if (page == menu)
                {
                    menu.HandleKey(key);
                    if (menu.IsClosed) return;
                    if (menu.TakeOpened() is { } opened) Open(opened);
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

        void Open(ShowcasePage next)
        {
            next.Open();
            page = next;
        }
    }

    /// <summary>Everything the program can do, in one list to search: every page and every theme.</summary>
    private static Palette Commands(Action<ShowcasePage> open, MenuPage menu)
    {
        var commands = new Palette("Go to").Placeholder("a page or a theme").Add("Menu", () => open(menu));
        foreach (IGrouping<string, ShowcasePage> group in Pages.All.GroupBy(page => page.Group))
        {
            commands.Group(group.Key, list =>
            {
                foreach (ShowcasePage page in group) list.Add(page.Title, () => open(page));
            });
        }

        return commands.Group("Themes", list =>
        {
            foreach ((string name, UiTheme theme) in ThemeNames.All) list.Add(name, () => UI.Theme = theme);
        });
    }
}
