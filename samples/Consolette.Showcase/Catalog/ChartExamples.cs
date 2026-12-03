using System.Reflection;
using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>Bar charts, share charts and data binding via From&lt;T&gt;.</summary>
public static class ChartExamples
{
    private sealed record ServiceLoad(string Name, double Cpu);

    private static readonly ServiceLoad[] Loads =
    [
        new("api", 82), new("worker", 45), new("cache", 67), new("db", 91),
    ];

    public static IReadOnlyList<Example> All { get; } =
    [
        .. BuildBarStyleExamples(),
        new()
        {
            Component = "Charts",
            Name = "Share chart",
            NameMarker = "Share",
            Description = "ShareChart shows proportions of a whole.",
            Build = _ => new ShareChart()
                .Add("Static", 42)
                .Add("Dynamic", 33)
                .Add("Media", 25),
            Code = """
                var chart = new ShareChart()
                    .Add("Static", 42)
                    .Add("Dynamic", 33)
                    .Add("Media", 25);
                UI.Print(chart);
                """,
        },
        new()
        {
            Component = "Charts",
            Name = "From<T> binding",
            NameMarker = "From",
            Description = "BarChart.From builds a chart from objects and a property selector.",
            Build = _ => BarChart
                .From(Loads, s => s.Name, s => s.Cpu)
                .Style(BarChartStyles.ByValue)
                .Build(),
            Code = """
                var chart = BarChart
                    .From(Loads, s => s.Name, s => s.Cpu)
                    .Style(BarChartStyles.ByValue)
                    .Build();
                UI.Print(chart);
                """,
        },
    ];

    private static List<Example> BuildBarStyleExamples()
    {
        var examples = new List<Example>();
        foreach (PropertyInfo property in typeof(BarChartStyles).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (property.PropertyType != typeof(BarChartStyle) || property.Name == "All") continue;
            BarChartStyle style = (BarChartStyle)property.GetValue(null)!;
            string name = property.Name;
            examples.Add(new()
            {
                Component = "Charts",
                Name = name,
                Description = $"BarChartStyles.{name}",
                Build = _ => new BarChart()
                    .Add("api", 82)
                    .Add("worker", 45)
                    .Add("cache", 67)
                    .Add("db", 91)
                    .WithStyle(style),
                Code = $$"""
                    var chart = new BarChart()
                        .Add("api", 82)
                        .Add("worker", 45)
                        .Add("cache", 67)
                        .Add("db", 91);
                    UI.Print(chart.WithStyle(BarChartStyles.{{name}}));
                    """,
            });
        }
        return examples;
    }

    private static BarChart SampleChart(BarChartStyle? style = null)
    {
        var chart = new BarChart()
            .Add("api", 82)
            .Add("worker", 45)
            .Add("cache", 67)
            .Add("db", 91);
        if (style is not null) chart = chart.WithStyle(style);
        return chart;
    }

}