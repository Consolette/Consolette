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
        var buffer = ScreenBuffer.Create(Columns, Rows);
        Chart(Columns, Rows).RenderComponent(buffer, 0, 0, Columns, Rows + 1);
        return buffer;
    }

    /// <summary>The same mountains with other measures. The line below them is one more row.</summary>
    public static ColumnChart Chart(int columns, int rows) => ColumnChart.From(Enumerable.Range(0, columns).Select(i => At((double)i * (Columns - 1) / (columns - 1))), _ => (StyledLine)"", value => value)
        .Style(ColumnChartStyles.Gradient with { Scale = false, ShowLabels = false, ShowValues = false }).Height(rows);

    /// <summary>The height at any place, also between two values.</summary>
    private static double At(double place)
    {
        int before = Math.Min((int)place, Values.Length - 2);
        return double.Lerp(Values[before], Values[before + 1], place - before);
    }
}
