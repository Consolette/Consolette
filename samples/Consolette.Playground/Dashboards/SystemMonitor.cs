namespace Consolette.Playground.Dashboards;

/// <summary>What a computer does at one moment.</summary>
/// <param name="Time">The time on its clock.</param>
/// <param name="Cores">How busy every core is, from 0 to 100.</param>
/// <param name="Memory">The memory, and more parts of it when the system tells them.</param>
/// <param name="Disks">The disks.</param>
/// <param name="Received">Bytes from the network in one second.</param>
/// <param name="Sent">Bytes to the network in one second.</param>
/// <param name="Processes">What runs.</param>
public sealed record ComputerMoment(DateTime Time, IReadOnlyList<double> Cores, IReadOnlyList<Room> Memory, IReadOnlyList<Room> Disks,
    double Received, double Sent, IReadOnlyList<ProcessRow> Processes);

/// <summary>A disk or a part of the memory, in bytes.</summary>
public sealed record Room(string Name, double Used, double Size)
{
    /// <summary>How full it is, from 0 to 100.</summary>
    public double Percent => Size > 0 ? Math.Clamp(Used / Size * 100, 0, 100) : 0;
}

/// <summary>One process. Its load is a share of the whole computer, from 0 to 100.</summary>
public sealed record ProcessRow(string Name, int Id, int Threads, double Memory, double Load);

/// <summary>Processor, memory, disks, network and processes of a computer. The picture fits into every window.</summary>
/// <param name="name">The name of the computer.</param>
/// <param name="about">A few words about it, for example how long it runs.</param>
public sealed class SystemMonitor(string name, string about)
{
    private readonly List<ComputerMoment> _past = [];
    private DataGrid<ProcessRow>? _processes;

    /// <summary>The list of the processes. It moves, sorts and searches by itself.</summary>
    public DataGrid<ProcessRow> Processes => _processes ??= new DataGrid<ProcessRow>([])
        .Column("Name", p => p.Name)
        .Column("Load", p => p.Load, c => c.Show(Bar).Share())
        .Column("%", p => p.Load, c => c.Format("0.0").MinWidth(4)) // room for 10.0 from the beginning, so nothing moves
        .Column("Memory", p => p.Memory, c => c.Bytes())
        .Column("Threads", p => p.Threads)
        .Column("Id", p => p.Id)
        .SortByDescending("Load")
        .Style(TableStyles.Borderless)
        .Filter(false).ViewOnly().ShowKeys(false);

    /// <summary>True while the picture stands still.</summary>
    public bool IsPaused { get; private set; }

    /// <summary>Stops the picture, or goes on.</summary>
    public void Pause() => IsPaused = !IsPaused;

    /// <summary>Takes a new moment. The picture shows it together with the ones before.</summary>
    public SystemMonitor Show(ComputerMoment now)
    {
        if (IsPaused || _past.LastOrDefault() == now) return this;
        if (_past.Count == 240) _past.RemoveAt(0);
        _past.Add(now);
        Processes.Replace(now.Processes);
        return this;
    }

    /// <summary>The picture for a window of this size. What does not fit any more disappears, the most important part last.</summary>
    public UiComponent Draw(int width, int height)
    {
        ComputerMoment now = _past[^1];
        bool wide = width >= 72, low = height < 32;
        int room = Math.Max(1, height - 1), side = wide ? Math.Max(30, width * 3 / 8) : width;
        int[][] cores = Together(now.Cores.Count, wide ? room * 3 / 8 - 1 : room / 7);
        bool showsCores = cores.Length > 0 && (wide || room >= 24);
        int curve = wide ? Math.Max(cores.Length, 4) + 2 : Math.Max(6, room / 4), below = showsCores && !wide ? cores.Length + 2 : 0;

        return new Split("head", "load", "middle", "processes").Style(SplitStyles.None)
            .Area("head", a => a.Size(1))
            .Area("load", a => (wide ? a.Columns("curve", "cores") : a.Rows("curve", "cores")).Size(curve + below))
            .Area("cores", a => a.Size(wide ? side : below).Show(showsCores))
            .Area("middle", a => a.Columns("memory", "disks", "network").Size(!wide ? 9 : low ? 6 : 7).Show(room >= (wide ? 20 : 34)))
            .Area("disks", a => a.Show(wide))
            .Area("processes", a => a.Show(room >= 12))
            .Show("head", Head(now, width))
            .Show("curve", Curve(wide && showsCores ? width - side : width).InPane($"Processor <muted>{Load(now):0}%</>"))
            .Show("cores", Cores(cores, side).InPane("Cores"))
            .Show("memory", Memory(now, !wide ? 7 : low ? 4 : 5).InPane($"Memory <muted>{now.Memory[0].Used:bytes}</>"))
            .Show("disks", new Stack(now.Disks.Take(low ? 4 : 3).Select(Bar)).Gap(low ? 0 : 1).InPane("Disks"))
            .Show("network", new Stack(Flow("↓", _past.Select(m => m.Received), width), Flow("↑", _past.Select(m => m.Sent), width)).Gap(low && wide ? 0 : 1).InPane("Network"))
            .Show("processes", Processes.InPane("Processes"));
    }

    private static double Load(ComputerMoment moment) => moment.Cores.DefaultIfEmpty(0).Average();

    private Place Head(ComputerMoment now, int width) => new Grid().Columns("*", GridColumn.Auto.Right()).Row(
        UI.Line().Accent(name).Muted(width < 60 ? "" : "  " + about),
        UI.Line().Styled("● ", IsPaused ? Tone.Warning : Tone.Success).Text(IsPaused ? "paused  " : "live  ").Muted($"{now.Time:HH:mm:ss}")).Pad(1);

    /// <summary>One column for every moment, so the curve moves to the left and keeps its form.</summary>
    private LineChart Curve(int width) => new LineChart()
        .Add("Load", _past.Select(Load))
        .Last(Math.Max(2, width - 10))
        .Min(0).Max(100).Unit("%")
        .Legend(ChartLegend.None)
        .Style(LineChartStyles.Area);

    /// <summary>One row for every core. When there are more cores than rows, some of them share one.</summary>
    private static int[][] Together(int cores, int rows) => [.. Enumerable.Range(0, cores).Chunk(Math.Max(1, (int)Math.Ceiling(cores / Math.Max(1.0, rows))))];

    /// <summary>Every moment is a step to the right: a quiet core is dark, a busy one glows. The numbers are the ones of now.</summary>
    private Grid Cores(int[][] rows, int width)
    {
        int steps = Math.Max(1, (width - 12) / 2);
        double Heat(int moment, int row) => moment < 0 ? 0 : rows[row].Average(core => _past[moment].Cores.ElementAtOrDefault(core));

        var heat = new double[rows.Length, steps];
        for (int row = 0; row < rows.Length; row++)
            for (int step = 0; step < steps; step++) heat[row, step] = Math.Round(Heat(_past.Count - steps + step, row) / 5) * 5; // a small change does not flicker
        return new Grid().Columns("*", GridColumn.Auto.Right()).Gap(1).Row(
            Heatmap.From(heat).Rows(rows.Select(cores => $"{cores[0] + 1}")).Min(0).Max(100).Legend(false)
                .Style(HeatmapStyles.Glow).Colors([UI.Theme.Surface, .. UI.Theme.Gradient.Colors]),
            new Stack(rows.Select((_, row) => UI.Line().Muted($"{Heat(_past.Count - 1, row):0}%"))));
    }

    private Stack Memory(ComputerMoment now, int rows)
    {
        int bars = Math.Min(3, now.Memory.Count), left = rows - bars;
        var past = new Sparkline(_past.TakeLast(60).Select(m => m.Memory[0].Used)).Style(SparklineStyles.Bars with { Height = Math.Max(1, left - 1) });
        return new Stack([.. now.Memory.Take(bars).Select(Bar), .. left > 1 ? [""] : Array.Empty<UiComponent>(), past]);
    }

    private static ProgressBar Bar(Room room) => new ProgressBar(room.Name.PadRight(6), room.Percent).Style(ProgressBarStyles.Neon);

    /// <summary>The process with the highest load has the longest bar.</summary>
    private ProgressBar Bar(ProcessRow process) => new ProgressBar().Max(Math.Max(1, _past[^1].Processes.Max(p => p.Load))).Value(process.Load)
        .Style(ProgressBarStyles.Neon with { ShowPercentage = false });

    /// <summary>The bytes of now, and beside them or below them how they were before.</summary>
    private static UiComponent Flow(string sign, IEnumerable<double> bytes, int width)
    {
        StyledLine now = UI.Line().Accent(sign).Text($" {bytes.Last():bytes}/s");
        var past = new Sparkline(bytes.TakeLast(60)).Style(SparklineStyles.Bars with { Height = width is >= 72 and < 100 ? 1 : 2 });
        return width < 100 ? new Stack(now, past) : new Grid().Columns(GridColumn.Size(11), "*").Gap(1).Row(now, past);
    }
}
