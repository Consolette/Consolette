namespace Consolette.Tests;

public sealed class HistogramTests
{
    private static readonly double[] Weights = [1.2, 1.9, 2.1, 2.4, 2.6, 2.7, 3.1, 3.3, 3.3, 4.2, 5.8];

    [Fact]
    public void Numbers_become_bars() => Shown.Is("""
          │                    ▄▄▄▄▄
          │          ▁▁▁▁▁▁▁▁▁▁█████
        2 ┤          ███████████████
          │▄▄▄▄▄▄▄▄▄▄███████████████     ▄▄▄▄▄          ▄▄▄▄▄
          │█████████████████████████     █████          █████
        0 └┬─────────┬─────────┬─────────┬─────────┬─────────┬
          1 kg      2 kg      3 kg      4 kg      5 kg    6 kg
        """, new Histogram(Weights).Step(0.5).Unit(" kg").Height(5));

    [Fact]
    public void Every_value_is_counted_once()
    {
        var random = new Random(3);
        for (int round = 0; round < 200; round++)
        {
            double scale = Math.Pow(10, random.Next(-6, 9));
            double[] values = [.. Enumerable.Range(0, random.Next(1, 400)).Select(_ => (random.NextDouble() - 0.3) * scale)];
            string text = new Histogram(values).Style(HistogramStyles.Lying).ToText(80);
            Assert.Equal(values.Length, text.TrimEnd().Split('\n').Sum(row => int.Parse(row.TrimEnd().Split(' ')[^1])));
        }
    }

    [Fact]
    public void Whole_numbers_have_a_bar_each() => Shown.Is("""
        1 ████████████████████████ 2
        2 ████████████████████████████████████ 3
        3 ████████████ 1
        """, new Histogram(1, 1, 2, 2, 2, 3).Style(HistogramStyles.Lying), 40);

    [Fact]
    public void Steps_is_the_most_number_of_bars()
    {
        for (int steps = 1; steps < 20; steps++)
        {
            int rows = new Histogram(Weights).Steps(steps).Style(HistogramStyles.Lying).ToText(60).TrimEnd().Split('\n').Length;
            Assert.InRange(rows, 1, steps + 1); // the last value can need one more
        }
    }

    [Fact]
    public void Marks_have_their_name_above()
    {
        string text = new Histogram(Weights).MarkMiddle().Mark(5, "limit").ToText(60);
        Assert.Contains("middle 2.7", text);
        Assert.Contains("limit 5", text);
        Assert.Contains("╎", text);
    }

    [Fact]
    public void Summary_is_one_sentence() =>
        Assert.EndsWith("6 values, middle 3.5, 95 of 100 up to 5.75", new Histogram(1, 2, 3, 4, 5, 6).Summary().ToText(60).TrimEnd());

    [Fact]
    public void Special_values_do_no_harm()
    {
        Shown.Is("(no data)", new Histogram());
        Shown.Is("(no data)", new Histogram(double.NaN));
        Assert.Equal(new Histogram(1, 3, 2).ToText(40), new Histogram(1, double.NaN, 3, double.PositiveInfinity, 2).ToText(40));
        Shown.Is("""
            3 ┤████████
            2 ┤████████
            1 ┤████████
            0 └───┬─────
                  7
            """, new Histogram(7, 7, 7).Height(3), 40);
        foreach (int width in (int[])[80, 20, 7, 3, 1])
        {
            foreach (double[] values in (double[][])[[1e300, -1e300, 5], [1e-300, 2e-300], [double.MaxValue, double.MinValue], [0], [-5, -5.0001]])
            {
                foreach (HistogramStyle style in HistogramStyles.All)
                    Assert.All(new Histogram(values).MarkMiddle().Style(style).ToText(width).Split('\n'), row => Assert.True(row.Length <= width, row));
            }
        }
    }

    [Fact]
    public void The_looks_are_different() => Shown.Presets<HistogramStyle>(typeof(HistogramStyles), style => new Histogram(Weights).Style(style));
}
