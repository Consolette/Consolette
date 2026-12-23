using System.Globalization;
using Xunit;

namespace Consolette.Tests;

/// <summary>Every value of a histogram is counted in the step that its numbers name.</summary>
public class HistogramStepTests
{
    /// <summary>The last number of every row.</summary>
    private static int[] Counts(Histogram chart) =>
        [.. chart.Style(HistogramStyles.Lying).ToText(60).TrimEnd().Split('\n').Select(row => int.Parse(row.TrimEnd().Split(' ')[^1], CultureInfo.InvariantCulture))];

    [Fact]
    public void A_value_on_an_edge_belongs_to_the_step_that_begins_there()
    {
        // 0.6 / 0.2 is 2.9999999999999996. The highest value stays in the last step.
        Assert.Equal([1, 2, 2, 2, 3], Counts(new Histogram(0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9, 1.0).Step(0.2)));
        Assert.Equal([.. Enumerable.Repeat(1, 28), 2], Counts(new Histogram([.. Enumerable.Range(0, 30).Select(i => i / 10.0)]).Step(0.1)));
        Assert.Equal([1, 1, 1], Counts(new Histogram(-0.3, -0.2, -0.05).Step(0.1)));
    }

    [Fact]
    public void A_step_that_is_much_too_small_still_ends()
    {
        string text = string.Empty;
        Speed.AssertFast(500, () => text = new Histogram(1, 2, 3).Step(double.Epsilon).ToText(40));
        Assert.NotEmpty(text);
        Assert.NotEmpty(new Histogram(1e300, -1e300, 5).Step(1e-300).ToText(40));
        Assert.NotEmpty(new Histogram(5, 5).Step(double.Epsilon).ToText(40));
    }
}
