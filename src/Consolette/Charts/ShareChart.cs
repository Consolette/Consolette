using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Shows which part of the total every value has.</summary>
public sealed partial class ShareChart : UiBlock<ShareChart>
{
    private readonly List<(string Label, double Value, UiColor? Color)> _items = [];
    private ShareChartStyle _style = ShareChartStyles.Default;
    private char? _glyph;
    private int _top;
    private string _others = string.Empty;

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

    /// <summary>Shows only the largest parts, the largest one first. All others are added up at the end.</summary>
    public ShareChart Top(int count, string others = "Others")
    {
        _top = Math.Max(1, count);
        _others = others ?? string.Empty;
        return this;
    }

    /// <summary>Applies a preset from <see cref="ShareChartStyles"/>.</summary>
    public ShareChart Style(ShareChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Sets the character of the bars. It wins over the preset.</summary>
    public ShareChart Glyph(char glyph)
    {
        _glyph = glyph;
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        List<(string Label, double Value, UiColor? Color)> items = _items;
        if (_top > 0)
        {
            items = [.. _items.OrderByDescending(i => i.Value)];
            if (items.Count > _top + 1) items = [.. items.Take(_top), (_others, items.Skip(_top).Sum(i => Math.Max(0, i.Value)), theme.Muted)];
        }

        double total = items.Sum(item => Math.Max(0, item.Value));
        if (!(total > 0) || !double.IsFinite(total)) return [];
        if (_style.OneBar) return OneBar(items, total, width, theme);

        string format = items.TrueForAll(item => Math.Abs(item.Value % 1) < 1e-9) ? "#,0" : "#,0.0";
        string[] numbers = [.. items.Select(item => _style.ShowValues
            ? string.Create(CultureInfo.InvariantCulture, $" {item.Value.ToString(format, CultureInfo.InvariantCulture)} ({Math.Max(0, item.Value) / total * 100:0.0}%)") : "")];
        int number = numbers.Max(n => n.Length);
        int label = Math.Min(items.Max(item => CharacterWidth.Width(item.Label)), Math.Max(1, width / 3));
        // In a very narrow window the bar is more useful than the numbers.
        if (width - label - 1 - number < 6) (number, numbers) = (0, [.. numbers.Select(_ => "")]);
        int room = Math.Max(1, width - label - 1 - number);

        UiStyle labelStyle = _style.LabelColor is { } l ? UiStyle.Plain.WithForeground(l) : theme.TextStyle;
        UiStyle valueStyle = _style.ValueColor is { } v ? UiStyle.Plain.WithForeground(v) : theme.MutedStyle;
        char glyph = _glyph ?? _style.BarGlyph ?? '█';
        return [.. items.Select((item, i) =>
        {
            UiStyle bar = UiStyle.Plain.WithForeground(item.Color ?? _style.BarColor ?? theme.Accent).WithDim(_style.Dim);
            int length = (int)Math.Round(Math.Max(0, item.Value) / total * room);
            return RowKit.Of(RowKit.Shorten(item.Label, label), labelStyle).Pad(label + 1)
                .Put(RowKit.Repeat(glyph, length), bar).Put(numbers[i], valueStyle);
        })];
    }

    /// <summary>One bar that is divided into the parts, and a row of names below it.</summary>
    private List<Row> OneBar(List<(string Label, double Value, UiColor? Color)> items, double total, int width, UiTheme theme)
    {
        bool ascii = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii;
        int visible = items.Count(i => i.Value > 0), used = 0, seen = 0;
        double before = 0;
        var bar = new Row();
        var names = new List<(Row, string)>();
        for (int i = 0; i < items.Count; i++)
        {
            (string label, double value, UiColor? own) = items[i];
            UiColor color = own ?? _style.BarColor ?? theme.SeriesColor(i);
            char glyph = _glyph ?? (ascii ? "#=+o"[i % 4] : LineGlyphs.Textures[i % LineGlyphs.Textures.Length]);
            // Without colors every part has its own raster. On a screen with colors the parts are solid.
            UiStyle style = UiStyle.Plain.Color(color);
            if (!ascii && _glyph is null) style = style.On(color);
            string name = !_style.ShowValues ? label : string.Create(CultureInfo.InvariantCulture, $"{label} {Math.Max(0, value) / total * 100:0.0}%");
            names.Add((RowKit.Of(glyph.ToString(), style), name));
            if (value <= 0) continue;

            // Also a very small part gets a cell, as long as there is one for each.
            before += value;
            seen++;
            int end = (int)Math.Round(before / total * width);
            if (width >= visible) end = Math.Clamp(end, used + 1, width - (visible - seen));
            bar.Put(RowKit.Repeat(glyph, end - used), style);
            used = Math.Max(used, end);
        }

        return [bar, .. ChartLabels.Legend(names, width, theme)];
    }

    /// <summary>Draws the chart into the buffer at (column, row) and returns the rows used.</summary>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        using var scope = ThemeManager.Use(theme ?? ThemeManager.Current);
        return RenderComponent(buffer, column, row, buffer.Width - column, buffer.Height - row);
    }
}
