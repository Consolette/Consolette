namespace Consolette.Tests;

/// <summary>Charts with missing names, missing values, only zeros and very many values.</summary>
public class ChartGapTests
{
    [Fact]
    public void Gauges_beside_each_other_do_not_all_need_a_name()
    {
        string text = Shown.Text(new Gauge().Add("CPU", 41).Add("", 78).Style(GaugeStyles.Needle));
        Assert.Contains("CPU", text);
        Assert.Contains("78", text);
        foreach (GaugeStyle style in GaugeStyles.All)
        {
            foreach (int width in new[] { 60, 20, 7, 1 })
            {
                Shown.Text(new Gauge().Add("CPU", 41).Add("", 78).Style(style), width);
                Shown.Text(new Gauge().Add("", 41).Add("CPU", 78).Style(style), width);
            }
        }
    }

    [Fact]
    public void Gauges_can_show_only_the_largest_values() =>
        Shown.Is("""
            b      ▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▱▱▱▱  80
            c      ▰▰▰▰▰▰▰▰▰▰▱▱▱▱▱▱▱▱▱▱  50
            Others ▰▰▰▰▰▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱  23
            """, new Gauge().Add("a", 20).Add("b", 80).Add("c", 50).Add("d", 3).Top(2), 31);

    [Fact]
    public void A_missing_value_does_not_hide_the_other_parts()
    {
        Shown.Is("""
            a ███████████████████████████ 5 (100.0%)
            b  –
            """, new ShareChart().Add("a", 5).Add("b", double.NaN), 40);
        Shown.Is("""
            a ███████████████████████████ 5 (100.0%)
            b  –
            """, new ShareChart().Add("a", 5).Add("b", double.PositiveInfinity), 40);
        foreach (ShareChartStyle style in ShareChartStyles.All)
        {
            string text = Shown.Text(new ShareChart().Add("api", 3).Add("web", 1).Add("gone", double.NaN).Style(style));
            Assert.Contains("api", text);
            Assert.DoesNotContain("NaN", text);
        }
    }

    [Fact]
    public void A_missing_value_is_no_part_of_the_others() =>
        Assert.Contains("Others", Shown.Text(new ShareChart().Add("a", 5).Add("b", 3).Add("c", 1).Add("d", double.NaN).Top(2)));

    [Fact]
    public void A_missing_value_does_not_hide_the_percents_of_the_bars()
    {
        string text = Shown.Text(new BarChart().Add("a", 3).Add("b", 1).Add("c", double.NaN).Percent());
        Assert.Contains("3 (75%)", text);
        Assert.Contains("1 (25%)", text);
        Assert.DoesNotContain("NaN%", text);
    }

    [Fact]
    public void Missing_values_are_said_in_words()
    {
        UI.Plain = true;
        try
        {
            Assert.Equal("a: 5 (100.0%)\nb: no value", Shown.Text(new ShareChart().Add("a", 5).Add("b", double.NaN)));
            Assert.Equal("a: 5 (100%)\nb: no value", Shown.Text(new BarChart().Add("a", 5).Add("b", double.NaN).Percent()));
        }
        finally
        {
            UI.Plain = false;
        }
    }

    [Fact]
    public void A_quiet_time_is_quiet()
    {
        var first = new DateOnly(2026, 1, 1);
        string zero = Shown.Text(Heatmap.Days(first, first.AddDays(58), _ => 0)), one = Shown.Text(Heatmap.Days(first, first.AddDays(58), day => day == first ? 1 : 0));
        Assert.DoesNotContain("■", zero);
        Assert.Contains("▫", zero);
        Assert.Equal(1, one.Split('\n')[..^1].Sum(row => row.Count(c => c == '■')));
        Assert.Contains("■", Shown.Text(Heatmap.Days(first, first.AddDays(58), _ => 4))); // every day the same work
    }

    [Theory]
    [InlineData(1)]
    [InlineData(9998)]
    [InlineData(9999)]
    public void A_calendar_reaches_to_both_ends_of_time(int year)
    {
        foreach (int width in new[] { 12, 30, 80, 200 })
        {
            string text = Heatmap.Year(year, _ => 1).ToText(width);
            Assert.Contains("Dec", text, StringComparison.Ordinal);
            Assert.Equal(year % 4 == 0 ? 366 : 365, text.Count(c => c == '■') - Heatmap.Days(DateOnly.MinValue, DateOnly.MinValue, _ => 1).ToText(width).Count(c => c == '■') + 1);
        }

        Assert.Contains("■", Heatmap.Days(DateOnly.MaxValue.AddDays(-1), DateOnly.MaxValue, day => day.Day).ToText(60), StringComparison.Ordinal);
    }

    [Fact]
    public void Many_bars_are_drawn_fast()
    {
        var chart = new BarChart();
        for (int i = 0; i < 40_000; i++) chart.Add($"{i}", i);
        Speed.AssertFast(1500, () => chart.Measure(80));
    }
}
