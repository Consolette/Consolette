namespace Consolette.Playground.Dashboards;

/// <summary>One commit of a repository.</summary>
public sealed record Commit(string Id, DateTime Time, string Author, string Title)
{
    /// <summary>The first word of the title: "feat(table): group rows" is a feat, "Fix the clock" is a fix.</summary>
    public string Kind => Title.Split([' ', ':', '(', '!'], 2)[0].ToLowerInvariant();
}

/// <summary>A file that a commit has changed, with the lines that came and the lines that went.</summary>
public sealed record ChangedFile(string Path, int Added, int Removed);

/// <summary>What a commit has changed: its files, and the lines that "git show" writes about them.</summary>
public sealed record Changes(IReadOnlyList<ChangedFile> Files, IReadOnlyList<string> Patch);

/// <summary>The history of a repository: a year of commits, who made them and when, and what every commit has changed.</summary>
/// <param name="name">The name of the repository.</param>
/// <param name="branch">The branch it stands on.</param>
/// <param name="changes">Finds what a commit has changed. It is asked only for the commit that the user is on.</param>
public sealed class GitHistory(string name, string branch, Func<Commit, Changes> changes)
{
    private IReadOnlyList<Commit> _all = [];
    private DateTime _now;
    private (string Id, Changes Changes)? _read;
    private DataGrid<Commit>? _commits;

    /// <summary>The list of the commits. It moves and searches by itself.</summary>
    public DataGrid<Commit> Commits => _commits ??= new DataGrid<Commit>([])
        .Column("Title", Title, c => c.Share().MinWidth(30))
        .Column("Author", c => c.Author)
        .Column("When", c => c.Time, c => c.Show(commit => UI.Line().Muted(Ago(commit.Time))).Right())
        .SearchBy(c => $"{c.Id} {c.Author} {c.Title}")
        .Style(TableStyles.Borderless)
        .Filter(false).ShowKeys(false);

    /// <summary>The commit whose changes stand beside the list. Null when there is no room for them.</summary>
    public Commit? Beside { get; private set; }

    /// <summary>The changes of one commit in the whole window, after <see cref="Open"/>. Up and down scroll them.</summary>
    public Pager? Page { get; private set; }

    /// <summary>Shows the changes of the current commit in the whole window.</summary>
    public void Open()
    {
        if (Commits.CurrentItem is { } commit) Page = new Pager(new Details(commit, ChangesOf(commit))).Title(commit.Id).Style(PagerStyles.Bare with { Frame = PaneStyles.Rounded });
    }

    /// <summary>Goes back to the history.</summary>
    public void Close() => Page = null;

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
        if (Page is not null) return new Split("head", "page").Style(SplitStyles.None).Area("head", a => a.Size(1)).Show("head", Head(width)).Show("page", Page);

        Beside = width >= 100 ? Commits.CurrentItem : null;
        int left = Beside is null ? width : width * 3 / 5;
        return new Split("head", "year", "below").Style(SplitStyles.None)
            .Area("head", a => a.Size(1))
            .Area("year", a => a.Size(10).Show(height >= 20))
            .Area("below", a => a.Columns("left", "commit"))
            .Area("left", a => a.Size(left).Rows("middle", "list"))
            .Area("middle", a => a.Size(8).Columns("people", "hours", "kinds").Show(height >= 32))
            .Area("hours", a => a.Size(left >= 110 ? 54 : 30).Show(left >= 72))
            .Area("kinds", a => a.Show(left >= 110))
            .Area("commit", a => a.Show(Beside is not null))
            .Show("head", Head(width))
            .Show("year", Year(width).InPane("Commits"))
            .Show("people", Bars(c => c.Author).InPane("People"))
            .Show("hours", Hours(left >= 110).InPane("Hours of the day"))
            .Show("kinds", Bars(c => c.Kind).InPane("Kinds"))
            .Show("list", Commits.InPane("History"))
            .Show("commit", Side(height));
    }

    /// <summary>The commit beside the list, with as many lines of its diff as there is room for.</summary>
    public UiComponent Side(int height) => Beside is { } commit ? new Details(commit, ChangesOf(commit), height).InPane($"<muted>{commit.Id}</>") : "";

    private Place Head(int width)
    {
        int people = _all.DistinctBy(c => c.Author).Count();
        string commits = _all.Count == 1 ? "1 commit" : $"{_all.Count:#,0} commits";
        return new Grid().Columns("*", GridColumn.Auto.Right()).Row(
            UI.Line().Accent(name).Muted(width < 60 ? UI.Line($"  {commits}") : UI.Line($"  {branch}, {commits} by {people} {(people == 1 ? "person" : "people")}")).Shorten(),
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

    /// <summary>The last answer is kept, because the picture is drawn again every second.</summary>
    private Changes ChangesOf(Commit commit)
    {
        if (_read?.Id != commit.Id) _read = (commit.Id, changes(commit));
        return _read.Value.Changes;
    }

    /// <summary>One commit with its files and the diff of every file.</summary>
    /// <param name="commit">The commit.</param>
    /// <param name="changes">What it has changed.</param>
    /// <param name="rows">The rows that somebody can see. No more is made, so the largest commit is as quick as a small one.</param>
    private sealed class Details(Commit commit, Changes changes, int rows = int.MaxValue) : UiPart
    {
        protected override UiComponent Build()
        {
            bool all = rows == int.MaxValue;
            DiffStyle style = all && Width >= 100 ? DiffStyles.SideBySide : DiffStyles.Unified;
            return new Stack([
                Title(commit),
                UI.Line().Muted($"{commit.Author}, {commit.Time:dddd d MMMM yyyy, HH:mm}"),
                "",
                Files(all ? changes.Files.Count : Math.Max(2, rows / 5)),
                .. ByFile(changes.Patch.Take(rows)).Where(HasLines).Select(file => new Stack("", DiffView.FromPatch(string.Join('\n', file)).Language(NameOf(file)).Style(style).Shorten(!all))),
            ]);
        }

        private Stack Files(int most)
        {
            double largest = changes.Files.Select(f => f.Added + f.Removed).DefaultIfEmpty(1).Max();
            var table = new Table().Column("File", c => c.Share()).Column("+", c => c.Right()).Column("-", c => c.Right()).Column("Lines", c => c.Width(Width >= 100 ? 30 : 10))
                .Style(TableStyles.Borderless).ShowHeader(false).Expand();
            foreach (ChangedFile file in changes.Files.Take(most))
            {
                table.Row(UI.Line().Text(file.Path).Shorten(), UI.Line().Success(file.Added > 0 ? $"+{file.Added}" : ""), UI.Line().Error(file.Removed > 0 ? $"−{file.Removed}" : ""),
                    new ProgressBar().Max(largest).Value(file.Added + file.Removed).Style(ProgressBarStyles.Neon with { ShowPercentage = false }));
            }

            return changes.Files.Count > most ? new Stack(table, UI.Line().Muted($"… and {changes.Files.Count - most:#,0} more")) : new Stack(table);
        }

        /// <summary>The lines of every file for itself, so each one gets the colors of its own language.</summary>
        private static IEnumerable<List<string>> ByFile(IEnumerable<string> patch)
        {
            List<string> file = [];
            foreach (string line in patch)
            {
                if (line.StartsWith("diff --git ", StringComparison.Ordinal) && file.Count > 0)
                {
                    yield return file;
                    file = [];
                }

                file.Add(line);
            }

            if (file.Count > 0) yield return file;
        }

        /// <summary>False for a picture, an empty file and a file that only got another name.</summary>
        private static bool HasLines(List<string> file) => file.SkipWhile(line => !line.StartsWith("@@", StringComparison.Ordinal)).Any(line => line.StartsWith('+') || line.StartsWith('-'));

        /// <summary>"Cart.cs" from "diff --git a/src/Cart.cs b/src/Cart.cs".</summary>
        private static string NameOf(List<string> file) => file[0][(file[0].LastIndexOf('/') + 1)..];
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
