using Consolette.Theming;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Bar charts and share charts.</summary>
public static class ChartExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Charts", Name = "From objects",
            Description = "Say which property is the label and which one is the value.",
            Build = _ => BarChart.From(servers, s => s.Name, s => s.Cpu).Build(),
            Code = """
                BarChart.From(servers, s => s.Name, s => s.Cpu).Print();
                """,
        },
        new()
        {
            Component = "Charts", Name = "Own colors",
            Description = "A color for one bar, the theme for the others.",
            Build = theme => new BarChart().Add("Shop", 68.5).Add("Blog", 18.2).Add("Support", 5.4, theme.Warning),
            Code = """
                new BarChart()
                    .Add("Shop", 68.5)
                    .Add("Blog", 18.2)
                    .Add("Support", 5.4, ThemeManager.Current.Warning)
                    .Print();
                """,
        },
        new()
        {
            Component = "Charts", Name = "Share of the total",
            Description = "Every bar shows its part of the sum.",
            Build = _ => new ShareChart().Add("Storage", 450).Add("Compute", 320).Add("Network", 180),
            Code = """
                new ShareChart()
                    .Add("Storage", 450)
                    .Add("Compute", 320)
                    .Add("Network", 180)
                    .Print();
                """,
        },
        .. Presets.Of<BarChartStyle>(typeof(BarChartStyles)).Select(p => new Example
        {
            Component = "Charts", Name = p.Name,
            Description = $"BarChartStyles.{p.Name}",
            Build = _ => BarChart.From(servers, s => s.Name, s => s.Cpu).Style(p.Style).Build(),
            Code = $"BarChart.From(servers, s => s.Name, s => s.Cpu).Style(BarChartStyles.{p.Name}).Print();",
        }),
        .. Presets.Of<ShareChartStyle>(typeof(ShareChartStyles)).Select(p => new Example
        {
            Component = "Charts", Name = $"Share: {p.Name}",
            Description = $"ShareChartStyles.{p.Name}",
            Build = _ => new ShareChart().Add("Storage", 450).Add("Compute", 320).Add("Network", 180).Style(p.Style),
            Code = $$"""
                new ShareChart()
                    .Add("Storage", 450)
                    .Add("Compute", 320)
                    .Add("Network", 180)
                    .Style(ShareChartStyles.{{p.Name}})
                    .Print();
                """,
        }),
    ];
}
