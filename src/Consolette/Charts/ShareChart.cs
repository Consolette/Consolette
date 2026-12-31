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
    public static ShareChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, double> value)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(value);
        var chart = new ShareChart();
        foreach (T item in items) chart.Add(label(item), value(item));
        return chart;
    }

    /// <summary>One part for every entry of a dictionary of names and numbers.</summary>
    public static ShareChart From<TKey, TValue>(IEnumerable<KeyValuePair<TKey, TValue>> entries) where TValue : System.Numerics.INumber<TValue> =>
        From(entries, entry => RowKit.Text(entry.Key), entry => double.CreateChecked(entry.Value));

    private protected override Lock Gate { get; } = new();

    /// <summary>Number of values.</summary>
    public int Count => _items.Count;

    /// <summary>Adds a value. Without a color it gets the accent color of the theme.</summary>
    public ShareChart Add(StyledLine label, double value, UiColor? color = null)
    {
        lock (Gate) _items.Add((RowKit.OneRow(label.Plain()), value, color));
        return Redrawn();
    }

    /// <summary>Shows only the largest parts, the largest one first. All others are added up at the end.</summary>
    public ShareChart Top(int count, StyledLine? others = null)
    {
        _top = Math.Max(1, count);
        _others = others.Or(Said("Others"));
        return Redrawn();
    }

    /// <summary>Applies a preset from <see cref="ShareChartStyles"/>.</summary>
    public ShareChart Style(ShareChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>Sets the character of the bars. It wins over the preset.</summary>
    public ShareChart Glyph(char glyph)
    {
        _glyph = glyph;
        return Redrawn();
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        (List<(string Label, double Value, UiColor? Color)> items, double total) = Shown(theme.Muted);
        if (items.Count == 0) return RowKit.NoData(theme);
        if (_style.OneBar) return OneBar(items, total, width, theme);

        int decimals = ChartNumbers.Decimals(items.Select(item => item.Value));
        string[] numbers = [.. items.Select(item => !_style.ShowValues ? ""
            : double.IsFinite(item.Value) ? $" {Number(item.Value, decimals)} ({ValueFormat.Percent(item.Value, total, 1)})" : " –")];
        int number = numbers.Max(CharacterWidth.Width);
        int label = Math.Min(items.Max(item => CharacterWidth.Width(item.Label)), Math.Max(1, width / 3));
        // In a very narrow window the bar is more useful than the numbers.
        if (width - label - 1 - number < 6) (number, numbers) = (0, [.. numbers.Select(_ => "")]);
        int room = Math.Max(1, width - label - 1 - number);

        UiStyle labelStyle = _style.LabelColor is { } l ? UiStyle.Plain.Color(l) : theme.TextStyle;
        UiStyle valueStyle = _style.ValueColor is { } v ? UiStyle.Plain.Color(v) : theme.MutedStyle;
        char glyph = _glyph ?? _style.BarGlyph ?? '█';
        return [.. items.Select((item, i) =>
        {
            UiStyle bar = UiStyle.Plain.Color(item.Color ?? _style.BarColor ?? theme.Accent).Dim(_style.Dim);
            int length = (int)Math.Round(ChartNumbers.Part(item.Value) / total * room);
            return RowKit.Of(RowKit.Shorten(item.Label, label), labelStyle).Pad(label + 1)
                .Put(RowKit.Repeat(glyph, length), bar).Put(numbers[i], valueStyle);
        })];
    }

    /// <summary>The parts that are drawn, and their sum. A value that is no number, such as 0/0, is no part of it.</summary>
    private (List<(string Label, double Value, UiColor? Color)> Parts, double Total) Shown(UiColor? others)
    {
        List<(string Label, double Value, UiColor? Color)> parts = _items;
        if (_top > 0)
        {
            parts = [.. _items.OrderByDescending(part => ChartNumbers.Part(part.Value))];
            if (parts.Count > _top + 1) parts = [.. parts.Take(_top), (_others, parts.Skip(_top).Sum(part => ChartNumbers.Part(part.Value)), others)];
        }

        double total = parts.Sum(part => ChartNumbers.Part(part.Value));
        return (parts, total > 0 ? Math.Min(total, double.MaxValue) : 1); // the names with 0% say more than nothing
    }

    /// <summary>One bar that is divided into the parts, and a row of names below it.</summary>
    private List<Row> OneBar(List<(string Label, double Value, UiColor? Color)> items, double total, int width, UiTheme theme)
    {
        bool ascii = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii;
        int visible = items.Count(i => ChartNumbers.Part(i.Value) > 0), used = 0, seen = 0;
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
            string name = !_style.ShowValues ? label : $"{label} {(double.IsFinite(value) ? ValueFormat.Percent(value, total, 1) : "–")}";
            names.Add((RowKit.Of(glyph.ToString(), style), name));
            if (ChartNumbers.Part(value) == 0) continue;

            // Also a very small part gets a cell, as long as there is one for each.
            before += value;
            seen++;
            int end = Math.Min(width, (int)Math.Round(before / total * width));
            if (width >= visible) end = Math.Clamp(end, used + 1, width - (visible - seen));
            bar.Put(RowKit.Repeat(glyph, end - used), style);
            used = Math.Max(used, end);
        }

        if (visible == 0) bar.Put(RowKit.Repeat('─', width), theme.BorderStyle);
        return [bar, .. ChartLabels.Legend(names, width, theme)];
    }

    /// <summary>Draws the chart into the buffer at (column, row) and returns the rows used.</summary>
    public int Render(ScreenBuffer buffer, int column = 0, int row = 0, UiTheme? theme = null)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        using IDisposable? scope = theme is null ? null : ThemeManager.Use(theme);
        return RenderComponent(buffer, column, row, buffer.Width - column, buffer.Height - row);
    }
}
