using System.Text;
using Consolette;
using Consolette.Rendering;

namespace Consolette.Tests;

public class BarChartTests
{
    [Fact]
    public void Empty_chart_says_that_there_is_no_data()
    {
        var chart = new BarChart();
        var buffer = ScreenBuffer.Create(80, 24);
        int rows = chart.Render(buffer);
        Assert.Equal(1, rows);
        Assert.Equal("(no data)", chart.ToText());
    }

    [Fact]
    public void Single_bar_renders()
    {
        var chart = new BarChart();
        chart.Add("Test", 10.0);

        var buffer = ScreenBuffer.Create(80, 24);
        int rows = chart.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        Assert.Equal(1, rows);
        // Check that 'T' is in row 0
        bool foundT = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('T'))
            {
                foundT = true;
                break;
            }
        }
        Assert.True(foundT);
    }

    [Fact]
    public void Bars_scaled_to_maximum_value()
    {
        var chart = new BarChart();
        chart.Add("Small", 5.0);
        chart.Add("Large", 10.0);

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
    public void Custom_glyph_used_for_bars()
    {
        var chart = new BarChart();
        chart = chart.Glyph('▓');
        chart.Add("Test", 10.0);

        var buffer = ScreenBuffer.Create(80, 24);
        chart.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        // Check that '▓' is in row 0
        bool foundGlyph = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('▓'))
            {
                foundGlyph = true;
                break;
            }
        }
        Assert.True(foundGlyph);
    }

    [Fact]
    public void Clipping_at_bottom_of_buffer()
    {
        var chart = new BarChart();
        for (int i = 0; i < 10; i++)
        {
            chart.Add($"Bar {i}", i * 1.0);
        }

        var buffer = ScreenBuffer.Create(80, 5);
        int rows = chart.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        Assert.Equal(5, rows);
    }

    [Fact]
    public void Only_zeros_still_show_the_names()
    {
        var chart = new BarChart();
        chart.Add("Zero", 0.0);

        var buffer = ScreenBuffer.Create(80, 24);
        int rows = chart.Render(buffer);

        Assert.Equal(1, rows); // "0 errors today" is a result too
        Assert.StartsWith("Zero", chart.ToText(), StringComparison.Ordinal);
        Assert.Contains(" 0", chart.ToText(), StringComparison.Ordinal);
    }
}
