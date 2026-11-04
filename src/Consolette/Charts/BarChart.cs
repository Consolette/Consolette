using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// A horizontal bar chart for visualizing numeric data.
/// </summary>
public sealed class BarChart
{
    private readonly List<BarChartItem> _items = [];
    private char _barGlyph = '█';

    /// <summary>
    /// Adds a bar to the chart.
    /// </summary>
    /// <param name="label">The label for the bar.</param>
    /// <param name="value">The numeric value of the bar.</param>
    /// <param name="color">The color of the bar. If null, uses the theme's accent color.</param>
    public BarChart Add(string label, double value, UiColor? color = null)
    {
        _items.Add(new BarChartItem(label, value, color));
        return this;
    }

    /// <summary>
    /// Adds multiple bars to the chart.
    /// </summary>
    /// <param name="labels">The labels for the bars.</param>
    /// <param name="values">The values for the bars.</param>
    public BarChart AddRange(IEnumerable<string> labels, IEnumerable<double> values, IEnumerable<UiColor?>? colors = null)
    {
        var colorList = colors?.ToList() ?? [];
        int i = 0;
        foreach (string label in labels)
        {
            double value = values.ElementAt(i);
            UiColor? color = i < colorList.Count ? colorList[i] : null;
            Add(label, value, color);
            i++;
        }
        return this;
    }

    /// <summary>
    /// Sets the bar glyph. Default is '█' (full block).
    /// </summary>
    /// <param name="glyph">The character to use for bars.</param>
    public BarChart WithGlyph(char glyph)
    {
        _barGlyph = glyph;
        return this;
    }

    /// <summary>
    /// Renders the bar chart into the buffer at the specified position.
    /// </summary>
    /// <param name="buffer">The buffer to render into.</param>
    /// <param name="column">The column to start rendering at (0-based).</param>
    /// <param name="row">The row to start rendering at (0-based).</param>
    /// <param name="theme">The theme to use for colors. If null, uses the current theme.</param>
    /// <returns>The number of rows used.</returns>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        theme ??= ThemeManager.Current;
        if (_items.Count == 0 || row >= buffer.Height)
            return 0;

        double maxValue = _items.Max(item => item.Value);
        if (maxValue <= 0)
            return 0;

        int labelWidth = _items.Max(item => Text.CharacterWidth.Width(item.Label));
        int barWidth = buffer.Width - column - labelWidth - 10; // reserve space for value labels
        if (barWidth < 5)
            barWidth = 5;

        int currentRow = row;
        for (int i = 0; i < _items.Count; i++)
        {
            if (currentRow >= buffer.Height)
                break;

            BarChartItem item = _items[i];
            int barLength = (int)((item.Value / maxValue) * barWidth);
            UiColor barColor = item.Color ?? theme.Accent;

            // Render label
            string paddedLabel = item.Label.PadRight(labelWidth);
            buffer.WriteText(column, currentRow, paddedLabel, theme.TextStyle);

            // Render bar
            int barX = column + labelWidth + 1;
            string bar = new(_barGlyph, barLength);
            buffer.WriteText(barX, currentRow, bar, UiStyle.Plain.WithForeground(barColor));

            // Render value
            int valueX = barX + barLength + 1;
            string valueText = item.Value.ToString("F1");
            buffer.WriteText(valueX, currentRow, valueText, theme.MutedStyle);

            currentRow++;
        }

        return currentRow - row;
    }

    private sealed record BarChartItem(string Label, double Value, UiColor? Color);
}