namespace Consolette.Playground.Dashboards;

/// <summary>One line of the access log of a web server.</summary>
public sealed record WebRequest(DateTime Time, string Method, string Page, int Answer, double Milliseconds, string Visitor);

/// <summary>What happens on a website: how many requests, how fast the answers are, which pages, and the last requests.</summary>
/// <param name="name">The name of the website.</param>
public sealed class WebTraffic(string name)
{
    private static readonly int[] Limits = [2000, 1000, 500, 250, 120, 60, 30, 15, 8, 4]; // milliseconds, from the top of the picture

    private readonly List<WebRequest> _requests = [], _waiting = [];
    private DateTime _now;

    /// <summary>True while the picture stands still.</summary>
    public bool IsPaused { get; private set; }

    /// <summary>Stops the picture, or goes on.</summary>
    public void Pause() => IsPaused = !IsPaused;

    /// <summary>Takes the new requests. The ones of the last two minutes stay.</summary>
    public WebTraffic Show(DateTime now, IEnumerable<WebRequest> requests)
    {
        _waiting.AddRange(requests); // nothing is lost while the picture stands still
        if (IsPaused) return this;
        _now = now;
        _requests.AddRange(_waiting);
        _waiting.Clear();
        _requests.RemoveAll(request => now - request.Time > TimeSpan.FromMinutes(2));
        return this;
    }

    /// <summary>The picture for a window of this size. What does not fit any more disappears, the most important part last.</summary>
    public UiComponent Draw(int width, int height)
    {
        bool wide = width >= 72;
        ILookup<int, WebRequest> seconds = _requests.ToLookup(request => (int)(_now - request.Time).TotalSeconds);
        int cards = width >= 100 ? 4 : wide ? 3 : 2, side = wide ? width * 2 / 5 : width, charts = Math.Max(6, Math.Min(Limits.Length + 2, height * 2 / 5));
        int above = height >= 22 ? 4 : 0, rows = Math.Max(1, height - 1 - above - charts - 2);

        return new Split("head", "cards", "charts", "lists").Style(SplitStyles.None)
            .Area("head", a => a.Size(1))
            .Area("cards", a => a.Size(above).Show(above > 0))
            .Area("charts", a => a.Size(charts).Columns("requests", "times"))
            .Area("times", a => a.Size(side).Show(wide))
            .Area("lists", a => a.Columns("pages", "last"))
            .Area("pages", a => a.Size(side).Show(wide))
            .Show("head", Head(width))
            .Show("cards", new Grid().Columns([.. Enumerable.Repeat(GridColumn.Share(), cards)]).Gap(1).Row([.. Cards(seconds).Take(cards)]))
            .Show("requests", Requests(seconds, Math.Max(2, (wide ? width - side : width) - 9)).InPane("Requests a second"))
            .Show("times", Times(seconds, charts - 2, Math.Max(1, (side - 11) / 2)).InPane("Answer time"))
            .Show("pages", Pages(rows).InPane("Pages"))
            .Show("last", Last(width, rows).InPane("Last requests"));
    }

    private Place Head(int width) => new Grid().Columns("*", GridColumn.Auto.Right()).Row(
        UI.Line().Accent(name).Muted(width < 72 ? UI.Line() : UI.Line($"  {_requests.Count:#,0} requests in 2 minutes")),
        UI.Line().Styled("● ", IsPaused ? Tone.Warning : Tone.Success).Text(IsPaused ? "paused  " : "live  ").Muted($"{_now:HH:mm:ss}")).Pad(1);

    private static double[] Each(ILookup<int, WebRequest> seconds, int count, Func<IEnumerable<WebRequest>, double> value) =>
        [.. Enumerable.Range(1, count).Reverse().Select(second => value(seconds[second]))];

    /// <summary>Every card compares the last ten seconds with the ten before.</summary>
    private static IEnumerable<UiComponent> Cards(ILookup<int, WebRequest> seconds)
    {
        static double Middle(IEnumerable<WebRequest> some) => some.Select(r => r.Milliseconds).Order().ElementAtOrDefault(some.Count() / 2);
        static double Failed(IEnumerable<WebRequest> some) => some.Any() ? 100.0 * some.Count(r => r.Answer >= 400) / some.Count() : 0;

        StatCard Card(string title, Func<IEnumerable<WebRequest>, double> value, Func<double, StyledLine> text, bool downIsGood = false)
        {
            double now = value(Enumerable.Range(1, 10).SelectMany(s => seconds[s])), before = value(Enumerable.Range(11, 10).SelectMany(s => seconds[s]));
            return new StatCard(title, text(now)).Change(before > 0 ? Math.Round((now - before) / before * 100) : 0, downIsGood).Trend(Each(seconds, 24, value)).Expand();
        }

        yield return Card("Requests/s", some => some.Count(), count => UI.Line($"{count / 10:0.0}"));
        yield return Card("Answer time", Middle, time => UI.Line($"{time:0} ms"), downIsGood: true);
        yield return Card("Failed", Failed, percent => UI.Line($"{percent:0.0} %"), downIsGood: true);
        yield return Card("Visitors", some => some.DistinctBy(r => r.Visitor).Count(), count => UI.Line($"{count:#,0}"));
    }

    private static LineChart Requests(ILookup<int, WebRequest> seconds, int width) => new LineChart()
        .Add("requests", Each(seconds, width, some => some.Count()))
        .Min(0).Legend(ChartLegend.None)
        .Style(LineChartStyles.Area);

    /// <summary>One row for every speed, slow at the top. The more requests, the brighter the field.</summary>
    private static Heatmap Times(ILookup<int, WebRequest> seconds, int rows, int steps)
    {
        int[] limits = Limits[^Math.Min(rows, Limits.Length)..];
        var heat = new double[limits.Length, steps];
        for (int step = 0; step < steps; step++)
        {
            foreach (WebRequest request in seconds[steps - step])
                heat[Math.Max(0, Array.FindLastIndex(limits, limit => request.Milliseconds <= limit)), step]++;
        }

        return Heatmap.From(heat).Rows(limits.Select(limit => limit < 1000 ? $"{limit} ms" : $"{limit / 1000} s")).Legend(false)
            .Style(HeatmapStyles.Glow).Colors([UI.Theme.Surface, .. UI.Theme.Gradient.Colors]);
    }

    private BarChart Pages(int rows) =>
        BarChart.From(_requests.CountBy(r => r.Page).OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).Take(rows), pair => pair.Key, pair => (double)pair.Value)
            .Style(BarChartStyles.Gradient);

    private Table Last(int width, int rows)
    {
        var table = new Table().Column("Time").Column("Method").Column("Page", c => c.Share()).Column("Answer").Column("ms", c => c.Right())
            .Style(TableStyles.Borderless).ShowHeader(false).Expand();
        foreach (WebRequest r in _requests.TakeLast(rows).Reverse())
        {
            Tone tone = r.Answer switch { < 300 => Tone.Success, < 400 => Tone.Info, < 500 => Tone.Warning, _ => Tone.Error };
            table.Row(UI.Line().Muted(width < 60 ? $"{r.Time:mm:ss}" : $"{r.Time:HH:mm:ss}"), UI.Line().Muted(r.Method), r.Page, UI.Line().Styled($"{r.Answer}", tone), UI.Line($"{r.Milliseconds:0}"));
        }

        return table;
    }
}
