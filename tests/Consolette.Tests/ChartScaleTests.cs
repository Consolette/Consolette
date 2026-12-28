using System.Text.RegularExpressions;

namespace Consolette.Tests;

/// <summary>Bars on both sides of zero, numbers in narrow windows, any names, missing values and charts that follow their area.</summary>
public sealed partial class ChartScaleTests : IDisposable
{
    public void Dispose() => UI.Plain = false;

    // ------------------------------------------------------------------ one scale

    [Fact]
    public void Both_sides_of_zero_have_one_scale()
    {
        Shown.Is("""
            x                    │██████████████ 100
            x -100 ██████████████│
            """, new BarChart().Add("x", 100).Add("x", -100), 40);
        Shown.Is("""
            x           │███████████████████████ 100
            y -25 ██████│
            """, new BarChart().Add("x", 100).Add("y", -25), 40);
        Shown.Is("""
            x     │███████████████████████████ 1,000
            y -1 ▐│
            """, new BarChart().Add("x", 1000).Add("y", -1), 40);
        Shown.Is("""
            x -100 ████████████████████████████████│
            y                  -50 ████████████████│
            """, new BarChart().Add("x", -100).Add("y", -50), 40);
        Shown.Is("""
            Tea              │▌ 12.5
            Sugar  -1,234.5 ▐│
            Coffee           │██████ 1,000,000.0
            """, new BarChart().Add("Tea", 12.5m).Add("Sugar", -1234.5m).Add("Coffee", 1_000_000m), 36);
    }

    /// <summary>The length of a bar in half cells.</summary>
    private static int Halves(string row) => row.Sum(c => c switch { '█' or '#' or '⣿' => 2, '▌' or '▐' or '⡇' or '⢸' => 1, _ => 0 });

    [Fact]
    public void A_longer_bar_is_always_a_larger_value()
    {
        double[] values = [100, -100, 81, -80, 8.1, -8, 1, -1, 0.01, -0.01, 55.5, -55.6];
        foreach (BarChartStyle style in (BarChartStyle[])[BarChartStyles.Solid, BarChartStyles.Dots, BarChartStyles.Ascii])
        {
            foreach (int width in Enumerable.Range(24, 80))
            {
                var chart = new BarChart().Style(style);
                foreach (double value in values) chart.Add("a", value);
                string[] rows = Shown.Text(chart, width).Split('\n');
                (double Size, int Length)[] bars = [.. values.Select((value, i) => (Math.Abs(value), Halves(rows[i]))).OrderBy(bar => bar.Item1)];
                Assert.True(bars[0].Length > 0, $"no bar at {width}");
                for (int i = 1; i < bars.Length; i++)
                    Assert.True(bars[i].Length >= bars[i - 1].Length && (bars[i].Size > bars[i - 1].Size || bars[i].Length == bars[i - 1].Length), $"{bars[i]} after {bars[i - 1]} at {width}");
            }
        }
    }

    [Fact]
    public void Stacked_bars_have_one_scale_too()
    {
        string[] rows = Shown.Text(new BarChart().Series("a", "b").Add("x", 60, 40).Add("y", -30, -70).Stacked(), 41).Split('\n');
        int Cells(string row) => row.Count(c => c is '█' or '▒');
        Assert.Equal(Cells(rows[2]), Cells(rows[3]));
    }

    [Fact]
    public void The_largest_possible_numbers_have_bars() =>
        Shown.Is("""
            a        │██████████████ 1e308
            b -1e-5 ▐│
            """, new BarChart().Add("a", 1e308).Add("b", -0.00001), 30);

    // ------------------------------------------------------------------ narrow windows

    [GeneratedRegex(@"-?\d[\d,.e+-]*")]
    private static partial Regex NumbersOf();

    [Fact]
    public void A_number_is_never_cut()
    {
        BarChart[] charts =
        [
            new BarChart().Add("Tea", 12.5m).Add("Sugar", -1234.5m).Add("A long name of a product", 1_000_000m),
            new BarChart().Add("Tea", 12.5m).Add("Sugar", 1234.5m).Add("A long name of a product", 1_000_000m),
            new BarChart().Series("In", "Out").Add("Tea", 12.5, -1234.5).Add("A long name of a product", 1_000_000, 0),
            new BarChart().Series("In", "Out").Add("Tea", 12.5, -1247).Add("A long name of a product", 1_000_000, 0).Stacked(),
        ];
        string[] known = ["12.5", "-1,234.5", "1,234.5", "1,000,000.0", "0.0", "-1,247.0"];
        foreach (BarChart chart in charts)
        {
            foreach (int width in Enumerable.Range(1, 60))
            {
                string text = Shown.Text(chart, width);
                Assert.True(chart.Measure(width).Width <= width);
                foreach (Match number in NumbersOf().Matches(text)) Assert.Contains(number.Value, known);
                if (width >= 14) Assert.Contains("1,000,000.0", text);
            }
        }
    }

    [Fact]
    public void In_a_narrow_window_the_names_give_way_before_the_bars()
    {
        BarChart chart = new BarChart().Add("Tea", 12.5m).Add("Sugar", -1234.5m).Add("A long name of a product", 1_000_000m);
        Shown.Is("""
            Tea               │▌ 12.5
            Sugar   -1,234.5 ▐│
            A long…           │█████████ 1,000,000.0
            """, chart, 40);
        Shown.Is("""
            Tea              │▌ 12.5
            Sugar  -1,234.5 ▐│
            A lon…           │██████ 1,000,000.0
            """, chart, 36);
        Shown.Is("""
            Tea                       12.5
            Sugar                 -1,234.5
            A long name of a…  1,000,000.0
            """, chart, 30);
    }

    // ------------------------------------------------------------------ names and missing values

    private enum Kind
    {
        Tea,
        Coffee,
    }

    private sealed record Sale(Kind Kind, DateOnly Day, int Number, string Name, decimal Price, double? Ratio, decimal? Tip);

    private static readonly Sale[] Sales =
    [
        new(Kind.Tea, new DateOnly(2026, 3, 1), 1, "one", 2.5m, 0.5, null), new(Kind.Coffee, new DateOnly(2026, 3, 2), 2, "two", 5m, null, 1.5m),
    ];

    [Fact]
    public void Names_can_be_of_any_kind()
    {
        Shown.Is("""
            Tea    █████████▌ 2.5
            Coffee ███████████████████ 5.0
            """, BarChart.From(Sales, s => s.Kind, s => s.Price), 30);
        Assert.StartsWith("2026-03-01 █", Shown.Text(BarChart.From(Sales, s => s.Day, s => s.Price)), StringComparison.Ordinal);
        Assert.StartsWith("1 █", Shown.Text(BarChart.From(Sales, s => s.Number, s => (double)s.Price)), StringComparison.Ordinal);
        Assert.Contains("Coffee", Shown.Text(ColumnChart.From(Sales, s => s.Kind, s => s.Price)));
        Assert.StartsWith("Tea ", Shown.Text(ShareChart.From(Sales, s => s.Kind, s => s.Price)), StringComparison.Ordinal);
        Assert.Contains("2026-03-02 ", Shown.Text(BarChart.From(Sales, s => s.Day, ("Price", s => s.Price), ("Tip", s => s.Tip))));
        Assert.Contains("Tea ", Shown.Text(BarChart.From(Sales, s => s.Kind, ("Number", s => s.Number), ("Ratio", s => s.Ratio))));
    }

    [Fact]
    public void A_name_with_a_format_stays_a_styled_text()
    {
        Assert.StartsWith("1 kB", Shown.Text(BarChart.From(Sales, s => $"{1024:bytes}", s => s.Ratio)), StringComparison.Ordinal);
        Assert.StartsWith("1 kB", Shown.Text(BarChart.From(Sales, s => $"{1024:bytes}", s => s.Tip)), StringComparison.Ordinal);
        Assert.StartsWith("[b]", Shown.Text(ShareChart.From(Sales, s => "[b]", s => s.Tip)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_value_keeps_its_row()
    {
        Shown.Is("""
            one ████████████████████ 0.5
            two  –
            """, BarChart.From(Sales, s => s.Name, s => s.Ratio), 28);
        Shown.Is("""
            Tea     –
            Coffee ████████████████████ 1.5
            """, BarChart.From(Sales, s => s.Kind, s => s.Tip), 31);
        Shown.Is("""
            a            │█████████████▌ 5
            b            │ –
            c -3 ████████│
            """, new BarChart().Add("a", 5).Add("b", double.NaN).Add("c", -3), 30);
        Shown.Is("""
            0.5
            ███
            ███  –
            ───────
            one two
            """, ColumnChart.From(Sales, s => s.Name, s => s.Ratio).Height(2), 20);
        Shown.Is("""
            Tea     –
            Coffee ███████████████ 1.5 (100.0%)
            """, ShareChart.From(Sales, s => s.Kind, s => s.Tip), 35);
        Shown.Is("""
            ██ a   ▒▒ b

            x ██████████▒▒▒▒▒▒▒▒▒▒ 2
            y  –
            """, new BarChart().Series("a", "b").Add("x", 1, 1).Add("y", double.NaN, double.NaN).Stacked(), 24);
        UI.Plain = true;
        Assert.Equal("Tea: no value\nCoffee: 1.5", Shown.Text(BarChart.From(Sales, s => s.Kind, s => s.Tip)));
        Assert.Equal("Tea: no value\nCoffee: 1.5", Shown.Text(ColumnChart.From(Sales, s => s.Kind, s => s.Tip)));
    }

    // ------------------------------------------------------------------ no data

    [Fact]
    public void Every_chart_says_that_there_is_no_data()
    {
        UiComponent[] all =
        [
            new BarChart(), BarChart.From(new List<string>(), s => s, s => 1.0), BarChart.From(Sales[..0], s => s.Kind, ("a", s => s.Tip)).Stacked(), new ColumnChart(), new ShareChart(),
            new ShareChart().Style(ShareChartStyles.Strip), new LineChart(), new ScatterChart(), new Histogram(), new Gauge(),
        ];
        foreach (bool plain in new[] { false, true })
        {
            UI.Plain = plain;
            Assert.All(all, chart => Assert.Equal("(no data)", Shown.Text(chart)));
            Assert.All(all, chart => Assert.True(chart.Measure(4).Width <= 4));
        }
    }

    // ------------------------------------------------------------------ areas

    private static LineChart Load() => new LineChart().Add("CPU", 1.0, 5, 3, 8, 2).Labels("a", "b", "c", "d", "e");

    private static ColumnChart Shops() => new ColumnChart().Add("a", 5).Add("b", 7);

    private static Histogram Times() => new(1, 2, 2, 3, 3, 3, 4, 4, 5);

    [Fact]
    public void A_chart_has_the_rows_of_its_area()
    {
        Shown.Is("""
                 7
             5  ███
            ▇▇▇ ███
            ███ ███
            ███ ███
            ───────
             a   b
            """, new Split("a").Show("a", Shops()).Height(7), 20);
        Func<UiComponent>[] charts =
        [
            Load, Shops, Times, () => Load().Legend(ChartLegend.Beside), () => Times().Summary().MarkMiddle(), () => new ScatterChart().Add("x", (1, 2), (3, 4)),
            () => new LineChart().Add("a long name of a line", 1.0, 2.0).Add("another long name of a line", 3.0, 4.0),
        ];
        foreach (Func<UiComponent> chart in charts)
        {
            foreach (int height in new[] { 6, 9, 14, 30 })
            {
                UiComponent[] all = [chart(), chart().InPane("Load"), new Stack("CPU", chart()), new Stack("CPU", chart(), "now").InPane(), chart().Beside("text")];
                foreach (UiComponent one in all)
                {
                    int frame = one is Pane ? 4 : one is Stack ? 1 : 0;
                    var rows = one.Fill(40, height + frame);
                    Assert.Equal(height + frame, rows.Count);
                    string text = string.Join('\n', rows.Select(row => string.Concat(row.Select(part => part.Text))));
                    Assert.DoesNotContain("more rows", text);
                    Assert.DoesNotContain("│" + new string(' ', 38) + "│", text); // no free row at the end
                }
            }
        }
    }

    [Fact]
    public void A_very_low_area_shows_the_picture_without_the_names()
    {
        Shown.Is("""
            10 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╭────────╮┈┈┈┈
             0 └──────────────────────╯───┬────╰────
                a        b        c       d        e
            """, new Split("a").Show("a", Load()).Height(3), 40);
        Shown.Is("""
            ▆▆▆ ███
            ───────
             a   b
            """, new Split("a").Show("a", Shops()).Height(3), 40);
    }

    [Fact]
    public void A_height_of_the_user_stays()
    {
        foreach (UiComponent chart in (UiComponent[])[Load().Height(3), Shops().Height(3), Times().Height(3)])
            Assert.Equal(chart.RowsFor(40).Count, chart.Fill(40, 30).Count);
    }

    [Fact]
    public void A_chart_does_not_become_as_high_as_its_neighbours()
    {
        UiComponent Long() => new Stack([.. Enumerable.Range(1, 30).Select(i => (UiComponent)$"row {i}")]);
        int own = Shown.Text(Shops()).Split('\n').Count(row => row.Contains('█'));
        UiComponent[] all =
        [
            new Grid().Row(Shops(), Long()), new Grid().Row(Shops().InPane("x"), Long().InPane("y")), new Grid().Columns("*", "*").Row(Shops(), Long()),
            new Columns(Shops().InPane("x"), Long().InPane("y")).SameHeight(), new Columns(Shops(), Long()),
        ];
        Assert.All(all, one => Assert.Equal(own, Shown.Text(one).Split('\n').Count(row => row.Contains('█'))));
    }

    [Fact]
    public void A_chart_follows_the_window_of_a_full_screen()
    {
        foreach (int height in new[] { 8, 12, 24 })
        {
            string[] rows = [];
            var screen = new Split("head", "load").Area("head", a => a.Size(1)).Show("head", "Shops").Show("load", Shops().InPane());
            UI.Test(() => { UI.FullScreen(() => screen, _ => { }); }, keys => keys.Look(window => rows = window.Text.Split('\n')).Escape(), 40, height);
            Assert.Equal(height, rows.Length);
            Assert.StartsWith("Shops", rows[0], StringComparison.Ordinal);
            int end = Array.FindIndex(rows, row => row.StartsWith('╰'));
            Assert.InRange(end, height - 2, height - 1); // the last row can show the keys
            Assert.StartsWith("│  a   b", rows[end - 1], StringComparison.Ordinal);
        }
    }
}
