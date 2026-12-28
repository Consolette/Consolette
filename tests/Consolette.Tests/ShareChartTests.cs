using System.Text;
using Consolette;
using Consolette.Rendering;

namespace Consolette.Tests;

public class ShareChartTests
{
    [Fact]
    public void Empty_chart_says_that_there_is_no_data()
    {
        var chart = new ShareChart();
        var buffer = ScreenBuffer.Create(80, 24);
        int rows = chart.Render(buffer);
        Assert.Equal(1, rows);
        Assert.Equal("(no data)", chart.ToText());
    }

    [Fact]
    public void Single_segment_renders()
    {
        var chart = new ShareChart();
        chart.Add("Test", 10.0);

        var buffer = ScreenBuffer.Create(80, 24);
        int rows = chart.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        Assert.Equal(1, rows);
        // Check that 'T' and '%' are in row 0
        bool foundT = false, foundPercent = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('T')) foundT = true;
            if (buffer.ReadCell(col, 0).Rune == new Rune('%')) foundPercent = true;
        }
        Assert.True(foundT && foundPercent);
    }

    [Fact]
    public void Segments_shown_as_percentage_of_total()
    {
        var chart = new ShareChart();
        chart.Add("A", 25.0);
        chart.Add("B", 75.0);

        var buffer = ScreenBuffer.Create(80, 24);
        chart.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        // Check that '2' and '7' appear (from 25.0% and 75.0%)
        bool found2 = false, found7 = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('2')) found2 = true;
            if (buffer.ReadCell(col, 1).Rune == new Rune('7')) found7 = true;
        }
        Assert.True(found2 && found7);
    }

    [Fact]
    public void Bars_scaled_to_proportion_of_total()
    {
        var chart = new ShareChart();
        chart.Add("Small", 10.0);
        chart.Add("Large", 90.0);

        var buffer = ScreenBuffer.Create(80, 24);
        chart.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        // Count '█' in each row
        int smallBarLength = 0, largeBarLength = 0;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('█')) smallBarLength++;
            if (buffer.ReadCell(col, 1).Rune == new Rune('█')) largeBarLength++;
        }

        Assert.True(largeBarLength > smallBarLength);
    }

    [Fact]
    public void Only_zeros_still_show_the_names()
    {
        var chart = new ShareChart();
        chart.Add("Zero", 0.0);

        var buffer = ScreenBuffer.Create(80, 24);
        int rows = chart.Render(buffer);

        Assert.Equal(1, rows); // "0 errors today" is a result too
        Assert.StartsWith("Zero", chart.ToText(), StringComparison.Ordinal);
        Assert.Contains(" 0", chart.ToText(), StringComparison.Ordinal);
    }
}
