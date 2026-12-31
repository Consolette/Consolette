using Xunit;

namespace Consolette.Tests;

/// <summary>A line chart as the text a reader sees, from wide to very narrow.</summary>
public sealed class LineChartTests
{
    [Fact]
    public void One_series_fills_the_width() =>
        Shown.Is("""
                 ── Load
            100 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
                │                   ╭───╮
             75 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╭─╯┈┈┈╰──╮┈┈┈┈┈┈┈┈
                │               ╭─╯        ╰──╮
             50 ┤┈┈┈┈┈┈┈┈┈┈┈╭───╯┈┈┈┈┈┈┈┈┈┈┈┈┈╰───╮┈
                │        ╭──╯                     ╰─
             25 ┤┈┈┈╭────╯┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
                │───╯
              0 └───────────────────────────────────
            """, new LineChart().Add("Load", 12, 30, 55, 90, 62, 40), 40);

    [Fact]
    public void Several_series_get_a_legend_and_their_own_line() =>
        Shown.Is("""
                 ── CPU   ╌╌ Memory
            100 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
             80 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╭────────╮┈┈┈┈┈┈┈┈
             60 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈╭───╯┈┈┈┈┈┈┈┈╰────╮┈┈┈
             40 ┤╌╌╌╌╌╌╌╭─────╯╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╰───
             20 ┤───────╯┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
              0 └───────────────────────────────────
            """, new LineChart().Add("CPU", 12, 30, 55, 90, 62, 40).Add("Memory", 40, 41, 43, 44, 46, 48).Height(5), 40);

    [Fact]
    public void A_missing_value_leaves_a_gap() =>
        Shown.Is("""
                ── Visits
            70 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
            60 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈─────┈┈┈┈┈┈┈┈┈
            50 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈•
            40 ┤┈┈╭───────┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
            30 └──╯─────────────────────────────────
            """, new LineChart().Add("Visits", 31, 42, 38, null, null, 57, 61, double.NaN, 48).Height(4), 40);

    [Fact]
    public void A_limit_writes_its_value_and_its_name() =>
        Shown.Is("""
                  ── CPU
            100% ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
                 │                     ╭───╮
             80% ┤╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╭──╯╌╌╌╰───╮ limit ╌
                 │                ╭─╯          ╰──╮
             50% ┤┈┈┈┈┈┈┈┈┈┈┈┈╭───╯┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╰───╮┈
                 │        ╭───╯                       ╰─
             25% ┤┈┈┈╭────╯┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
                 │───╯
              0% └──────────────────────────────────────
            """, new LineChart().Add("CPU", 12, 30, 55, 90, 62, 40).Limit(80, "limit").Unit("%"), 44);

    [Fact]
    public void Labels_that_do_not_fit_are_left_out() =>
        Shown.Is("""
            10 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╭
               │                ╭──────╮ ╭─────────╯
             5 ┤┈┈┈╭────────────╯┈┈┈┈┈┈╰─╯┈┈┈┈┈┈┈┈┈┈
               │───╯
             0 └┬───────────┬──────────┬───────────┬
             January      March       May       July
            """, new LineChart().Add("", 3, 5, 4, 8, 6, 7, 9).Labels("January", "February", "March", "April", "May", "June", "July").Height(4), 40);

    [Fact]
    public void Times_get_round_marks() =>
        Shown.Is("""
            100 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
             80 ┤┈┈┈┈╭─────────╮┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╭──────
             60 ┤┈╭──╯┈┈┈┈┈┈┈┈┈╰──╮┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╭──╯┈┈┈┈┈┈
             40 ┤─╯┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╰─╮┈┈┈┈┈┈┈┈┈┈┈╭─╯┈┈┈┈┈┈┈┈┈
             20 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╰───────────╯┈┈┈┈┈┈┈┈┈┈┈
              0 └┬─────────┬──────────┬──────────┬─────────┬
               Dec 28    06:00      12:00      18:00  Dec 29
            """, LineChart.From(Enumerable.Range(0, 49), i => new DateTime(2026, 12, 28).AddMinutes(i * 30), i => 50 + 40.0 * Math.Sin(i / 6.0)).Height(5), 48);

    [Fact]
    public void Names_stand_beside_the_last_values() =>
        Shown.Is("""
            100 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
             80 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈╭────────╮┈┈┈┈┈┈┈
             60 ┤┈┈┈┈┈┈┈┈┈┈┈╭───╯┈┈┈┈┈┈┈┈╰────╮┈┈ Memory
             40 ┤╌╌╌╌╌╌╭────╯╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╌╰── CPU
             20 ┤──────╯┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
              0 └────────────────────────────────
            """, new LineChart().Add("CPU", 12, 30, 55, 90, 62, 40).Add("Memory", 40, 41, 43, 44, 46, 48).Legend(ChartLegend.Beside).Height(5), 44);

    [Fact]
    public void Negative_values() =>
        Shown.Is("""
             20 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
                │              ┏━━━━━━┓
             10 ┤┈┈┈┈┈┈┈┈┈┈┈┏━━┛┈┈┈┈┈┈┗━━┓┈┈┈┈┈┈
                │        ┏━━┛            ┗━┓
              0 ┤┈┈┈┈┈┏━━┛┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┗━━┓┈
                │ ┏━━━┛                       ┗━
            -10 └━┛─────────────────────────────
            """, new LineChart().Add("", -8, -1, 11, 17, 6, -5).Height(6).Style(LineChartStyles.Heavy), 36);

    [Fact]
    public void Braille() =>
        Shown.Is("""
            10 ┤┈┈┈┈┈┈┈┈⡀┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
               │     ⢀⠔⠊⠈⠒⢄⡀         ⢀⡠⠒⠢⢄⡀
             5 ┤┈┈┈⡠⠒⠁┈┈┈┈┈⠈⠒⢄⡀┈┈┈⢀⠤⠒⠁┈┈┈┈⠈⠑⠢⢄⡀┈
               │⢀⠔⠊           ⠈⠢⠤⠊⠁           ⠈⠑
             0 └⠁───────────────────────────────
            """, new LineChart().Add("", 1, 9, 2, 8, 3).Height(4).Style(LineChartStyles.Braille), 36);

    [Fact]
    public void Area() =>
        Shown.Is("""
            10 ┤┈┈┈┈┈┈┈┈▁┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
               │      ▂▆█▆▃           ▃▆▄▂
             5 ┤┈┈┈▁▄▇██████▆▃┈┈┈┈┈▃▅██████▆▄▂┈┈
               │▁▂▆████████████▅▂▅█████████████▆
             0 └────────────────────────────────
            """, new LineChart().Add("", 1, 9, 2, 8, 3).Height(4).Style(LineChartStyles.Area), 36);

    [Fact]
    public void Ascii() =>
        Shown.Is("""
                 -- CPU   * Memory
            100 +. . . . . . . . . . . . . . . . . .
             80 +. . . . . . . . ..--------. . . . .
             60 +. . . . . . ..---'. . . . '----.. .
             40 +*******.-----'*****************'---
             20 +-------'. . . . . . . . . . . . . .
              0 +-----------------------------------
            """, new LineChart().Add("CPU", 12, 30, 55, 90, 62, 40).Add("Memory", 40, 41, 43, 44, 46, 48).Height(5).Style(LineChartStyles.Ascii), 40);

    [Fact]
    public void Without_room_only_the_lines_stay() =>
        Shown.Is("""
            ── 語 lo…
            ┈┈┈┈┈╭╮┈┈
                ╭╯│
            ┈┈┈╭╯┈╰──
             ╭─╯
            ─╯───────
            """, new LineChart().Add("語 long name", 12, 30, 55, 90, 62, 40).Height(4), 9);

    [Fact]
    public void One_value_is_a_point() =>
        Shown.Is("""
                 ── 語
            5.0 ┤┈┈┈┈┈┈┈┈┈┈┈┈•┈┈┈┈┈┈┈┈┈┈┈┈
                │
            2.5 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
                │
              0 └─────────────────────────
            """, new LineChart().Add("語", 5).Height(4), 30);

    [Fact]
    public void No_value_yet_keeps_the_height() =>
        Shown.Is("""
                 ── CPU
            100 ┤┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
                │
             50 ┤┈┈┈┈┈┈┈┈(no data)┈┈┈┈┈┈┈┈
                │
              0 └─────────────────────────
            """, new LineChart().Add("CPU", Array.Empty<double>()).Max(100).Height(4), 30);

    [Fact]
    public void No_series() =>
        Shown.Is("""
            (no data)
            """, new LineChart(), 30);

    [Fact]
    public void Very_large_values() =>
        Shown.Is("""
             1e300 ┤──╮┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈┈
                   │  ╰───╮
                 0 ┤┈┈┈┈┈┈╰──╮┈┈┈┈┈┈┈┈┈┈┈┈┈┈╭───
                   │         ╰───╮    ╭─────╯
            -1e300 └─────────────╰────╯─────────
            """, new LineChart().Add("", 1e308, -1e308, 5).Height(4), 36);

    [Fact]
    public void Every_preset_has_its_own_look() =>
        Shown.Presets<LineChartStyle>(typeof(LineChartStyles), s => new LineChart().Add("a", 1, 9, 2, 8, 3).Add("b", 5, 4, 6, 3, 7).Style(s));

    [Fact]
    public void The_highest_value_stays_when_there_are_more_values_than_columns()
    {
        double[] values = new double[10_000];
        values[7_777] = 100;
        string text = Shown.Text(new LineChart().Add("", values).Height(4), 40);
        Assert.Contains("╭", text.Split('\n')[0]);
    }

    [Fact]
    public void The_height_depends_only_on_the_settings()
    {
        var chart = new LineChart().Max(100).Last(10).Add("CPU", Array.Empty<double>());
        int height = chart.Measure(60).Height;
        for (int i = 0; i < 40; i++) Assert.Equal(height, chart.Add("CPU", i * 37 % 101).Measure(60).Height);
        Assert.Equal(10, height); // the legend, eight rows and the axis
    }

    [Fact]
    public void A_known_name_gets_more_values()
    {
        string once = Shown.Text(new LineChart().Add("a", 1, 5, 3));
        Assert.Equal(once, Shown.Text(new LineChart().Add("a", 1).Add("a", 5).Add("a", 3)));
    }

    [Fact]
    public void Every_kind_of_number_can_be_a_value()
    {
        string expected = Shown.Text(new LineChart().Add("a", 1.0, 5.0, 3.0));
        int[] whole = [1, 5, 3];
        decimal[] money = [1m, 5m, 3m];
        Assert.Equal(expected, Shown.Text(new LineChart().Add("a", whole)));
        Assert.Equal(expected, Shown.Text(new LineChart().Add("a", money)));
        Assert.Equal(expected, Shown.Text(new LineChart().Add("a", [1, 5, 3])));
    }

    [Fact]
    public void Last_shows_only_the_newest_values()
    {
        string all = Shown.Text(new LineChart().Add("a", 5, 6, 7).Last(3));
        Assert.Equal(all, Shown.Text(new LineChart().Add("a", 1000, 2000, 5, 6, 7).Last(3)));
    }

    [Fact]
    public void A_chart_that_shows_only_the_last_values_forgets_the_old_ones()
    {
        // The peak is the very first value. Whoever wants to see everything later gets the last 10,000 values and not what has come in months.
        LineChart live = new LineChart().Add("a", 500).Last(10);
        for (int i = 0; i < 100_000; i++) live.Add("a", i % 7);
        Assert.DoesNotContain("500", Shown.Text(live.Last(1_000_000)));

        live = new LineChart().Add("a", 500).Last(10);
        for (int i = 0; i < 9_999; i++) live.Add("a", i % 7);
        Assert.Contains("500", Shown.Text(live.Last(1_000_000)));

        LineChart all = new LineChart().Add("a", 500);
        for (int i = 0; i < 100_000; i++) all.Add("a", i % 7);
        Assert.Contains("500", Shown.Text(all)); // without Last all values are shown

        LineChart many = new LineChart().Add("a", 500).Last(50_000);
        for (int i = 0; i < 49_999; i++) many.Add("a", i % 7);
        Assert.Contains("500", Shown.Text(many)); // what is shown is never forgotten
    }

    [Fact]
    public void Forgotten_values_do_not_move_the_others()
    {
        DateTime start = new(2026, 3, 2, 8, 0, 0);
        double[] more = [.. Enumerable.Range(0, 25_000).Select(i => (double)(i * 37 % 101))];
        var hours = Enumerable.Range(0, 3).Select(i => (Time: start.AddHours(i), Load: 10.0 * i)).ToArray();
        string[] labels = [.. Enumerable.Range(0, more.Length).Select(i => $"n{i}")];
        Func<LineChart>[] kinds =
        [
            () => new LineChart(),
            () => new LineChart().Labels(labels),
            () => LineChart.From(hours, hour => hour.Time, ("Load", hour => hour.Load)),
            () => new LineChart().Add("Load", start, 1).Add("Load", start.AddSeconds(5), 2),
        ];
        foreach (Func<LineChart> chart in kinds)
        {
            LineChart live = chart().Last(12); // forgets values again and again
            foreach (double value in more) live.Add("Load", value);
            Assert.Equal(Shown.Text(chart().Add("Load", more).Last(12)), Shown.Text(live));
        }
    }

    [Fact]
    public void The_oldest_times_are_forgotten_and_not_those_that_came_first()
    {
        DateTime start = new(2026, 3, 2, 8, 0, 0);
        LineChart live = new LineChart().Last(20), late = new();
        for (int i = 0; i < 25_000; i++)
        {
            int second = i * 7_919 % 25_000; // every second once, in a wild order
            live.Add("Load", start.AddSeconds(second), second % 13);
            late.Add("Load", start.AddSeconds(second), second % 13);
        }

        Assert.Equal(Shown.Text(late.Last(20)), Shown.Text(live));
    }

    [Fact]
    public void Several_series_from_objects_have_their_own_colors()
    {
        var items = new[] { (At: 1, A: 1.0, B: 9.0), (At: 2, A: 4.0, B: 2.0) };
        string ansi = LineChart.From(items, i => i.At, ("a", i => i.A), ("b", i => i.B)).Colors("#ff0000", "#00ff00").ToAnsi(40);
        Assert.Contains("38;2;255;0;0", ansi);
        Assert.Contains("38;2;0;255;0", ansi);
    }

    [Fact]
    public void What_is_above_the_limit_gets_its_color()
    {
        string calm = new LineChart().Add("", 1, 2, 3).Limit(5, tone: Tone.Error).ToAnsi(30);
        string high = new LineChart().Add("", 1, 9, 3).Limit(5, tone: Tone.Error).ToAnsi(30);
        string color = $"38;2;{UiThemes.Aurora.Error.R};{UiThemes.Aurora.Error.G};{UiThemes.Aurora.Error.B}m";
        Assert.True(high.Split(color).Length > calm.Split(color).Length);
    }
}
