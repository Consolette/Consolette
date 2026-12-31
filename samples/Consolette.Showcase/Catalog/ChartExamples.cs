using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Bar charts and share charts.</summary>
public static class ChartExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Charts", "From objects", "Say which property is the label and which one is the value.",
            () => BarChart.From(servers, s => s.Name, s => s.Cpu)),
        Example.Of("Charts", "Own colors", "A color for one bar, the theme for the others.",
            () => new BarChart()
                .Add("Shop", 68.5)
                .Add("Blog", 18.2)
                .Add("Support", 5.4, Tone.Warning)),
        Example.Of("Charts", "Sorted, with a unit", "The scale can end at a value that you choose.",
            () => BarChart.From(servers, s => s.Name, s => s.Cpu)
                .Title("CPU")
                .Sorted()
                .Unit(" %")
                .Max(100)
                .Style(BarChartStyles.Trough)),
        Example.Of("Charts", "Below zero", "Negative values go to the left of a line.",
            () => new BarChart()
                .Add("January", 12.4)
                .Add("February", -3.1)
                .Add("March", 8.9)),
        Example.Of("Charts", "Share of the total", "Every bar shows its part of the sum.",
            () => new ShareChart()
                .Add("Storage", 450)
                .Add("Compute", 320)
                .Add("Network", 180)),
        Example.Of("Charts", "Several values", "Every value gets its own bar and its own color.",
            () => new BarChart()
                .Series("2025", "2026")
                .Add("Shop", 40, 52)
                .Add("Blog", 18, 12)),
        Example.Of("Charts", "Stacked", "The values of one label in one bar.",
            () => BarChart.From(suites, s => s.Name, ("Passed", s => s.Passed), ("Failed", s => s.Failed), ("Skipped", s => s.Skipped))
                .Colors("#4fd18b", "#ff6b7d", "#8f98b8")
                .Stacked()),
        Example.Of("Charts", "Stacked to 100 percent", "Every bar is full, so the parts can be compared.",
            () => BarChart.From(suites, s => s.Name, ("Passed", s => s.Passed), ("Failed", s => s.Failed), ("Skipped", s => s.Skipped))
                .Stacked(full: true)),
        Example.Of("Charts", "The largest ones", "The rest is added up in one bar.",
            () => BarChart.From(servers, s => s.Name, s => s.Cpu).Top(3, "all others")),
        Example.Of("Charts", "With percent", "The share of the total stands behind the number.",
            () => new BarChart().Add("Card", 640).Add("Invoice", 210).Add("Cash", 75).Percent()),
        Example.Of("Charts", "From a dictionary", "Names and numbers are enough.",
            () => BarChart.From(new Dictionary<string, int> { ["London"] = 42, ["Leeds"] = 17, ["Durham"] = 0 }).Sorted(),
            code: """
                var visits = new Dictionary<string, int> { ["London"] = 42, ["Leeds"] = 17, ["Durham"] = 0 };
                BarChart.From(visits).Sorted().Print();
                """),
        Example.Of("Charts", "Long labels", "Labels break into rows instead of ending with a sign.",
            () => new BarChart()
                .Add("Orders that were paid by card", 640)
                .Add("Orders with an invoice", 210)
                .WrapLabels()),
        .. Presets.Examples<BarChartStyle>("Charts", typeof(BarChartStyles), style => BarChart.From(servers, s => s.Name, s => s.Cpu).Style(style)),
        .. Presets.Examples<ShareChartStyle>("Charts", typeof(ShareChartStyles),
            style => new ShareChart()
                .Add("Storage", 450)
                .Add("Compute", 320)
                .Add("Network", 180)
                .Style(style), prefix: "Share: "),
    ];
}

/// <summary>Charts with standing bars.</summary>
public static class ColumnChartExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("ColumnChart", "One week", "The columns share the room that is there.",
            () => new ColumnChart()
                .Add("Mon", 820).Add("Tue", 932).Add("Wed", 901).Add("Thu", 934).Add("Fri", 1290).Add("Sat", 1330).Add("Sun", 420)),
        Example.Of("ColumnChart", "From objects", "The same call as for a bar chart.",
            () => ColumnChart.From(servers, s => s.Name, s => s.Cpu).Title("CPU").Unit("%")),
        Example.Of("ColumnChart", "Low", "Height sets the rows of the columns.",
            () => ColumnChart.From(servers, s => s.Name, s => s.Cpu).Height(3).Style(ColumnChartStyles.Gradient)),
        Example.Of("ColumnChart", "Good and bad", "A tone for a column that needs attention.",
            () => new ColumnChart()
                .Add("api", 41, Tone.Success)
                .Add("worker", 78, Tone.Warning)
                .Add("db", 97, Tone.Error)
                .Height(5)),
        Example.Of("ColumnChart", "Two charts", "Charts stand beside each other like every component.",
            () => new Columns(
                new ColumnChart().Title("Orders").Add("Q1", 12).Add("Q2", 18).Add("Q3", 9).Height(4),
                new ColumnChart().Title("Returns").Add("Q1", 2).Add("Q2", 1).Add("Q3", 3).Height(4).Style(ColumnChartStyles.Colorful))),
        .. Presets.Examples<ColumnChartStyle>("ColumnChart", typeof(ColumnChartStyles),
            style => ColumnChart.From(servers, s => s.Name, s => s.Cpu).Height(6).Style(style)),
    ];
}
