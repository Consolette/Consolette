using Consolette.Style;
using Consolette.Theming;

using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A chart that shows data as a proportion of a total (like a pie chart, but in the terminal).
/// </summary>
public sealed class ShareChart : IUiComponent
{
    private readonly List<ShareChartItem> _items = [];


    /// <summary>Number of items in the chart.</summary>
    public int Count => _items.Count;

    private char _barGlyph = '█';
    private ShareChartStyle _style = ShareChartStyles.Default;

    /// <summary>Applies a <see cref="ShareChartStyle"/> preset.</summary>
    public ShareChart WithStyle(ShareChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>The active style.</summary>
    public ShareChartStyle Style => _style;

    /// <summary>
    /// Adds a segment to the chart.
    /// </summary>
    /// <param name="label">The label for the segment.</param>
    /// <param name="value">The numeric value of the segment.</param>
    /// <param name="color">The color of the segment. If null, uses the theme's accent color.</param>
    public ShareChart Add(string label, double value, UiColor? color = null)
    {
        _items.Add(new ShareChartItem(label, value, color));
        return this;
    }

    /// <summary>
    /// Sets the bar glyph. Default is '█' (full block).
    /// </summary>
    /// <param name="glyph">The character to use for bars.</param>
    public ShareChart WithGlyph(char glyph)
    {
        _barGlyph = glyph;
        return this;
    }

    /// <summary>
    /// Renders the share chart into the buffer at the specified position.
    /// </summary>
    /// <param name="buffer">The buffer to render into.</param>
    /// <param name="column">The column to start rendering at (0-based).</param>
    /// <param name="row">The row to start rendering at (0-based).</param>
    /// <param name="theme">The theme to use for colors. If null, uses the current theme.</param>
    /// <returns>The number of rows used.</returns>
    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        // Each item takes one row. No header or footer.
        int rows = Math.Max(_items.Count, 1);
        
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

        double total = _items.Sum(item => item.Value);
        if (total <= 0)
            return 0;

        int labelWidth = _items.Max(item => Text.CharacterWidth.Width(item.Label));
        int barWidth = buffer.Width - column - labelWidth - 15; // reserve space for value and percent labels
        if (barWidth < 5)
            barWidth = 5;

        int currentRow = row;
        for (int i = 0; i < _items.Count; i++)
        {
            if (currentRow >= buffer.Height)
                break;

            ShareChartItem item = _items[i];
            double share = item.Value / total;
            int barLength = (int)(share * barWidth);
            UiColor barColor = item.Color ?? (_style.BarColor ?? theme.Accent);
            char glyph = _style.Ascii ? '#' : (_style.BarGlyph ?? '█');

            // Render label
            UiStyle labelStyle = _style.LabelColor is UiColor labelColor
                ? UiStyle.Plain.WithForeground(labelColor)
                : theme.TextStyle;
            string paddedLabel = item.Label.PadRight(labelWidth);
            buffer.WriteText(column, currentRow, paddedLabel, labelStyle);

            // Render bar
            int barX = column + labelWidth + 1;
            string bar = new(glyph, barLength);
            UiStyle barStyle = UiStyle.Plain.WithForeground(barColor);
            if (_style.Dim)
            {
                barStyle = barStyle.WithDim();
            }

            buffer.WriteText(barX, currentRow, bar, barStyle);

            // Render value and percent
            int valueX = barX + barLength + 1;
            string valueText = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0:F1} ({1:P1})", item.Value, share);
            buffer.WriteText(valueX, currentRow, valueText, theme.MutedStyle);

            currentRow++;
        }

        return currentRow - row;
    }

    private sealed record ShareChartItem(string Label, double Value, UiColor? Color);
}
/// <summary>Fluent helpers for share charts: preset styling and one-shot printing.</summary>
public static class ShareChartStyleExtensions
{
    /// <summary>Applies a <see cref="ShareChartStyle"/> preset (glyph set and colors).</summary>
    public static ShareChart Style(this ShareChart chart, ShareChartStyle style)
    {
        ArgumentNullException.ThrowIfNull(chart);
        ArgumentNullException.ThrowIfNull(style);
        return chart.WithStyle(style);
    }

    /// <summary>Prints the share chart at the current position and returns the rows used.</summary>
    public static int Print(this ShareChart chart)
    {
        ArgumentNullException.ThrowIfNull(chart);
        int width = Math.Max(40, 40 + chart.Count * 4);
        var buffer = ScreenBuffer.Create(width, Math.Max(chart.Count, 1));
        chart.Render(buffer, 0, 0);
        UI.PrintTreeRows(buffer, Math.Max(1, chart.Count));
        return Math.Max(1, chart.Count);
    }
}
