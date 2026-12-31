namespace Consolette.Playground.Dashboards;

/// <summary>A website or another service that has to answer.</summary>
public sealed record Service(string Name, string Address);

/// <summary>One answer of a service.</summary>
/// <param name="Time">When it was asked.</param>
/// <param name="Milliseconds">How long the answer took.</param>
/// <param name="Problem">What was wrong, or null.</param>
public sealed record Answer(DateTime Time, double Milliseconds, string? Problem = null);

/// <summary>Asks nothing itself, it shows whether services answer: how often, how fast, and what happened.</summary>
public sealed class Uptime(IReadOnlyList<Service> services)
{
    private const double Slow = 500;

    private readonly List<Answer>[] _answers = [.. services.Select(_ => new List<Answer>())];
    private readonly List<(DateTime Time, Tone Tone, string Text)> _events = [];

    /// <summary>True while the picture stands still.</summary>
    public bool IsPaused { get; private set; }

    /// <summary>Stops the picture, or goes on.</summary>
    public void Pause() => IsPaused = !IsPaused;

    /// <summary>Takes one answer of every service, in the order of the services.</summary>
    public Uptime Show(IReadOnlyList<Answer> answers)
    {
        if (IsPaused) return this;
        foreach ((int i, Answer answer) in answers.Index())
        {
            string? before = _answers[i].LastOrDefault()?.Problem;
            if (answer.Problem is { } problem && before is null) _events.Add((answer.Time, Tone.Error, $"{services[i].Name}: {problem}"));
            if (answer.Problem is null && before is not null) _events.Add((answer.Time, Tone.Success, $"{services[i].Name} answers again"));
            _answers[i].Add(answer);
            if (_answers[i].Count > 1000) _answers[i].RemoveAt(0);
        }

        return this;
    }

    /// <summary>The picture for a window of this size. What does not fit any more disappears, the most important part last.</summary>
    public UiComponent Draw(int width, int height)
    {
        bool wide = width >= 72;
        int beside = width >= 100 ? 3 : 2, cards = 5 * ((services.Count + beside - 1) / beside), state = wide ? 40 : width;
        // Without room for a card for every service there is a line for each.
        bool hasCards = wide && height - 1 - cards >= 7;
        int all = hasCards ? cards : services.Count + 2, rest = height - 1 - all, sum = rest >= 13 ? 9 : 7;

        return new Split("head", "sum", "services", "below").Style(SplitStyles.None)
            .Area("head", a => a.Size(1))
            .Area("sum", a => a.Size(sum).Columns("state", "times").Show(rest >= sum))
            .Area("state", a => a.Size(state))
            .Area("times", a => a.Show(wide))
            .Area("services", a => a.Size(all))
            .Area("below", a => a.Columns("events", "slow").Show(rest - sum >= 4))
            .Area("slow", a => a.Size(40).Show(wide))
            .Show("head", Head(width))
            .Show("state", State(sum - 2).InPane("Uptime"))
            .Show("times", Times(width - state - 14).InPane("Time for an answer"))
            .Show("services", hasCards ? new Grid().Gap(1).Cells(beside, services.Select((service, i) => Card(service, _answers[i], (width - beside + 1) / beside - 4))) : Lines(width).InPane("Services"))
            .Show("events", new Stack(_events.AsEnumerable().Reverse().Take(Math.Max(1, rest - sum - 2)).Select(Event)).InPane("What happened"))
            .Show("slow", Slowest(Math.Max(1, rest - sum - 2)).InPane("Slowest now"));
    }

    private Place Head(int width) => new Grid().Columns("*", GridColumn.Auto.Right()).Row(
        UI.Line().Accent($"{services.Count} {(services.Count == 1 ? "service" : "services")}").Muted(width < 60 ? "" : $"  asked {_answers[0].Count} {(_answers[0].Count == 1 ? "time" : "times")}"),
        UI.Line().Styled("● ", IsPaused ? Tone.Warning : Tone.Success).Text(IsPaused ? "paused  " : "live  ").Muted($"{_answers[0][^1].Time:HH:mm:ss}")).Pad(1);

    /// <summary>How often everything has answered, as a large number, and with more rows who does not answer now.</summary>
    private UiComponent State(int rows)
    {
        Banner percent = new Banner(UI.Line($"{_answers.Average(Percent):0.0}%")).Style(BannerStyles.Half with { Gradient = true });
        if (rows < 7) return percent;
        string[] silent = [.. services.Where((_, i) => _answers[i][^1].Problem is not null).Select(service => service.Name)];
        return new Stack(percent, "",
            silent.Length == 0 ? UI.Line().Success("Everything answers.") : UI.Line().Error($"{string.Join(", ", silent)} {(silent.Length == 1 ? "does" : "do")} not answer."));
    }

    /// <summary>The middle of all services that answer, one column for every time they were asked.</summary>
    private LineChart Times(int width) => new LineChart()
        .Add("all", Enumerable.Range(0, _answers[0].Count)
            .Select(moment => _answers.Select(of => of[moment]).Where(answer => answer.Problem is null).Select(answer => answer.Milliseconds).DefaultIfEmpty(0).Average()))
        .Last(Math.Max(2, width))
        .Min(0).Unit(" ms").Legend(ChartLegend.None)
        .Style(LineChartStyles.Area);

    private static StyledLine Event((DateTime Time, Tone Tone, string Text) what) =>
        UI.Line().Muted($"{what.Time:HH:mm:ss} ").Styled("● ", what.Tone).Text(what.Text).Shorten();

    private BarChart Slowest(int rows) =>
        BarChart.From(
            services.Zip(_answers, (service, answers) => (service.Name, Now: answers[^1])).Where(one => one.Now.Problem is null).OrderByDescending(one => one.Now.Milliseconds).Take(rows),
            one => one.Name, one => Math.Round(one.Now.Milliseconds))
            .Unit(" ms").Style(BarChartStyles.Gradient);

    private static double Percent(List<Answer> answers) => 100.0 * answers.Count(answer => answer.Problem is null) / answers.Count;

    private static UiComponent Card(Service service, List<Answer> answers, int width)
    {
        static Grid Ends(StyledLine left, StyledLine right) => new Grid().Columns("*", GridColumn.Auto.Right()).Row(left, right);
        return new Stack(
            Ends(UI.Line().Styled("● ", ToneOf(answers[^1])).Bold(service.Name).Shorten(), Speed(answers[^1])),
            Past(answers, width),
            Ends(UI.Line().Muted(service.Address).Shorten(), UI.Line().Muted($"{Percent(answers):0.0} %"))).InPane().Expand();
    }

    /// <summary>The same in one line for every service.</summary>
    private Table Lines(int width)
    {
        bool hasPercent = width >= 60;
        int name = services.Max(service => service.Name.Length), past = width - name - (hasPercent ? 28 : 19);
        var table = new Table().Column("Service").Column("Past", c => c.Share()).Column("Time", c => c.Right()).Style(TableStyles.Borderless).ShowHeader(false).Expand();
        if (hasPercent) table.Column("Uptime", c => c.Right());
        foreach ((Service service, List<Answer> answers) in services.Zip(_answers))
        {
            StyledLine[] cells = [UI.Line().Styled("● ", ToneOf(answers[^1])).Text(service.Name), Past(answers, past), Speed(answers[^1]), UI.Line().Muted($"{Percent(answers):0.0} %")];
            table.Row(hasPercent ? cells : cells[..3]);
        }

        return table;
    }

    private static StyledLine Speed(Answer now) => now.Problem is null ? UI.Line($"{now.Milliseconds:0} ms") : UI.Line().Error("no answer");

    /// <summary>One sign for every answer, the last one at the right.</summary>
    private static StyledLine Past(List<Answer> answers, int width)
    {
        var past = UI.Line();
        for (int i = Math.Max(1, width); i > 0; i--) _ = i > answers.Count ? past.Muted("▮") : past.Styled("▮", ToneOf(answers[^i]));
        return past;
    }

    private static Tone ToneOf(Answer answer) => answer.Problem is not null ? Tone.Error : answer.Milliseconds > Slow ? Tone.Warning : Tone.Success;
}
