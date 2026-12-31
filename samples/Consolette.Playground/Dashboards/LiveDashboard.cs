namespace Consolette.Playground.Dashboards;

/// <summary>A dashboard as the showcase and the website know it.</summary>
/// <param name="Name">One word, for an address and a file.</param>
/// <param name="Title">The name for people.</param>
/// <param name="Description">One sentence.</param>
/// <param name="Start">Begins it with numbers that are made up.</param>
public sealed record DashboardInfo(string Name, string Title, string Description, Func<LiveDashboard> Start)
{
    /// <summary>
    /// Goes from this picture of a film to the next one, a second later. The numbers of a history stay as they are, so somebody walks through
    /// it: down and back.
    /// </summary>
    public void Next(LiveDashboard live, int picture)
    {
        ArgumentNullException.ThrowIfNull(live);
        live.Next();
        if (Name == "commits" && picture % 2 == 1)
            live.Press(new ConsoleKeyInfo('\0', picture < LiveDashboard.Period / 2 ? ConsoleKey.DownArrow : ConsoleKey.UpArrow, false, false, false));
    }
}

/// <summary>A dashboard that runs without a console: it gets a moment, a key and a size, and gives a picture.</summary>
public sealed class LiveDashboard
{
    private readonly Action _next;
    private readonly Func<int, int, UiComponent> _draw;
    private readonly IKeyTaker? _list;
    private readonly Action? _pause;

    private LiveDashboard(Action next, Func<int, int, UiComponent> draw, IKeyTaker? list, Action? pause, params (string Key, string Text)[] keys) =>
        (_next, _draw, _list, _pause, Keys) = (next, draw, list, pause, keys);

    /// <summary>After so many moments the numbers that are made up begin again, without a jump.</summary>
    public const int Period = MadeUp.Period;

    /// <summary>Everything that the showcase and the website show.</summary>
    public static IReadOnlyList<DashboardInfo> All { get; } =
    [
        new("monitor", "System monitor", "Processor, memory, disks, network and processes of a computer.", () =>
        {
            var computer = new MadeUpComputer();
            return Of(new SystemMonitor("london-1", "12 cores, up 6 days 4 hours"), monitor => monitor.Show(computer.Read()), MadeUp.Period * 5);
        }),
        new("commits", "Git history", "A year of commits, who made them and when, and what every commit has changed.", () =>
        {
            int second = 0;
            return Of(new GitHistory("shop", "main", MadeUpRepository.FilesOf), history => history.Show(MadeUp.Start.AddSeconds(second++ % Period), MadeUpRepository.Commits), 1);
        }),
        new("traffic", "Web traffic", "How many requests a website gets, how fast it answers, and the last requests.", () =>
        {
            var log = new MadeUpLog();
            return Of(new WebTraffic("shop.example.com"), traffic =>
            {
                (DateTime now, IReadOnlyList<WebRequest> requests) = log.Read();
                traffic.Show(now, requests);
            }, MadeUp.Period * 3);
        }),
        new("uptime", "Uptime", "Which services answer, how fast they are, and what happened.", () =>
        {
            var services = new MadeUpServices();
            return Of(new Uptime(MadeUpServices.All), uptime => uptime.Show(services.Read()), MadeUpServices.Quiet + MadeUp.Period);
        }),
    ];

    /// <summary>Finds a dashboard by its name, or null.</summary>
    public static DashboardInfo? Find(string name) => All.FirstOrDefault(info => string.Equals(info.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>A monitor with its keys.</summary>
    public static LiveDashboard Of(SystemMonitor monitor, Action<SystemMonitor> next, int before = 0) => Begin(before, new LiveDashboard(
        () => next(monitor), monitor.Draw, monitor.Processes, monitor.Pause, ("↑↓", "move"), ("←→", "column"), ("s", "sort"), ("/", "find"), ("p", "pause")));

    /// <summary>A history with its keys.</summary>
    public static LiveDashboard Of(GitHistory history, Action<GitHistory> next, int before = 0) => Begin(before, new LiveDashboard(
        () => next(history), history.Draw, history.Commits, null, ("↑↓", "move"), ("/", "find")));

    private static LiveDashboard Of(WebTraffic traffic, Action<WebTraffic> next, int before) =>
        Begin(before, new LiveDashboard(() => next(traffic), traffic.Draw, null, traffic.Pause, ("p", "pause")));

    private static LiveDashboard Of(Uptime uptime, Action<Uptime> next, int before) =>
        Begin(before, new LiveDashboard(() => next(uptime), uptime.Draw, null, uptime.Pause, ("p", "pause")));

    /// <summary>A picture needs a past.</summary>
    private static LiveDashboard Begin(int moments, LiveDashboard dashboard)
    {
        for (int i = 0; i < moments; i++) dashboard.Next();
        return dashboard;
    }

    /// <summary>The keys that it knows.</summary>
    public IReadOnlyList<(string Key, string Text)> Keys { get; }

    /// <summary>True while the user types a filter: then letters are no commands, and Esc ends the filter.</summary>
    public bool IsTyping => _list is { IsTyping: true };

    /// <summary>Goes on to the next moment, normally once in a second.</summary>
    public void Next() => _next();

    /// <summary>Uses a key. False when it means nothing here.</summary>
    public bool Press(ConsoleKeyInfo key)
    {
        if (key.KeyChar != 'p' || IsTyping || _pause is null) return _list?.TakeKey(key) ?? false;
        _pause();
        return true;
    }

    /// <summary>The dashboard in a window of this size.</summary>
    public UiComponent Draw(int width, int height) => _draw(width, height);

    /// <summary>The same with a last line for the keys, as a program shows it.</summary>
    public UiComponent DrawWithKeys(int width, int height) => new Split("page", "keys").Style(SplitStyles.None)
        .Area("keys", area => area.Size(1))
        .Show("page", Draw(width, height - 1))
        .Show("keys", new KeyHelp([.. Keys.Select(key => (UI.Line().Text(key.Key), UI.Line().Text(key.Text)))]).Pad(1));
}
