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
        new() { Component = "Charts", Name = "Share chart", NameMarker = "Share", Description = "ShareChart shows proportions of a whole.", Render = RenderShare },
        new() { Component = "Charts", Name = "From<T> binding", NameMarker = "From", Description = "BarChart.From builds a chart from objects and a property selector.", Render = RenderFrom },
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
                Render = theme => RenderBarWithStyle(style, theme),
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

    // <example:RenderBarWithStyle>
    private static ScreenBuffer RenderBarWithStyle(BarChartStyle style, UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(60, 24);
        SampleChart(style).Render(buffer, 0, 0, theme);
        return buffer;
    }

    // </example:RenderBarWithStyle>
    // <example:RenderShareOrFrom>
    // <example:Share>
    private static ScreenBuffer RenderShare(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(60, 12);
        var chart = new ShareChart()
            .Add("Static", 42)
            .Add("Dynamic", 33)
            .Add("Media", 25);
        chart.Render(buffer, 0, 0, theme);
        return buffer;
    }
    // </example:Share>

    // <example:From>
    private static ScreenBuffer RenderFrom(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(60, 12);
        BarChart chart = BarChart
            .From(Loads, s => s.Name, s => s.Cpu)
            .Style(BarChartStyles.ByValue)
            .Build();
        chart.Render(buffer, 0, 0, theme);
        return buffer;
    }
    // </example:From>
    // </example:RenderShareOrFrom>
}