namespace Consolette.Playground.Dashboards;

/// <summary>One commit of a repository.</summary>
public sealed record Commit(string Id, DateTime Time, string Author, string Title)
{
    /// <summary>The first word of the title: "feat(table): group rows" is a feat, "Fix the clock" is a fix.</summary>
    public string Kind => Title.Split([' ', ':', '(', '!'], 2)[0].ToLowerInvariant();
}

/// <summary>A file that a commit has changed, with the lines that came and the lines that went.</summary>
public sealed record ChangedFile(string Path, int Added, int Removed);

/// <summary>The history of a repository: a year of commits, who made them and when, and every commit with its files.</summary>
/// <param name="name">The name of the repository.</param>
/// <param name="branch">The branch it stands on.</param>
/// <param name="files">Finds the files of a commit. It is asked only for the commit that the user is on.</param>
public sealed class GitHistory(string name, string branch, Func<Commit, IReadOnlyList<ChangedFile>> files)
{
    private IReadOnlyList<Commit> _all = [];
    private DateTime _now;
    private (string Id, IReadOnlyList<ChangedFile> Files) _open = ("", []);
    private DataGrid<Commit>? _commits;

    /// <summary>The list of the commits. It moves and searches by itself.</summary>
    public DataGrid<Commit> Commits => _commits ??= new DataGrid<Commit>([])
        .Column("Title", Title, c => c.Share().MinWidth(30))
        .Column("Author", c => c.Author)
        .Column("When", c => c.Time, c => c.Show(commit => UI.Line().Muted(Ago(commit.Time))).Right())
        .SearchBy(c => $"{c.Id} {c.Author} {c.Title}")
        .Style(TableStyles.Borderless)
        .Filter(false).ViewOnly().ShowKeys(false);

    /// <summary>Takes all commits, the newest first.</summary>
    public GitHistory Show(DateTime now, IReadOnlyList<Commit> commits)
    {
        _now = now;
        if (ReferenceEquals(commits, _all)) return this;
        _all = commits;
        Commits.Replace(commits);
        return this;
    }

    /// <summary>The picture for a window of this size. What does not fit any more disappears, the most important part last.</summary>
    public UiComponent Draw(int width, int height)
    {
        bool wide = width >= 100;
        Commit? commit = Commits.CurrentItem;
        return new Split("head", "year", "middle", "commits").Style(SplitStyles.None)
            .Area("head", a => a.Size(1))
            .Area("year", a => a.Size(10).Show(height >= 20))
            .Area("middle", a => a.Size(8).Columns("people", "hours", "kinds").Show(height >= 32))
            .Area("hours", a => a.Size(wide ? 54 : 30).Show(width >= 72))
            .Area("kinds", a => a.Show(wide))
            .Area("commits", a => a.Columns("list", "files"))
            .Area("list", a => a.Share(3))
            .Area("files", a => a.Share(2).Show(wide && commit is not null))
            .Show("head", Head(width))
            .Show("year", Year(width).InPane("Commits"))
            .Show("people", Bars(c => c.Author).InPane("People"))
            .Show("hours", Hours(wide).InPane("Hours of the day"))
            .Show("kinds", Bars(c => c.Kind).InPane("Kinds"))
            .Show("list", Commits.InPane("History"))
            .Show("files", commit is null ? "" : Files(commit).InPane($"<muted>{commit.Id}</>"));
    }

    private Place Head(int width)
    {
        int people = _all.DistinctBy(c => c.Author).Count();
        return new Grid().Columns("*", GridColumn.Auto.Right()).Row(
            UI.Line().Accent(name).Muted(width < 60 ? UI.Line($"  {_all.Count:#,0} commits") : UI.Line($"  {branch}, {_all.Count:#,0} commits by {people} {(people == 1 ? "person" : "people")}")).Shorten(),
            UI.Line().Success("● ").Text("live  ").Muted($"{_now:HH:mm:ss}")).Pad(1);
    }

    /// <summary>One square for every day, as many weeks as fit, at most a year.</summary>
    private Heatmap Year(int width)
    {
        DateOnly today = DateOnly.FromDateTime(_now), monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        Dictionary<DateOnly, int> days = _all.CountBy(c => DateOnly.FromDateTime(c.Time)).ToDictionary();
        return Heatmap.Days(monday.AddDays(-7 * (Math.Clamp((width - 8) / 2, 1, 53) - 1)), today, day => days.GetValueOrDefault(day))
            .Legend(false).Style(HeatmapStyles.Squares with { Glyphs = "■" }).Colors([UI.Theme.Border, .. UI.Theme.Gradient.Colors]);
    }

    private BarChart Bars(Func<Commit, string> what) =>
        BarChart.From(_all.CountBy(what).OrderByDescending(pair => pair.Value).Take(6), pair => pair.Key, pair => (double)pair.Value).Style(BarChartStyles.Gradient);

    /// <summary>One column for two hours, or for four of them.</summary>
    private ColumnChart Hours(bool wide)
    {
        int step = wide ? 2 : 4;
        ILookup<int, Commit> hours = _all.ToLookup(c => c.Time.Hour / step * step);
        return ColumnChart.From(Enumerable.Range(0, 24 / step).Select(i => i * step), hour => $"{hour}", hour => (double)hours[hour].Count()).Style(ColumnChartStyles.Gradient);
    }

    /// <summary>The title, the author and the files of one commit.</summary>
    private Stack Files(Commit commit)
    {
        if (_open.Id != commit.Id) _open = (commit.Id, files(commit));
        double most = _open.Files.Select(f => f.Added + f.Removed).DefaultIfEmpty(1).Max();
        var table = new Table().Column("File", c => c.Share()).Column("+", c => c.Right()).Column("-", c => c.Right()).Column("Lines", c => c.Width(12))
            .Style(TableStyles.Borderless).ShowHeader(false).Expand();
        foreach (ChangedFile file in _open.Files)
        {
            table.Row(UI.Line().Text(file.Path).Shorten(), UI.Line().Success(file.Added > 0 ? $"+{file.Added}" : ""), UI.Line().Error(file.Removed > 0 ? $"−{file.Removed}" : ""),
                new ProgressBar().Max(most).Value(file.Added + file.Removed).Style(ProgressBarStyles.Neon with { ShowPercentage = false }));
        }

        return new Stack(Title(commit), UI.Line().Muted($"{commit.Author}, {commit.Time:dddd d MMMM yyyy, HH:mm}"), "", table);
    }

    private static StyledLine Title(Commit commit) =>
        commit.Title.IndexOf(": ", StringComparison.Ordinal) is > 0 and < 24 and var end ? UI.Line().Accent(commit.Title[..end]).Text(commit.Title[end..]) : UI.Line().Text(commit.Title);

    private string Ago(DateTime time) => (_now - time) switch
    {
        { TotalMinutes: < 1 } => "now",
        { TotalHours: < 1 } past => $"{past.Minutes} min",
        { TotalDays: < 1 } past => $"{past.Hours} h",
        { TotalDays: < 30 } past => $"{past.Days} d",
        { TotalDays: < 365 } past => $"{past.Days / 30} mo",
        var past => $"{past.Days / 365} y",
    };
}
