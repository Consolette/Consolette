using System.Diagnostics.CodeAnalysis;
using Consolette.Style;
using Consolette.Theming;

using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A horizontal bar chart for visualizing numeric data.
/// </summary>
public sealed class BarChart : IUiComponent
{
    private readonly List<BarChartItem> _items = [];


    /// <summary>Number of items in the chart.</summary>
    public int Count => _items.Count;

    private char _barGlyph = '█';
    private BarChartStyle _style = BarChartStyles.Default;

    /// <summary>Applies a <see cref="BarChartStyle"/> preset.</summary>
    public BarChart WithStyle(BarChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>The active style.</summary>
    public BarChartStyle Style => _style;

    /// <summary>Binds data directly: labels and values come from selectors.</summary>
    public static BarChartBuilder<T> From<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        IEnumerable<T> items, Func<T, string> labelSelector, Func<T, double> valueSelector)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(labelSelector);
        ArgumentNullException.ThrowIfNull(valueSelector);
        return new BarChartBuilder<T>(items, labelSelector, valueSelector);
    }

    /// <summary>Binds data from an async sequence; rows appear as they arrive.</summary>
    public static BarChartBuilder<T> From<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        IAsyncEnumerable<T> items, Func<T, string> labelSelector, Func<T, double> valueSelector)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(labelSelector);
        ArgumentNullException.ThrowIfNull(valueSelector);
        return new BarChartBuilder<T>(ToList(items), labelSelector, valueSelector);
    }

    private static List<T> ToList<T>(IAsyncEnumerable<T> items)
    {
        var list = new List<T>();
        var e = items.GetAsyncEnumerator();
        try
        {
            while (e.MoveNextAsync().AsTask().GetAwaiter().GetResult())
            {
                list.Add(e.Current);
            }
        }
        finally
        {
            e.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        return list;
    }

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
    /// Sets the bar glyph. Default is '█' (full block). Overrides the glyph in the
    /// active <see cref="Style"/> (unless <c>Style.Ascii</c> is set).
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
    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        // Each bar takes one row. No header or footer.
        int rows = Math.Max(Count, 1);
        
        // Measure the width by rendering into a properly-sized buffer.
        var buffer = ScreenBuffer.Create(Math.Max(1, availableWidth), rows);
        int used = Render(buffer, 0, 0, ThemeManager.Current);
        
        int width = 0;
        for (int row = 0; row < used; row++)
        {
            for (int col = 0; col < buffer.Width; col++)
            {
                var cell = buffer.ReadCell(col, row);
                // An empty cell has Rune value 0, not a space.
                if (cell.Rune.Value != 0)
                    width = Math.Max(width, col + 1);
            }
        }
        return (Math.Min(width, availableWidth), used);
    }

    /// <summary>Renders the component into the buffer at (x, y), using at most (width, height).</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Region.Draw(buffer, x, y, width, height, part => Render(part, 0, 0, ThemeManager.Current));
    }

    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        theme ??= ThemeManager.Current;
        if (_items.Count == 0 || row >= buffer.Height)
            return 0;

        double maxValue = _items.Max(item => item.Value);
        if (maxValue <= 0)
            return 0;

        if (_style.Orientation == BarChartOrientation.Vertical)
        {
            return RenderVertical(buffer, column, row, theme, maxValue);
        }

        return RenderHorizontal(buffer, column, row, theme, maxValue);
    }

    private int RenderHorizontal(ScreenBuffer buffer, int column, int row, UiTheme theme, double maxValue)
    {
        int labelWidth = _items.Max(item => Text.CharacterWidth.Width(item.Label));
        int barWidth = buffer.Width - column - labelWidth - 10; // reserve space for value labels
        if (barWidth < 5)
            barWidth = 5;

        char glyph = _style.Ascii ? '#' : (_barGlyph != '█' ? _barGlyph : _style.BarGlyph);
        int currentRow = row;
        for (int i = 0; i < _items.Count; i++)
        {
            if (currentRow >= buffer.Height)
                break;

            BarChartItem item = _items[i];
            int barLength = (int)((item.Value / maxValue) * barWidth);
            UiColor barColor = ResolveBarColor(item, i, theme, maxValue);

            // Render label
            int labelX = column;
            if (_style.LabelInside && barLength > labelWidth + 2)
            {
                // Label goes inside the bar; leave the label column empty.
                labelX = column;
            }

            UiStyle labelStyle = _style.LabelColor is UiColor labelColor
                ? UiStyle.Plain.WithForeground(labelColor)
                : theme.TextStyle;
            string paddedLabel = item.Label.PadRight(labelWidth);
            buffer.WriteText(labelX, currentRow, paddedLabel, labelStyle);

            // Render bar
            int barX = column + labelWidth + 1;
            if (_style.LabelInside && barLength > labelWidth + 2)
            {
                string bar = new(glyph, barLength);
                buffer.WriteText(barX, currentRow, bar, UiStyle.Plain.WithForeground(barColor));
                buffer.WriteText(barX + 1, currentRow, item.Label,
                    UiStyle.Plain.WithForeground(theme.Text).WithBackground(barColor));
            }
            else
            {
                string bar = new(glyph, barLength);
                UiStyle barStyle = UiStyle.Plain.WithForeground(barColor);
                if (_style.Dim)
                {
                    barStyle = barStyle.WithDim();
                }

                buffer.WriteText(barX, currentRow, bar, barStyle);
            }

            // Render value
            if (_style.ShowValues)
            {
                int valueX = barX + barLength + 1;
                string valueText = item.Value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
                UiStyle valueStyle = _style.ValueColor is UiColor valueColor
                    ? UiStyle.Plain.WithForeground(valueColor)
                    : theme.MutedStyle;
                buffer.WriteText(valueX, currentRow, valueText, valueStyle);
            }

            currentRow++;
        }

        return currentRow - row;
    }

    private int RenderVertical(ScreenBuffer buffer, int column, int row, UiTheme theme, double maxValue)
    {
        // Columns grow upward from a baseline; each column is 3 cells wide.
        int colWidth = 3;
        int availableHeight = buffer.Height - row - 1; // leave a baseline row
        if (availableHeight < 2)
            availableHeight = 2;

        char glyph = _style.Ascii ? '#' : (_barGlyph != '█' ? _barGlyph : _style.BarGlyph);
        int totalWidth = _items.Count * colWidth;
        int startX = column + Math.Max(0, (buffer.Width - column - totalWidth) / 2);

        // Column bodies, tallest first.
        for (int i = 0; i < _items.Count; i++)
        {
            BarChartItem item = _items[i];
            int height = Math.Max(1, (int)((item.Value / maxValue) * availableHeight));
            UiColor barColor = ResolveBarColor(item, i, theme, maxValue);
            int x = startX + i * colWidth;
            if (x + colWidth > buffer.Width)
                break;

            for (int h = 0; h < height; h++)
            {
                int y = row + availableHeight - h;
                if (y < row)
                    break;

                buffer.WriteText(x, y, new string(glyph, colWidth),
                    UiStyle.Plain.WithForeground(barColor).WithDim(_style.Dim));
            }
        }

        // Baseline.
        string baseline = new('─', Math.Min(totalWidth, buffer.Width - startX));
        buffer.WriteText(startX, row + availableHeight, baseline, theme.MutedStyle);

        // Labels under the baseline (truncated to the column width).
        for (int i = 0; i < _items.Count; i++)
        {
            string label = _items[i].Label;
            if (label.Length > colWidth)
            {
                label = label.Substring(0, colWidth);
            }

            int x = startX + i * colWidth;
            if (x + colWidth > buffer.Width)
                break;

            buffer.WriteText(x, row + availableHeight + 1, label, theme.MutedStyle);
        }

        return availableHeight + 2;
    }

    private UiColor ResolveBarColor(BarChartItem item, int index, UiTheme theme, double maxValue)
    {
        if (item.Color is UiColor explicitColor)
        {
            return explicitColor;
        }

        if (_style.BarColor is UiColor barColor)
        {
            return barColor;
        }

        if (_style.ColorByValue)
        {
            double percent = item.Value / Math.Max(1, _items.Max(x => x.Value));
            return percent >= 0.9 ? theme.Error : percent >= 0.5 ? theme.Warning : theme.Accent;
        }

        if (_style.Gradient && _items.Count > 1)
        {
            // Step between accent and accent-dim for a gradient effect.
            double t = index / (double)(_items.Count - 1);
            return t < 0.5 ? theme.Accent : theme.AccentDim;
        }

        return theme.Accent;
    }

    private sealed record BarChartItem(string Label, double Value, UiColor? Color);
}
/// <summary>Fluent helpers for bar charts: preset styling and one-shot printing.</summary>
public static class BarChartStyleExtensions
{
    /// <summary>Applies a <see cref="BarChartStyle"/> preset (glyph set and colors).</summary>
    public static BarChart Style(this BarChart chart, BarChartStyle style)
    {
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(style);
        return chart.WithStyle(style);
    }

    /// <summary>Prints the bar chart at the current position and returns the rows used.</summary>
    public static int Print(this BarChart chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        int width = Math.Max(40, 40 + chart.Count * 4);
        var buffer = ScreenBuffer.Create(width, Math.Max(chart.Count, 1));
        chart.Render(buffer, 0, 0);
        UI.PrintTreeRows(buffer, Math.Max(1, chart.Count));
        return Math.Max(1, chart.Count);
    }
}
