using System.Globalization;
using System.Runtime.CompilerServices;

namespace Consolette;

// Bars with several values for every label: below each other or in one bar.
public sealed partial class BarChart
{
    private const string AsciiTextures = "#=+o";

    private string[] _series = [];
    private UiColor[] _colors = [];
    private bool _stacked, _full;

    /// <summary>Several values for every item, below each other or, with <see cref="Stacked"/>, in one bar:
    /// <c>BarChart.From(tests, t => t.Name, ("Passed", t => t.Passed), ("Failed", t => t.Failed)).Stacked()</c>.</summary>
    public static BarChart From<T>(IEnumerable<T> items, Func<T, StyledLine> label, params (string Name, Func<T, double> Value)[] series)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(series);
        var chart = new BarChart().Series(series.Select(s => s.Name));
        foreach (T item in items) chart.Add(label(item), [.. series.Select(s => s.Value(item))]);
        return chart;
    }

    /// <summary>The names of the values that every label has: <c>.Series("2025", "2026").Add("Shop", 40, 52)</c>.</summary>
    [OverloadResolutionPriority(1)]
    public BarChart Series(params StyledLine[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return Series(names.Select(StyledLines.Plain));
    }

    /// <summary>The names of the values that every label has, from a list.</summary>
    public BarChart Series(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        _series = [.. names.Select(RowKit.OneRow)];
        return this;
    }

    /// <summary>A color for every series. Without it they come from the theme.</summary>
    public BarChart Colors(params UiColor[] colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        _colors = [.. colors];
        return this;
    }

    /// <summary>Adds a label with one value for every series.</summary>
    public BarChart Add(StyledLine label, params double[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.Length == 1 ? Add(label, values[0], (UiColor?)null)
            : Add(new ChartItem(label.Plain(), values.Where(double.IsFinite).Sum(), null, Tone.Default, [.. values]));
    }

    /// <summary>Replaces the values of a label, or adds them: for charts that change while they are shown.</summary>
    public BarChart Set(StyledLine label, params double[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Length == 1) return base.Set(label, values[0]);
        return Change(label, values.Where(double.IsFinite).Sum(), [.. values]) ? this : Add(label, values);
    }

    /// <summary>
    /// Puts the values of a label into one bar. With <paramref name="full"/> every bar has the whole length and shows
    /// what part every value has.
    /// </summary>
    public BarChart Stacked(bool full = false)
    {
        (_stacked, _full) = (true, full);
        return this;
    }

    private List<Row> Several(List<ChartItem> items, int width, UiTheme theme)
    {
        int count = Math.Max(items.Max(i => i.Parts?.Length ?? 1), 1);
        bool ascii = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii;
        var rows = new List<Row>();
        if (_series.Any(s => s.Length > 0))
            rows.AddRange(ChartLabels.Legend(_series.Take(count).Select((name, s) => (Cells(s, _stacked ? 2 : 1, theme, ascii, !_stacked), name)), width, theme));

        if (!_stacked)
        {
            // One bar for every value, with a free row between two labels. A long label goes on beside the next bars.
            int longest = Math.Max(1, Math.Min(items.Max(i => CharacterWidth.Width(i.Label)), width / 3));
            var flat = new List<ChartItem>();
            foreach (ChartItem item in items)
            {
                string[] name = Wraps ? [.. Label(item.Label, longest, default).Select(r => string.Concat(r.Select(p => p.Text)))] : [item.Label];
                for (int s = 0; s < count; s++)
                {
                    string part = s >= name.Length ? string.Empty : s == count - 1 ? string.Join(' ', name[s..]) : name[s];
                    flat.Add(new ChartItem(part, PartOf(item, s), ColorOf(theme, s), Tone.Default));
                }
            }

            List<Row> bars = Bars(flat, width, theme, count);
            if (bars.Count == 0) return [];
            if (rows.Count > 0) rows.Add([]);
            return [.. rows, .. bars];
        }

        double high = 0, low = 0;
        foreach (ChartItem item in items)
        {
            (double up, double down) = Sums(item, count);
            high = Math.Max(high, up);
            low = Math.Min(low, down);
        }

        if (_full) low = 0;
        if (Limit is { } limit && !_full) high = limit;
        if (items.Count == 0 || high < low) return [];
        string[] numbers = [.. items.Select(i => _style.ShowValues ? Number(i.Value) : string.Empty)];
        int number = numbers.Max(CharacterWidth.Width);
        int label = Math.Min(items.Max(i => CharacterWidth.Width(i.Label)), Math.Max(1, width / 3));
        if (width - label - 2 - number < 6) number = 0;
        int room = Math.Max(1, width - label - 1 - (number > 0 ? number + 1 : 0));
        int left = low < 0 ? Math.Clamp((int)Math.Round(-low / (high - low) * room), 1, Math.Max(1, room - 2)) : 0;
        int right = Math.Max(1, room - left - (left > 0 ? 1 : 0));
        if (rows.Count > 0) rows.Add([]);

        for (int i = 0; i < items.Count; i++)
        {
            List<Row> names = Label(items[i].Label, label, _style.LabelColor is { } l ? l : theme.TextStyle);
            Row row = names[0].Pad(label + 1);
            (double up, double down) = Sums(items[i], count);
            if (left > 0)
            {
                Row bar = Stack(items[i], count, down, low, left, theme, ascii);
                row.Put(RowKit.Space(left - bar.Columns()), default).Put(bar).Put("│", theme.BorderStyle);
            }

            row.Put(Stack(items[i], count, up, _full ? up : high, right, theme, ascii));
            if (number > 0) row.Put(" " + numbers[i], _style.ValueColor is { } v ? v : theme.MutedStyle);
            rows.Add(row);
            rows.AddRange(names.Skip(1));
        }

        return rows;
    }

    private UiColor ColorOf(UiTheme theme, int series) =>
        series < _colors.Length && _colors[series].Kind != ColorKind.None ? _colors[series] : theme.SeriesColor(series);

    private static double PartOf(ChartItem item, int series) =>
        item.Parts is null ? series == 0 ? item.Value : 0 : series < item.Parts.Length ? item.Parts[series] : 0;

    /// <summary>What stands to the right and to the left of the zero line.</summary>
    private static (double Up, double Down) Sums(ChartItem item, int count)
    {
        double up = 0, down = 0;
        for (int s = 0; s < count; s++)
        {
            double value = PartOf(item, s);
            if (value > 0 && double.IsFinite(value)) up += value;
            else if (value < 0 && double.IsFinite(value)) down += value;
        }

        return (up, down);
    }

    /// <summary>The parts of one side of a bar. Every part that is not zero gets a cell as long as there is room.</summary>
    private Row Stack(ChartItem item, int count, double sum, double end, int room, UiTheme theme, bool ascii)
    {
        var row = new Row();
        if (sum == 0 || end == 0) return row;
        int all = Math.Clamp((int)Math.Round(sum / end * room), 1, room), used = 0;
        double before = 0;
        bool toTheLeft = sum < 0;
        int waiting = Enumerable.Range(0, count).Count(s => double.IsFinite(PartOf(item, s)) && PartOf(item, s) != 0 && PartOf(item, s) < 0 == toTheLeft);
        for (int k = 0; k < count; k++)
        {
            int s = toTheLeft ? count - 1 - k : k; // the first part is always beside the zero line
            double value = PartOf(item, s);
            if (!double.IsFinite(value) || value == 0 || value < 0 != toTheLeft) continue;
            before += value;
            waiting--;
            int cells = Math.Min(Math.Max(1, (int)Math.Round(before / sum * all) - used), Math.Max(all - used - waiting, Math.Min(1, all - used)));
            if (cells <= 0) continue;
            used += cells;
            Row part = Cells(s, cells, theme, ascii);
            string text = _full ? ValueFormat.Percent(value, sum, 0) : _style.Inside ? Number(value) : string.Empty;
            int size = CharacterWidth.Width(text);
            if (size > 0 && cells >= size + 2 && !ascii)
            {
                int first = (cells - size - 2) / 2;
                part = Cells(s, first, theme, ascii).Put(" " + text + " ", RowKit.Filled(ColorOf(theme, s))).Put(Cells(s, cells - size - 2 - first, theme, ascii));
            }

            row.Put(part);
        }

        return row;
    }

    /// <summary>
    /// Cells of a series. On a screen with colors they are solid; without colors every series has its own raster.
    /// </summary>
    private Row Cells(int series, int count, UiTheme theme, bool ascii, bool single = false)
    {
        UiColor color = ColorOf(theme, series);
        char own = _glyph ?? _style.Bar[0];
        if (ascii) return RowKit.Of(RowKit.Repeat(single ? '#' : AsciiTextures[series % AsciiTextures.Length], count), color);
        if (single && own == '█') return RowKit.Of("■", color);
        return own == '█' ? RowKit.Of(RowKit.Repeat(LineGlyphs.Textures[series % LineGlyphs.Textures.Length], count), UiStyle.Plain.Color(color).On(color))
            : RowKit.Of(RowKit.Repeat(own, count), color);
    }
}
