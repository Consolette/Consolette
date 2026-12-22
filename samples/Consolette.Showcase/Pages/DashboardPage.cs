using System.Diagnostics;

namespace Consolette.Showcase;

/// <summary>A monitor for servers that never stands still. The numbers are made up, four new ones every second.</summary>
public sealed class DashboardPage : ShowcasePage
{
    private const int Points = 60;

    private static readonly (string Name, string Place, double Base)[] Servers =
        [("api-1", "London", 44), ("api-2", "London", 71), ("worker-1", "Durham", 28), ("worker-2", "Durham", 35), ("cache-1", "Leeds", 58), ("db-1", "Bolton", 66)];

    private static readonly (Tone Tone, string Text)[] Events =
    [
        (Tone.Success, "GET /orders 200 in 12 ms"), (Tone.Success, "POST /cart 201 in 31 ms"), (Tone.Info, "cache-1 removed 412 old entries"),
        (Tone.Success, "GET /products 200 in 8 ms"), (Tone.Warning, "db-1 needed 840 ms for one question"), (Tone.Success, "GET /orders/77 200 in 14 ms"),
        (Tone.Error, "api-2 did not answer, asked again"), (Tone.Success, "POST /login 200 in 45 ms"), (Tone.Info, "worker-1 started the job \"invoices\""),
    ];

    private readonly Stopwatch _clock = new();

    public override string Name => "dashboard";
    public override string Title => "Server monitor";
    public override string Description => "Live numbers in areas that follow the size of the window.";
    public override bool IsAnimated => _clock.IsRunning;

    public override void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key != ConsoleKey.Spacebar) return;
        if (_clock.IsRunning) _clock.Stop();
        else _clock.Start();
    }

    /// <summary>A value that moves like a real one: slow waves with small steps on top.</summary>
    private static double Wave(double middle, double size, int time, int seed) => Math.Round(Math.Clamp(
        middle + size * (0.6 * Math.Sin((time + seed * 17) / 11.0) + 0.3 * Math.Sin((time + seed * 5) / 3.7) + 0.1 * Math.Sin((time + seed) * 2.3)), 0, 100), 1);

    private static double[] History(double middle, double size, int time, int seed, int count = Points) =>
        [.. Enumerable.Range(time - count + 1, count).Select(t => Wave(middle, size, t, seed))];

    public override UiComponent Draw(int width, int height)
    {
        if (_clock.Elapsed == TimeSpan.Zero) _clock.Start();
        int time = (int)(_clock.Elapsed.TotalSeconds * 4);
        bool paused = !_clock.IsRunning;
        return new Split("head", "body", "foot").Style(SplitStyles.None)
            .Area("head", head => head.Size(1))
            .Area("foot", foot => foot.Size(1))
            .Show("head", new Grid().Columns("*", GridColumn.Auto.Right())
                .Row(UI.Line().Accent("Server monitor").Muted("  3 cities, 6 servers").Pad(1), UI.Line().Styled(paused ? "paused" : "● live", paused ? Tone.Warning : Tone.Success).Pad(1)))
            .Show("body", Body(width, Math.Max(1, height - 2), time))
            .Show("foot", Keys(width, ("Esc", "back"), ("Space", paused ? "go on" : "pause"), ("t", "theme"), (":", "go to"), ("q", "quit")))
            .Height(height);
    }

    public override UiComponent Preview(int width, int height) => Body(width, height, 0).Height(height);

    private static Split Body(int width, int height, int time)
    {
        // Less important areas disappear when the window gets small.
        int cards = height >= 16 ? 5 : 0, below = height >= 22 ? (height - cards) * 2 / 5 : 0, main = height - cards - below;
        bool wide = width >= 76;
        double users = Wave(62, 30, time, 3);
        return new Split("cards", "main", "below").Style(SplitStyles.None)
            .Area("cards", area => area.Size(cards).Show(cards > 0))
            .Area("main", area => area.Size(main).Columns("load", "servers"))
            .Area("below", area => area.Show(below > 0).Columns("events", "cities"))
            .Area("load", area => area.Share(3))
            .Area("servers", area => area.Share(2).Show(wide))
            .Area("events", area => area.Share(3))
            .Area("cities", area => area.Share(2).Show(wide))
            .Show("cards", new Grid().Columns([.. Enumerable.Repeat(GridColumn.Share(), wide ? 4 : 2)]).Row([.. Cards(time, users).Take(wide ? 4 : 2)]))
            .Show("load", new LineChart()
                .Add("CPU", History(52, 40, time, 1)).Add("Memory", History(60, 14, time, 2))
                .Min(0).Max(100).Unit("%").Height(Math.Max(2, main - 4)).Limit(90, "limit").InPane("Load"))
            .Show("servers", ServerTable(time).InPane("Servers"))
            .Show("events", Log(time, below - 2).InPane("Events"))
            .Show("cities", BarChart.From(Servers.GroupBy(s => s.Place), g => g.Key, g => Math.Round(g.Sum(s => Wave(s.Base, 20, time, s.Name.Length)) * 7))
                .Style(BarChartStyles.Gradient).InPane("Requests by city"));
    }

    private static IEnumerable<UiComponent> Cards(int time, double users)
    {
        yield return new StatCard("Requests/s", $"{Wave(60, 30, time, 5) * 21:#,0}").Trend(History(60, 30, time, 5, 24)).Expand();
        yield return new StatCard("Answer time", $"{Wave(30, 18, time, 7):0} ms").Trend(History(30, 18, time, 7, 24)).Expand();
        yield return new StatCard("Errors", $"{Wave(4, 4, time, 9):0.0} %").Trend(History(4, 4, time, 9, 24)).Expand();
        yield return new StatCard("Visitors", $"{users * 14:#,0}").Trend(History(62, 30, time, 3, 24)).Expand();
    }

    private static Table ServerTable(int time)
    {
        var table = new Table().Column("Name").Column("Load", c => c.Share()).Style(TableStyles.Minimal).Expand();
        foreach ((int i, var server) in Servers.Index())
            table.Row(server.Name, new ProgressBar("", Wave(server.Base, 45, time, i + 11)).Style(ProgressBarStyles.Traffic));
        return table;
    }

    private static Stack Log(int time, int rows)
    {
        var log = new Stack();
        int last = time / 3 + 20;
        var start = new TimeSpan(10, 41, 0);
        for (int i = last - Math.Max(1, rows) + 1; i <= last; i++)
        {
            (Tone tone, string text) = Events[i * 7 % Events.Length];
            log.Add(UI.Line().Muted($"{start + TimeSpan.FromSeconds(i):hh\\:mm\\:ss} ").Styled("● ", tone).Text(text).Shorten());
        }

        return log;
    }
}
