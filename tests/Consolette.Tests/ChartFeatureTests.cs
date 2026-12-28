using Xunit;

namespace Consolette.Tests;

/// <summary>Bars with several values, the largest ones, long labels and shares in one bar.</summary>
public sealed class ChartFeatureTests
{
    [Fact]
    public void Grouped() =>
        Shown.Is("""
            ■ 2025   ■ 2026

            Shop ████████████████████████▋ 40
                 ████████████████████████████████ 52

            Blog ███████████▏ 18
                 ███████▍ 12
            """, new BarChart().Series("2025", "2026").Add("Shop", 40, 52).Add("Blog", 18, 12), 40);

    [Fact]
    public void Stacked() =>
        Shown.Is("""
            ██ Passed   ▒▒ Failed

            Unit ██████████████████████████████▒ 124
            Web  ███████████████▒▒▒▒▒ 79
            """, new BarChart().Series("Passed", "Failed").Add("Unit", 120, 4).Add("Web", 61, 18).Stacked(), 40);

    [Fact]
    public void Stacked_to_the_whole_length() =>
        Shown.Is("""
            ██ Passed   ▒▒ Failed

            Unit █████████ 75% █████████▒ 25% ▒▒ 160
            Web  █████████ 75% █████████▒ 25% ▒▒ 80
            """, new BarChart().Series("Passed", "Failed").Add("Unit", 120, 40).Add("Web", 60, 20).Stacked(full: true), 40);

    [Fact]
    public void Stacked_around_zero() =>
        Shown.Is("""
            ██ In   ▒▒ Out   ░░ Tax

            Jan        ░░▒▒▒▒▒│████████████████ 68
            Feb ░▒▒▒▒▒▒▒▒▒▒▒▒▒│████████████ -14
            """, new BarChart().Series("In", "Out", "Tax").Add("Jan", 120, -40, -12).Add("Feb", 90, -95, -9).Stacked(), 40);

    [Fact]
    public void Grouped_around_zero() =>
        Shown.Is("""
            ■ In   ■ Out

            Jan                 │███████████████ 120
                       -40 █████│
                                │
            Feb                 │███████████ 90
                -95 ████████████│
            """, new BarChart().Series("In", "Out").Add("Jan", 120, -40).Add("Feb", 90, -95), 40);

    [Fact]
    public void Negative_values() =>
        Shown.Is("""
            Jan                │█████████████████ 12
            Feb -8 ▐███████████│
            Mar                │ 0
            """, new BarChart().Add("Jan", 12).Add("Feb", -8).Add("Mar", 0), 40);

    [Fact]
    public void Top_adds_up_the_others() =>
        Shown.Is("""
            b    ████████████████████████████████ 50
            d    ████████████▊ 20
            rest █████▊ 9
            """, new BarChart().Add("a", 5).Add("b", 50).Add("c", 3).Add("d", 20).Add("e", 1).Top(2, "rest"), 40);

    [Fact]
    public void Top_with_one_left_shows_it() =>
        Shown.Is("""
            b ███████████████████████████████████ 50
            a ███▌ 5
            c ██▏ 3
            """, new BarChart().Add("a", 5).Add("b", 50).Add("c", 3).Top(2), 40);

    [Fact]
    public void Long_labels_break() =>
        Shown.Is("""
            Orders paid   ███████████████████████ 40
            by card
            Cash          █████▊ 10
            """, new BarChart().Add("Orders paid by card", 40).Add("Cash", 10).WrapLabels(), 40);

    [Fact]
    public void Percent_of_the_total() =>
        Shown.Is("""
            Card ██████████████████████████ 30 (75%)
            Cash ████████▋ 10 (25%)
            """, new BarChart().Add("Card", 30).Add("Cash", 10).Percent(), 40);

    [Fact]
    public void Stacked_ascii() =>
        Shown.Is("""
            ## a   == b

            x ######################============== 5
            y #######======= 2
            """, new BarChart().Series("a", "b").Add("x", 3, 2).Add("y", 1, 1).Stacked().Style(BarChartStyles.Ascii), 40);

    [Fact]
    public void Column_labels_break() =>
        Shown.Is("""
                             5
                 3      ███████████
            ▃▃▃▃▃▃▃▃▃▃▃ ███████████      2
            ███████████ ███████████ ▅▅▅▅▅▅▅▅▅▅▅
            ███████████ ███████████ ███████████
            ───────────────────────────────────
             Orders in   Returned      Open
             the shop
            """, new ColumnChart().Add("Orders in the shop", 3).Add("Returned", 5).Add("Open", 2).WrapLabels().Height(4), 36);

    [Fact]
    public void Share_in_one_bar() =>
        Shown.Is("""
            ██████████████████████▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒▒░░░░░░░░░░
            █ Storage 45.0%   ▒ Compute 35.0%
            ░ Network 20.0%
            """, new ShareChart().Add("Storage", 45).Add("Compute", 35).Add("Network", 20).Style(ShareChartStyles.Strip), 50);

    [Fact]
    public void A_very_small_part_gets_a_cell() =>
        Shown.Is("""
            ████████████████████████████▒░
            █ a 99.8%   ▒ b 0.1%
            ░ c 0.1%
            """, new ShareChart().Add("a", 1000).Add("b", 1).Add("c", 1).Style(ShareChartStyles.Strip), 30);

    [Fact]
    public void Top_of_a_share_chart() =>
        Shown.Is("""
            b    ████████████ 50 (50.0%)
            d    ██████████ 42 (42.0%)
            rest ██ 8 (8.0%)
            """, new ShareChart().Add("a", 5).Add("b", 50).Add("c", 3).Add("d", 42).Top(2, "rest"), 40);

    [Fact]
    public void Every_bar_preset_can_be_stacked()
    {
        foreach (BarChartStyle style in BarChartStyles.All)
            foreach (int width in new[] { 60, 20, 5, 1 })
            {
                var chart = new BarChart().Series("a", "b", "c").Add("x", 5, 3, 0).Add("y", 1, -2, 4).Stacked().Style(style);
                Assert.True(chart.Measure(width).Width <= width);
            }
    }

    [Fact]
    public void Series_come_from_objects()
    {
        var items = new[] { (Name: "x", A: 3, B: 2) };
        Assert.Equal(Shown.Text(new BarChart().Series("a", "b").Add("x", 3, 2)), Shown.Text(BarChart.From(items, i => i.Name, ("a", i => i.A), ("b", i => i.B))));
    }

    [Fact]
    public void Set_replaces_all_values_of_a_label()
    {
        var chart = new BarChart().Series("a", "b").Add("x", 3, 2).Stacked();
        Assert.Equal(Shown.Text(new BarChart().Series("a", "b").Add("x", 9, 1).Stacked()), Shown.Text(chart.Set("x", 9, 1)));
    }

    [Fact]
    public void Parts_of_the_others_are_added_up()
    {
        var chart = new BarChart().Series("a", "b").Add("x", 30, 30).Add("y", 1, 2).Add("z", 3, 4).Stacked().Top(1, "rest");
        Assert.Equal(Shown.Text(new BarChart().Series("a", "b").Add("x", 30, 30).Add("rest", 4, 6).Stacked()), Shown.Text(chart));
    }

    [Fact]
    public void Series_can_have_their_own_colors() =>
        Assert.Contains("48;2;1;2;3", new BarChart().Series("a", "b").Colors("#010203").Add("x", 3, 2).Stacked().ToAnsi(40));

    [Fact]
    public void Parts_have_the_colors_of_the_series()
    {
        string ansi = new BarChart().Series("a", "b").Add("x", 3, 2).Stacked().ToAnsi(40);
        foreach (UiColor color in new[] { UiThemes.Aurora.SeriesColor(0), UiThemes.Aurora.SeriesColor(1) })
            Assert.Contains($"48;2;{color.R};{color.G};{color.B}", ansi);
    }

    [Theory]
    [InlineData(47)]
    [InlineData(48)]
    [InlineData(35)]
    [InlineData(23)]
    public void Numbers_above_the_columns_never_touch_and_no_column_is_cut(int width)
    {
        double[] sales = [18.2, 16.9, 21.4, 24.8, 29.1, 27.5, 22.3, 20.7, 28.6, 33.9, 41.2, 46.8];
        var chart = new ColumnChart().Height(6);
        foreach ((int i, double value) in sales.Index()) chart.Add("Month" + i, value);
        string text = Shown.Text(chart, width);
        Assert.DoesNotContain("…", text.Split('\n')[0]);
        // Every number that is shown is one of the values, with or without its decimals.
        string[] known = [.. sales.SelectMany(v => new[] { v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), Math.Round(v, MidpointRounding.AwayFromZero).ToString("0") })];
        foreach (string word in text.Split('\n').Take(7).SelectMany(l => l.Split([' ', '█', '▁', '▂', '▃', '▄', '▅', '▆', '▇'], StringSplitOptions.RemoveEmptyEntries)))
            if (char.IsDigit(word[0])) Assert.Contains(word, known);
    }
}
