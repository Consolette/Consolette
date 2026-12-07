using Xunit;

namespace Consolette.Tests;

/// <summary>A heatmap as the text a reader sees. The colors have their own tests.</summary>
public sealed class HeatmapTests
{
    [Fact]
    public void From_objects_adds_up_the_same_cell() =>
        Shown.Is("""
                 8  9  10
            Mon  5  ·  9
            Tue  ·  4  ·
                0 ░░▒▒▒▓▓▓██ 9
            """, Heatmap.From(new[] { ("Mon", 8, 2.0), ("Mon", 8, 3.0), ("Mon", 10, 9.0), ("Tue", 9, 4.0) }, i => i.Item1, i => i.Item2, i => i.Item3), 40);

    [Fact]
    public void A_matrix_with_two_colors() =>
        Shown.Is("""
                  Price  Size
            Price   1.0  -0.5
            Size   -0.5   1.0
                  -1 █▓▓▒░░▒▓▓█ 1
            """, Heatmap.From(new double[,] { { 1, -0.5 }, { -0.5, 1 } }).Rows("Price", "Size").Columns("Price", "Size"), 40);

    [Fact]
    public void Shades() =>
        Shown.Is("""
            a  ░░░░▒▒▒▒
            語 ▒▒▓▓▓▓▓▓
            c  ▓▓ ·████
               0 ░▒▓█ 10
            """, Heatmap.From(new double[,] { { 0, 1, 2, 3 }, { 4, 5, 6, 7 }, { 8, double.NaN, 9, 10 } }).Rows("a", "語", "c").Style(HeatmapStyles.Shades), 40);

    [Fact]
    public void Some_weeks() =>
        Shown.Is("""
                Nov       Dec
            Mon   ■ ■ ■ ■ ■ ▫ ▫ ▫ ▫
                  ■ ■ ■ ■ ■ ■ ■ ■
            Wed   ■ ■ ■ ■ ■ ■ ■ ■
                  ■ ■ ■ ■ ■ ■ ■ ■
            Fri   ■ ■ ■ ■ ■ ■ ■ ■
                  ▫ ▫ ▫ ▫ ■ ■ ■ ■
                ■ ■ ■ ■ ■ ■ ■ ■ ■
                0 ▫■■■■ 6
            """, Heatmap.Days(new DateOnly(2026, 11, 1), new DateOnly(2026, 12, 28), d => d.Day % 7), 40);

    [Fact]
    public void A_year_continues_below_when_it_is_too_narrow() =>
        Shown.Is("""
                Jan Feb Mar  Apr May  Jun
            Mon  ▫▫▫▫■■■■■■■■■■■■■■■■■■■■■■
                 ▫▫▫▫■■■■■■■■■■■■■■■■■■■■■■
            Wed  ▫▫▫▫■■■■■■■■■■■■■■■■■■■■■
                ▫▫▫▫▫■■■■■■■■■■■■■■■■■■■■■
            Fri ▫▫▫▫▫■■■■■■■■■■■■■■■■■■■■■
                ▫▫▫▫▫■■■■■■■■■■■■■■■■■■■■■
                ▫▫▫▫■■■■■■■■■■■■■■■■■■■■■■
                Jul Aug  Sep Oct Nov  Dec
            Mon  ■■■■■■■■■■■■■■■■■■■■■■■■■■
                 ■■■■■■■■■■■■■■■■■■■■■■■■■■
            Wed ■■■■■■■■■■■■■■■■■■■■■■■■■■■
                ■■■■■■■■■■■■■■■■■■■■■■■■■■■
            Fri ■■■■■■■■■■■■■■■■■■■■■■■■■■
                ■■■■■■■■■■■■■■■■■■■■■■■■■■
                ■■■■■■■■■■■■■■■■■■■■■■■■■■
                0 ▫■■■■ 12
            """, Heatmap.Year(2026, d => d.Month), 34);

    [Fact]
    public void Ascii() =>
        Shown.Is("""
            a ..::--==
            b **##%%@@
              0 .:-=+*#%@ 7
            """, Heatmap.From(new double[,] { { 0, 1, 2, 3 }, { 4, 5, 6, 7 } }).Rows("a", "b").Style(HeatmapStyles.Ascii), 40);

    [Fact]
    public void Very_narrow() =>
        Shown.Is("""
            ░░▒▒
            ▓▓██
            0 ░░▒…
            """, Heatmap.From(new double[,] { { 0, 1, 2, 3 }, { 4, 5, 6, 7 } }).Rows("long name", "b"), 6);

    [Fact]
    public void No_data() =>
        Shown.Is("""
            (no data)
            """, Heatmap.From(new double[0, 0]), 24);

    [Fact]
    public void Every_preset_has_its_own_look() =>
        Shown.Presets<HeatmapStyle>(typeof(HeatmapStyles), s => Heatmap.From(new double[,] { { 0, 1, 2, 3 }, { 4, 5, 6, 7 }, { 8, 9, 10, 11 } }).Style(s));

    [Fact]
    public void Weekdays_start_with_monday_and_missing_hours_are_filled()
    {
        var items = new[] { (Day: DayOfWeek.Sunday, Hour: 9), (Day: DayOfWeek.Monday, Hour: 12) };
        string[] rows = Shown.Text(Heatmap.From(items, i => i.Day, i => i.Hour, _ => 1)).Split('\n');
        Assert.Matches("^ +9 +10 +11 +12$", rows[0]);
        Assert.StartsWith("Mon", rows[1]);
        Assert.StartsWith("Sun", rows[2]);
    }

    [Fact]
    public void A_year_has_seven_rows_and_the_same_height_with_other_values()
    {
        int height = Heatmap.Year(2026, _ => 1).Measure(80).Height;
        Assert.Equal(9, height); // the months, seven days and the legend
        Assert.Equal(height, Heatmap.Year(2026, d => d.Day == 1 ? null : d.DayOfYear).Measure(80).Height);
        Assert.Equal(height - 1, Heatmap.Year(2026, _ => 1).Legend(false).Measure(80).Height);
    }

    [Fact]
    public void Own_colors_go_from_the_lowest_to_the_highest_value()
    {
        string ansi = Heatmap.From(new double[,] { { 0, 10 } }).Colors("#000000", "#ff0000").Legend(false).ToAnsi(20);
        Assert.Contains("2;255;0;0", ansi);
        Assert.Contains("2;0;0;0", ansi);
    }
}
