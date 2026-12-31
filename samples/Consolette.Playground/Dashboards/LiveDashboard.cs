namespace Consolette.Playground.Dashboards;

/// <summary>A dashboard as the showcase and the website know it.</summary>
/// <param name="Name">One word, for an address and a file.</param>
/// <param name="Title">The name for people.</param>
/// <param name="Description">One sentence.</param>
/// <param name="Start">Begins it with numbers that are made up.</param>
public sealed record DashboardInfo(string Name, string Title, string Description, Func<LiveDashboard> Start)
{
    /// <summary>
    /// The numbers of a history stay as they are, so in a film somebody walks through it. A sign is a second: down, up, open a commit, scroll in
    /// it, and go back with x. In the end everything is as in the beginning.
    /// </summary>
    internal const string Walk = ".d.d.d.d..o.ssssssss..x..d.d.d.d.u.u.u.u.u.u.u.u";

    /// <summary>Goes from this picture of a film to the next one, a second later.</summary>
    public void Next(LiveDashboard live, int picture)
    {
        ArgumentNullException.ThrowIfNull(live);
        live.Next();
        if (Name != "commits") return;
        (ConsoleKey key, int times) = Walk[picture] switch
        {
            'd' => (ConsoleKey.DownArrow, 1),
            'u' => (ConsoleKey.UpArrow, 1),
            'o' => (ConsoleKey.Enter, 1),
            's' => (ConsoleKey.DownArrow, 2),
            'x' => (ConsoleKey.Escape, 1),
            _ => (default, 0),
        };
        for (int i = 0; i < times; i++) live.Press(new ConsoleKeyInfo('\0', key, false, false, false));
    }
}

/// <summary>A dashboard that runs without a console: it gets a moment, a key and a size, and gives a picture.</summary>
public sealed class LiveDashboard
{
    private readonly Action _next;
    private readonly Func<int, int, UiComponent> _draw;
    private readonly IKeyTaker? _list;
    private readonly Action? _pause;
    private readonly GitHistory? _history;
    private readonly (string Key, string Text)[] _keys;

    private LiveDashboard(Action next, Func<int, int, UiComponent> draw, IKeyTaker? list, Action? pause, params (string Key, string Text)[] keys) =>
        (_next, _draw, _list, _pause, _keys) = (next, draw, list, pause, keys);

    private LiveDashboard(Action next, GitHistory history) : this(next, (width, height) => Draw(history, width, height), history.Commits, null, ("↑↓", "move"), ("Enter", "show the diff"), ("/", "find"))
    {
        _history = history;
        // The changes already stand beside the list, or there is no room for them: then the click opens them.
        history.Commits.OnClick(commit =>
        {
            if (history.Beside is null || history.Beside == commit) history.Open();
        });
    }

    /// <summary>The diff beside the list ends with the window. A click on it shows all of it.</summary>
    private static UiComponent Draw(GitHistory history, int width, int height)
    {
        UiComponent picture = history.Draw(width, height);
        if (history.Page is null && history.Beside is not null) ((Split)picture).Show("commit", history.Side(height).OnClick(history.Open));
        return picture;
    }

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
        new("commits", "Git history", "A year of commits, who made them and when, and the diff of every commit.", () =>
        {
            int second = 0;
            return Of(new GitHistory("shop", "main", MadeUpRepository.ChangesOf), history => history.Show(MadeUp.Start.AddSeconds(second++ % Period), MadeUpRepository.Commits), 1);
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
    public static LiveDashboard Of(GitHistory history, Action<GitHistory> next, int before = 0) => Begin(before, new LiveDashboard(() => next(history), history));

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

    /// <summary>The keys that it knows now.</summary>
    public IReadOnlyList<(string Key, string Text)> Keys => IsOpen ? [("↑↓", "scroll"), ("/", "find"), ("Esc", "back")] : _keys;

    /// <summary>True while the changes of a commit fill the window. Esc goes back.</summary>
    public bool IsOpen => _history?.Page is not null;

    /// <summary>True while the user types a filter: then letters are no commands, and Esc ends the filter.</summary>
    public bool IsTyping => Part is { IsTyping: true };

    /// <summary>What gets the keys.</summary>
    private IKeyTaker? Part => _history?.Page ?? _list;

    /// <summary>Goes on to the next moment, normally once in a second.</summary>
    public void Next() => _next();

    /// <summary>Uses a key. False when it means nothing here.</summary>
    public bool Press(ConsoleKeyInfo key)
    {
        if (_history?.Page is { } page)
        {
            if (!page.HandleKey(key)) _history.Close();
            return true;
        }

        if (_history is not null && key.Key == ConsoleKey.Enter) // also after a search, for the commit that was found
        {
            _history.Open();
            return true;
        }

        if (key.KeyChar != 'p' || IsTyping || _pause is null) return _list?.TakeKey(key) ?? false;
        _pause();
        return true;
    }

    /// <summary>A click in the picture of <see cref="DrawWithKeys"/>: on a row, on the head of a column or on the name of a key.</summary>
    public void Click(int column, int row, int width, int height) => UI.Test(() => UI.FullScreen(screen =>
    {
        screen.Mouse();
        screen.Show(() => DrawWithKeys(width, height));
        ConsoleKeyInfo key = screen.ReadKey();
        if (key != default && !Press(key)) screen.Use(key); // the parts find out themselves what was hit
    }), keys => keys.Click(column, row), width, height);

    /// <summary>The dashboard in a window of this size.</summary>
    public UiComponent Draw(int width, int height) => _draw(width, height);

    /// <summary>The same with a last line for the keys, as a program shows it.</summary>
    public UiComponent DrawWithKeys(int width, int height) => new Split("page", "keys").Style(SplitStyles.None)
        .Area("keys", area => area.Size(1))
        .Show("page", Draw(width, height - 1))
        .Show("keys", new KeyHelp([.. Keys.Select(key => (UI.Line().Text(key.Key), UI.Line().Text(key.Text)))]).Pad(1));
}
