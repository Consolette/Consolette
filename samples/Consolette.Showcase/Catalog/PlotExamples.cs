using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Charts with lines.</summary>
public static class LineChartExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("LineChart", "A few numbers", "The scale gets round numbers, the line fills the width.",
            () => new LineChart().Add("Load", load)),
        Example.Of("LineChart", "Several lines", "A name for every line. The colors come from the theme.",
            () => LineChart.From(day, d => d.Time, ("CPU", d => d.Cpu), ("Memory", d => d.Memory))
                .Unit("%")),
        Example.Of("LineChart", "A limit", "What is above the limit gets its color.",
            () => LineChart.From(day, d => d.Time, d => d.Cpu)
                .Title("CPU on Monday")
                .Unit("%")
                .Limit(80, "too much")),
        Example.Of("LineChart", "Names beside the lines", "Good for a few lines, also without colors.",
            () => LineChart.From(day, d => d.Time, ("CPU", d => d.Cpu), ("Memory", d => d.Memory))
                .Legend(ChartLegend.Beside)
                .Max(100)
                .Width(60)
                .Style(LineChartStyles.Braille)),
        Example.Of("LineChart", "Missing values", "A null leaves a gap.",
            () => new LineChart()
                .Add("Visits", 31, 42, 38, null, null, 57, 61, 48)
                .Labels("Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun", "Mon")
                .Height(5)),
        Example.Of("LineChart", "Below zero", "Height sets the rows of the plot.",
            () => new LineChart()
                .Add("Oslo", -8, -6, -1, 5, 11, 15, 17, 16, 11, 6, 0, -5)
                .Labels("Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec")
                .Unit("°")
                .Height(6)
                .Width(60)
                .Style(LineChartStyles.Heavy)),
        Example.Of("LineChart", "Two areas", "The lower area stands in front of the higher one.",
            () => new LineChart()
                .Add("Orders", 12, 18, 25, 41, 52, 48, 60)
                .Add("Returns", 4, 6, 9, 8, 15, 22, 18)
                .Height(6)
                .Style(LineChartStyles.Area)),
        new Example
        {
            Component = "LineChart", Name = "While it runs", Description = "Add one value after the other. Last sets how many are shown.",
            Build = _ => Live(24),
            Steps = _ => Step.Work(200, [.. Enumerable.Range(1, 24).Select(Live)]),
            Code = """
                var chart = new LineChart().Max(100).Unit("%").Last(30).Height(5);
                UI.Live(area =>
                {
                    foreach (var point in day.Take(24))
                    {
                        area.Show(chart.Add("CPU", point.Cpu));
                        Thread.Sleep(200); // until the next value comes
                    }
                });
                """,
        },
        .. Presets.Examples<LineChartStyle>("LineChart", typeof(LineChartStyles),
            style => LineChart.From(day, d => d.Time, ("CPU", d => d.Cpu), ("Memory", d => d.Memory)).Height(6).Style(style)),
    ];

    private static UiComponent Live(int points) =>
        new LineChart().Max(100).Unit("%").Last(30).Height(5).Add("CPU", day.Take(points).Select(p => p.Cpu));
}

/// <summary>Charts with points.</summary>
public static class ScatterChartExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("ScatterChart", "From objects", "Say which number goes to the right and which one goes up.",
            () => ScatterChart.From(requests, r => r.Size, r => r.Time)),
        Example.Of("ScatterChart", "Groups", "Every group gets its own color.",
            () => ScatterChart.From(requests, r => r.Size, r => r.Time, r => r.Cached ? "cached" : "direct")
                .Unit(" ms")
                .Width(60)),
        Example.Of("ScatterChart", "Trend", "The straight line that fits the points best.",
            () => ScatterChart.From(requests.Where(r => !r.Cached), r => r.Size, r => r.Time)
                .Title("Size and time")
                .Unit(" ms")
                .Trend()
                .Width(60)),
        Example.Of("ScatterChart", "A limit", "The same limits as in a line chart.",
            () => ScatterChart.From(requests, r => r.Size, r => r.Time)
                .Limit(150, "too slow")
                .Style(ScatterChartStyles.Shapes)),
        Example.Of("ScatterChart", "Own points", "Points are pairs of numbers.",
            () => new ScatterChart()
                .Add("Small", (1, 3), (2, 4), (3, 4))
                .Add("Large", (6, 9), (7, 8), (8, 9.5))
                .Height(5)
                .Style(ScatterChartStyles.Stems)),
        .. Presets.Examples<ScatterChartStyle>("ScatterChart", typeof(ScatterChartStyles),
            style => ScatterChart.From(requests, r => r.Size, r => r.Time, r => r.Cached ? "cached" : "direct").Width(60).Style(style)),
    ];
}

/// <summary>Grids of colors.</summary>
public static class HeatmapExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Heatmap", "From objects", "The row, the column and the value. Items of the same cell are added up.",
            () => Heatmap.From(visits, v => v.Day, v => v.Hour, v => v.Count)),
        Example.Of("Heatmap", "A year", "One square for every day, one column for every week.",
            () => Heatmap.Year(2026, date => Commits(date)).Title("Commits in 2026")),
        Example.Of("Heatmap", "Some weeks", "Days takes any first and last day.",
            () => Heatmap.Days(new DateOnly(2026, 9, 1), new DateOnly(2026, 12, 28), date => Commits(date))
                .Style(HeatmapStyles.Glow)),
        Example.Of("Heatmap", "A matrix", "Values around zero get two colors.",
            () => Heatmap.From(new double[,] { { 1, 0.6, -0.4 }, { 0.6, 1, 0.1 }, { -0.4, 0.1, 1 } })
                .Rows("Price", "Size", "Age")
                .Columns("Price", "Size", "Age")),
        Example.Of("Heatmap", "Own colors", "From the lowest to the highest value.",
            () => Heatmap.From(visits, v => v.Day, v => v.Hour, v => v.Count)
                .Colors("#23304d", "#ff9e3d", "#ffe9b0")
                .Legend(false)),
        .. Presets.Examples<HeatmapStyle>("Heatmap", typeof(HeatmapStyles),
            style => Heatmap.From(visits, v => v.Day, v => v.Hour, v => v.Count).Style(style)),
    ];
}

/// <summary>Dials and other instruments.</summary>
public static class GaugeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Gauge", "One value", "From 0 to 100, if you say nothing else.",
            () => new Gauge("Disk", 72).Unit("%")),
        Example.Of("Gauge", "Zones", "A zone starts at a value. Everything below the first one is good.",
            () => new Gauge("Disk", 93)
                .Unit("%")
                .Zones((70, Tone.Warning), (90, Tone.Error))),
        Example.Of("Gauge", "From objects", "The gauges share their columns.",
            () => Gauge.From(servers, s => s.Name, s => s.Cpu)
                .Zones((60, Tone.Warning), (90, Tone.Error))
                .Style(GaugeStyles.Blocks)),
        Example.Of("Gauge", "Dials beside each other", "As many in a row as fit into the window.",
            () => new Gauge()
                .Add("Disk", 72)
                .Add("Memory", 41)
                .Unit("%")
                .Zones((70, Tone.Warning), (90, Tone.Error))
                .Style(GaugeStyles.Arc)),
        Example.Of("Gauge", "Another range", "Range sets the two ends.",
            () => new Gauge("Outside", 21.5).Range(-20, 40).Unit(" °C").Style(GaugeStyles.Meter)),
        Example.Of("Gauge", "In a pane", "A gauge stands in everything, like every component.",
            () => new Gauge("Speed", 88).Range(0, 200).Style(GaugeStyles.Needle).InPane("Engine")),
        .. Presets.Examples<GaugeStyle>("Gauge", typeof(GaugeStyles),
            style => new Gauge("Disk", 76).Unit("%").Zones((70, Tone.Warning), (90, Tone.Error)).Style(style)),
    ];
}
