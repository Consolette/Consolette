using Consolette.Rendering;

namespace Consolette.Showcase.Catalog.Site;

/// <summary>The picture that stands for a theme on the start page: columns in the colors of its charts, without a line below them.</summary>
internal static class ThemeSample
{
    private const int Rows = 5;
    private static readonly double[] Values = [18, 26, 38, 55, 72, 88, 96, 90, 74, 58, 47, 42, 48, 60, 76, 85, 80, 64, 46, 32, 24, 28, 40, 58, 77, 92, 84, 66];

    public static int Columns => Values.Length;

    public static ScreenBuffer Draw(UiTheme theme)
    {
        using IDisposable scope = ThemeManager.Use(theme);
        ColumnChart chart = ColumnChart.From(Values, _ => (StyledLine)"", value => value)
            .Style(ColumnChartStyles.Gradient with { Scale = false, ShowLabels = false, ShowValues = false }).Height(Rows);
        var buffer = ScreenBuffer.Create(Columns, Rows);
        chart.RenderComponent(buffer, 0, 0, Columns, Rows + 1);
        return buffer;
    }
}
