using Xunit;

namespace Consolette.Tests;

/// <summary>What a chart does with values that are close to each other, too many, in a strange order or of another type.</summary>
public class ChartValuesTests
{
    /// <summary>The numbers at the left side of a chart, from the top to the bottom.</summary>
    private static string[] Scale(UiComponent chart, int width = 40) =>
        [.. chart.ToText(width).Split('\n').Where(row => row.Contains('┤') || row.Contains('└')).Select(row => row[..row.IndexOfAny(['┤', '└'])].Trim())];

    // ------------------------------------------------------------------ the scale

    [Fact]
    public void A_scale_never_has_the_same_number_twice()
    {
        Assert.Equal(["5,000,003,000", "5,000,002,000", "5,000,001,000"], Scale(new LineChart().Add("", 5_000_001_000.0, 5_000_003_000.0).Height(5)));
        foreach ((double low, double high) in ((double, double)[])[(1_000_001, 1_000_004), (100_000.001, 100_000.004), (1.0000001, 1.0000004), (3e20, 3.00001e20), (1e-7, 1.00001e-7), (2.5e6, 7.5e6), (-1_000_004, -1_000_001)])
        {
            string[] numbers = Scale(new LineChart().Add("", low, high).Height(9), 60);
            Assert.True(numbers.Length > 1 && numbers.Distinct().Count() == numbers.Length, string.Join(" | ", numbers));
        }

        Assert.Contains("1.5M", Scale(new LineChart().Add("", 0.0, 1_500_000.0).Height(9)));
    }

    // ------------------------------------------------------------------ columns

    [Fact]
    public void Many_columns_share_the_width_and_no_peak_is_lost()
    {
        ColumnChart Year(int peak) => ColumnChart.From(Enumerable.Range(1, 365), day => "day " + day, day => day == peak ? 100 : 1);
        foreach (int peak in (int[])[1, 40, 200, 365])
        {
            string[] rows = Year(peak).Height(6).ToText(60).Split('\n');
            string top = rows.First(row => row.Contains('█'));
            Assert.InRange(top.IndexOf('█') / 60.0, (peak - 1) / 365.0 - 0.06, (peak - 1) / 365.0 + 0.06);
        }

        string labels = Year(200).Height(6).ToText(60).TrimEnd().Split('\n')[^1];
        Assert.StartsWith("day 1 ", labels.TrimStart(), StringComparison.Ordinal);
        Assert.All(labels.Split("  ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), label => Assert.Matches(@"^day \d+$", label));
        Assert.All(new[] { 200, 60, 20, 8, 3, 1 }, width => Assert.All(Year(9).ToText(width).Split('\n'), row => Assert.True(CharacterWidth.Width(row.TrimEnd()) <= width)));
    }

    [Fact]
    public void Narrow_columns_have_whole_names_or_the_letters_of_the_months()
    {
        Assert.Matches(@"^d1 +d\d+ .*d\d+$", ColumnChart.From(Enumerable.Range(1, 40), day => "d" + day, day => day).ToText(60).TrimEnd().Split('\n')[^1].TrimEnd());
        string[] months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
        Assert.Equal("JFMAMJJASOND", ColumnChart.From(months, month => month, month => month.Length).ToText(12).TrimEnd().Split('\n')[^1]);
    }

    // ------------------------------------------------------------------ times

    [Fact]
    public void Times_with_different_clocks_stand_at_their_moment()
    {
        // The same three moments, one hour apart from each other. In the second list the clock goes back by one hour.
        DateTimeOffset start = new(2026, 10, 25, 1, 0, 0, TimeSpan.FromHours(2));
        DateTimeOffset[] same = [start, start.AddHours(1), start.AddHours(2)], change = [start, start.AddHours(1), start.AddHours(2).ToOffset(TimeSpan.FromHours(1))];
        static string Of(DateTimeOffset[] times) => LineChart.From(times, time => time, time => time.UtcDateTime.Hour).ToText(60);
        Assert.Equal(Of(same), Of(change));
    }

    [Fact]
    public void Points_can_come_with_the_newest_first()
    {
        var day = new DateTime(2026, 1, 1);
        LineChart Of(IEnumerable<int> order)
        {
            var chart = new LineChart();
            foreach (int i in order) chart.Add("", day.AddMinutes(i), i % 100);
            return chart;
        }

        int[] all = [.. Enumerable.Range(0, 50_000)];
        Assert.Equal(Of(all).ToText(60), Of([.. all.Reverse()]).ToText(60));
        Speed.AssertFast(500, () => Of(all.Reverse()));
    }

    // ------------------------------------------------------------------ bars and parts

    [Fact]
    public void A_new_value_brings_its_decimals()
    {
        BarChart chart = new BarChart().Add("a\nb", 1, 2).Add("c", 3, 4);
        _ = chart.ToText(40);
        chart.Set("a\nb", 1.25, 2.5);
        Assert.Equal(new BarChart().Add("a\nb", 1.25, 2.5).Add("c", 3, 4).ToText(40), chart.ToText(40));
    }

    [Fact]
    public void A_unit_with_wide_letters_is_not_cut() =>
        Assert.EndsWith("1,200万円 (100.0%)", new ShareChart().Add("a", 1200).Unit("万円").ToText(40).TrimEnd(), StringComparison.Ordinal);

    // ------------------------------------------------------------------ every type of number

    private sealed record Order(string Name, DateTime Time, int Count, long Bytes, float Part, double Weight, decimal Total);

    private static readonly Order[] Orders = [new("Tea", new(2026, 1, 1), 2, 2, 2, 2, 2), new("Milk", new(2026, 1, 2), 5, 5, 5, 5, 5), new("Cake", new(2026, 1, 3), 3, 3, 3, 3, 3)];

    private static void Same(params UiComponent[] charts) => Assert.Single(charts.Select(chart => chart.ToText(50)).Distinct());

    [Fact]
    public void Every_number_works_in_a_lambda()
    {
        Same(BarChart.From(Orders, o => o.Name, o => o.Count), BarChart.From(Orders, o => o.Name, o => o.Bytes), BarChart.From(Orders, o => o.Name, o => o.Part),
            BarChart.From(Orders, o => o.Name, o => o.Weight), BarChart.From(Orders, o => o.Name, o => o.Total));
        Same(BarChart.From(Orders, o => o.Name, ("a", o => o.Count), ("b", o => o.Weight)), BarChart.From(Orders, o => o.Name, ("a", o => o.Total), ("b", o => o.Total)));
        Same(ColumnChart.From(Orders, o => o.Name, o => o.Count), ColumnChart.From(Orders, o => o.Name, o => o.Bytes), ColumnChart.From(Orders, o => o.Name, o => o.Part),
            ColumnChart.From(Orders, o => o.Name, o => o.Weight), ColumnChart.From(Orders, o => o.Name, o => o.Total));
        Same(ShareChart.From(Orders, o => o.Name, o => o.Count), ShareChart.From(Orders, o => o.Name, o => o.Bytes), ShareChart.From(Orders, o => o.Name, o => o.Part),
            ShareChart.From(Orders, o => o.Name, o => o.Weight), ShareChart.From(Orders, o => o.Name, o => o.Total));
        Same(Gauge.From(Orders, o => o.Name, o => o.Count), Gauge.From(Orders, o => o.Name, o => o.Bytes), Gauge.From(Orders, o => o.Name, o => o.Part),
            Gauge.From(Orders, o => o.Name, o => o.Weight), Gauge.From(Orders, o => o.Name, o => o.Total));
        Same(LineChart.From(Orders, o => o.Time, o => o.Count), LineChart.From(Orders, o => o.Time, o => o.Bytes), LineChart.From(Orders, o => o.Time, o => o.Part),
            LineChart.From(Orders, o => o.Time, o => o.Weight), LineChart.From(Orders, o => o.Time, o => o.Total));
        Same(LineChart.From(Orders, o => o.Time, ("a", o => o.Count), ("b", o => o.Weight)), LineChart.From(Orders, o => o.Time, ("a", o => o.Total), ("b", o => o.Total)));
        Same(ScatterChart.From(Orders, o => o.Count, o => o.Count), ScatterChart.From(Orders, o => o.Bytes, o => o.Part), ScatterChart.From(Orders, o => o.Weight, o => o.Weight),
            ScatterChart.From(Orders, o => o.Total, o => o.Total), ScatterChart.From(Orders, o => o.Count, o => o.Total));
        Same(Histogram.From(Orders, o => o.Count), Histogram.From(Orders, o => o.Bytes), Histogram.From(Orders, o => o.Part), Histogram.From(Orders, o => o.Weight), Histogram.From(Orders, o => o.Total));
        Same(Sparkline.From(Orders, o => o.Count), Sparkline.From(Orders, o => o.Bytes), Sparkline.From(Orders, o => o.Part), Sparkline.From(Orders, o => o.Weight), Sparkline.From(Orders, o => o.Total));
        Same(Heatmap.From(Orders, o => o.Name, o => o.Time, o => o.Count), Heatmap.From(Orders, o => o.Name, o => o.Time, o => o.Weight), Heatmap.From(Orders, o => o.Name, o => o.Time, o => o.Total));
        Same(Heatmap.Year(2026, day => day.Day), Heatmap.Year(2026, day => (double)day.Day), Heatmap.Year(2026, day => (decimal)day.Day), Heatmap.Year(2026, day => (decimal?)day.Day));
    }

    [Fact]
    public void Every_number_works_as_a_value()
    {
        Same(new BarChart().Add("a", 1).Add("b", 2).Max(4), new BarChart().Add("a", 1.0).Add("b", 2.0).Max(4.0), new BarChart().Add("a", 1m).Set("b", 2m).Max(4m));
        Same(new BarChart().Add("a", 1, 2), new BarChart().Add("a", 1m, 2m), new BarChart().Set("a", 1m, 2m));
        Same(new ColumnChart().Add("a", 1), new ColumnChart().Add("a", 1L), new ColumnChart().Add("a", 1f), new ColumnChart().Add("a", 1m));
        Same(new ShareChart().Add("a", 1).Add("b", 3), new ShareChart().Add("a", 1.0).Add("b", 3.0), new ShareChart().Add("a", 1m).Set("b", 3m));
        Same(new Gauge("CPU", 41).Range(0, 80), new Gauge("CPU", 41.0).Range(0.0, 80.0), new Gauge("CPU", 41m).Range(0m, 80m));
        Same(new Gauge(41), new Gauge(41.0), new Gauge(41m));
        Same(new LineChart().Add("a", 1, 5, 2).Min(0).Max(8).Limit(4), new LineChart().Add("a", 1.0, 5.0, 2.0).Min(0.0).Max(8.0).Limit(4.0), new LineChart().Add("a", 1m, 5m, 2m).Min(0m).Max(8m).Limit(4m));
        Same(new Histogram(1, 2, 2).Step(1).Mark(2), new Histogram(1.0, 2.0, 2.0).Step(1.0).Mark(2.0), new Histogram(1m, 2m, 2m).Step(1m).Mark(2m));
        Same(new Sparkline(1, 5, 2), new Sparkline(1.0, 5.0, 2.0), new Sparkline(1m, 5m, 2m), new Sparkline(new List<decimal> { 1, 5, 2 }));
        Same(new StatCard("Sales", 1200).Change(4).Trend(1, 2, 3), new StatCard("Sales", 1200.0).Change(4.0).Trend(1.0, 2.0, 3.0), new StatCard("Sales", 1200m).Change(4m).Trend(1m, 2m, 3m));
        Assert.Contains("12.50", new StatCard("Price", 12.50m).ToText(30), StringComparison.Ordinal);
    }

    [Fact]
    public void Money_in_a_chart_has_all_its_cents()
    {
        string[] rows = new BarChart().Add("Tea", 2.25m).Add("Cake", 12.99m).ToText(40).TrimEnd().Split('\n');
        Assert.EndsWith(" 2.25", rows[0].TrimEnd(), StringComparison.Ordinal);
        Assert.EndsWith(" 12.99", rows[1].TrimEnd(), StringComparison.Ordinal);
    }
}
