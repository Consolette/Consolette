using Xunit;

namespace Consolette.Tests;

/// <summary>A scatter chart as the text a reader sees.</summary>
public sealed class ScatterChartTests
{
    [Fact]
    public void Two_groups() =>
        Shown.Is("""
                • Small   • Large
            10 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈•┈┈┈┈┈┈┈┈
               │                       •   •
               │
             5 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
               │    •   •   •
               │
             0 └┬───┬───┬───┬───┬───┬──┬───┬───┬───┬───┬
                0   1   2   3   4   5  6   7   8   9  10
            """, new ScatterChart().Add("Small", (1, 3), (2, 4), (3, 4)).Add("Large", (6, 9), (7, 8), (8, 9.5)).Height(6), 44);

    [Fact]
    public void Trend_and_limit() =>
        Shown.Is("""
            10 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈•┈┈┈┈┈┈┈┈
               │                       • ⢀⣀⠤⠒⠊⠉
             8 ┤╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌•╌╌╌╌╌╌ max ╌
               │               ⢀⣀⠤⠒⠊⠁
             5 ┤┈┈┈┈┈┈┈┈┈┈⢀⡠⠤⠒⠉⠁┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
               │     ⢀⡠⠤•⠉⠁ •
               │    •⠁
               │
             0 └┬───┬───┬───┬───┬───┬──┬───┬───┬───┬───┬
                0   1   2   3   4   5  6   7   8   9  10
            """, new ScatterChart().Add("", (1, 3), (2, 4), (3, 4), (6, 9), (7, 8), (8, 9.5)).Trend().Limit(8, "max").Height(8), 44);

    [Fact]
    public void Stems() =>
        Shown.Is("""
            10 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈●
               │                                   │
             5 ┤┈┈┈┈┈┈┈┈┈┈┈┈●┈┈┈┈┈●┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈│
               │      ●     │     │                │
             0 └┬─────┬─────┬─────┬────┬─────┬─────┬
                0     1     2     3    4     5     6
            """, new ScatterChart().Add("", (1, 3), (2, 4), (3, 4), (6, 9)).Height(4).Style(ScatterChartStyles.Stems), 40);

    [Fact]
    public void Ascii() =>
        Shown.Is("""
                o a   x b
            10 +. . . . . . . . . . . . . . x . . .
               |                                 x
             5 +. . . . .o. . o . . . . . . . . . .
               |     o
             0 ++----+---+----+----+---+----+----+--
                0    1   2    3    4   5    6    7
            """, new ScatterChart().Add("a", (1, 3), (2, 4), (3, 4)).Add("b", (6, 9), (7, 8)).Height(4).Style(ScatterChartStyles.Ascii), 40);

    [Fact]
    public void One_point() =>
        Shown.Is("""
            5.0 ┤┈┈┈┈┈┈┈┈┈•┈┈┈┈┈┈┈┈┈
                │
            2.5 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
                │
              0 └┬───┬──┬───┬──┬───┬
                 0   2  4   6  8  10
            """, new ScatterChart().Add("", (5, 5)).Height(4), 24);

    [Fact]
    public void No_series() =>
        Shown.Is("""
            (no data)
            """, new ScatterChart(), 24);

    [Fact]
    public void Every_preset_has_its_own_look() =>
        Shown.Presets<ScatterChartStyle>(typeof(ScatterChartStyles), s => new ScatterChart().Add("a", (1, 1), (1, 1), (2, 5), (3, 3)).Add("b", (2, 2), (4, 4)).Style(s));

    [Fact]
    public void Groups_come_from_the_items()
    {
        var items = new[] { (X: 1, Y: 2, Kind: "old"), (X: 2, Y: 3, Kind: "new"), (X: 3, Y: 1, Kind: "old") };
        string text = Shown.Text(ScatterChart.From(items, i => i.X, i => i.Y, i => i.Kind));
        Assert.Contains("• old   • new", text);
    }

    [Fact]
    public void A_value_that_is_no_number_is_left_out() =>
        Assert.Equal(Shown.Text(new ScatterChart().Add("a", (1, 1), (2, 2))), Shown.Text(new ScatterChart().Add("a", (1, 1), (double.NaN, 5), (2, 2))));
}
