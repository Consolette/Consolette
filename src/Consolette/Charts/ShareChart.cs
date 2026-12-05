using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;
using System.Globalization;

namespace Consolette;

/// <summary>Shows which part of the total every value has.</summary>
public sealed class ShareChart : UiBlock<ShareChart>
{
    private readonly List<(string Label, double Value, UiColor? Color)> _items = [];
    private ShareChartStyle _style = ShareChartStyles.Default;
    private char? _glyph;

    /// <summary>One bar for every item of a list.</summary>
    public static ShareChart From<T>(IEnumerable<T> items, Func<T, string> label, Func<T, double> value)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        var chart = new ShareChart();
        foreach (T item in items) chart.Add(label(item), value(item));
        return chart;
    }

    /// <summary>Number of values.</summary>
    public int Count => _items.Count;

    /// <summary>Adds a value. Without a color it gets the accent color of the theme.</summary>
    public ShareChart Add(string label, double value, UiColor? color = null)
    {
        _items.Add((label ?? string.Empty, value, color));
        return this;
    }

    /// <summary>Applies a preset from <see cref="ShareChartStyles"/>.</summary>
    public ShareChart Style(ShareChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Applies a preset from <see cref="ShareChartStyles"/>.</summary>
    public ShareChart WithStyle(ShareChartStyle style) => Style(style);

    /// <summary>Sets the character of the bars. It wins over the preset.</summary>
    public ShareChart WithGlyph(char glyph)
    {
        _glyph = glyph;
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        double total = _items.Sum(item => Math.Max(0, item.Value));
        if (total <= 0) return [];

        string[] numbers = [.. _items.Select(item => _style.ShowValues
            ? string.Create(CultureInfo.InvariantCulture, $" {item.Value:0.0} ({Math.Max(0, item.Value) / total * 100:0.0}%)") : "")];
        int number = numbers.Max(n => n.Length);
        int label = Math.Min(_items.Max(item => CharacterWidth.Width(item.Label)), Math.Max(1, width / 3));
        // In a very narrow window the bar is more useful than the numbers.
        if (width - label - 1 - number < 6) (number, numbers) = (0, [.. numbers.Select(_ => "")]);
        int room = Math.Max(1, width - label - 1 - number);

        UiStyle labelStyle = _style.LabelColor is { } l ? UiStyle.Plain.WithForeground(l) : theme.TextStyle;
        UiStyle valueStyle = _style.ValueColor is { } v ? UiStyle.Plain.WithForeground(v) : theme.MutedStyle;
        char glyph = _glyph ?? _style.BarGlyph ?? '█';
        return [.. _items.Select((item, i) =>
        {
            UiStyle bar = UiStyle.Plain.WithForeground(item.Color ?? _style.BarColor ?? theme.Accent).WithDim(_style.Dim);
            int length = (int)Math.Round(Math.Max(0, item.Value) / total * room);
            return Rows.Of(Rows.Shorten(item.Label, label), labelStyle).Pad(label + 1)
                .Put(Rows.Repeat(glyph, length), bar).Put(numbers[i], valueStyle);
        })];
    }

    /// <summary>Draws the chart into the buffer at (column, row) and returns the rows used.</summary>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        using var scope = ThemeManager.Use(theme ?? ThemeManager.Current);
        return RenderComponent(buffer, column, row, buffer.Width - column, buffer.Height - row);
    }
}
