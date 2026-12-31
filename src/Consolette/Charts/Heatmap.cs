using System.Globalization;
using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// A grid in which the color of a cell says how large its value is. The value stands in the cell when there is room.
/// <code>
/// Heatmap.From(visits, v => v.Day, v => v.Hour, v => v.Count).Print();
/// Heatmap.Year(2026, date => commits.Count(c => c.Date == date)).Print();
/// </code>
/// </summary>
public sealed partial class Heatmap : UiBlock<Heatmap>
{
    private readonly double[,] _values;
    private readonly DateOnly? _firstDay;
    private readonly DateOnly _lastDay;
    private string[] _rows = [], _columns = [];
    private HeatmapStyle? _style;
    private DayOfWeek _weekStart = DayOfWeek.Monday;
    private Gradient? _colors;
    private double? _min, _max;
    private string? _format;
    private string _unit = string.Empty;
    private bool _legend = true;

    private Heatmap(double[,] values, DateOnly? firstDay = null, DateOnly lastDay = default)
    {
        _values = values;
        _firstDay = firstDay;
        _lastDay = lastDay;
    }

    /// <summary>A grid from numbers: the first index is the row, the second one the column. NaN is an empty cell.</summary>
    public static Heatmap From(double[,] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return new Heatmap((double[,])values.Clone());
    }

    /// <summary>
    /// A grid from any list. Say which property is the row, which one the column and which one the value. Items of the
    /// same cell are added up. Numbers, dates and days of the week get their natural order, texts keep the order of the list.
    /// </summary>
    public static Heatmap From<T>(IEnumerable<T> items, Func<T, object?> row, Func<T, object?> column, Func<T, double?> value)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(value);
        List<T> all = [.. items];
        (Dictionary<object, int> rows, string[] rowNames) = Keys(all.Select(row));
        (Dictionary<object, int> columns, string[] columnNames) = Keys(all.Select(column));
        var values = new double[rowNames.Length, columnNames.Length];
        for (int y = 0; y < rowNames.Length; y++)
            for (int x = 0; x < columnNames.Length; x++) values[y, x] = double.NaN;
        foreach (T item in all)
        {
            if (value(item) is not { } number || !double.IsFinite(number)) continue;
            ref double cell = ref values[rows[row(item) ?? string.Empty], columns[column(item) ?? string.Empty]];
            cell = double.IsNaN(cell) ? number : cell + number;
        }

        return new Heatmap(values) { _rows = [.. rowNames.Select(RowKit.OneRow)], _columns = [.. columnNames.Select(RowKit.OneRow)] };
    }

    /// <summary>One small square for every day of a year, one column for every week. <c>null</c> is a day without a value.</summary>
    public static Heatmap Year(int year, Func<DateOnly, double?> value) => Days(new DateOnly(year, 1, 1), new DateOnly(year, 12, 31), value);

    /// <summary>One small square for every day, for example of the last twelve months.</summary>
    public static Heatmap Days(DateOnly from, DateOnly to, Func<DateOnly, double?> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (to < from) (from, to) = (to, from);
        var values = new double[1, to.DayNumber - from.DayNumber + 1];
        for (int i = 0; i < values.Length; i++) values[0, i] = value(from.AddDays(i)) ?? double.NaN;
        return new Heatmap(values, from, to);
    }

    /// <summary>The names of the rows, from the top.</summary>
    [OverloadResolutionPriority(1)]
    public Heatmap Rows(params StyledLine[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return Rows(names.Select(StyledLines.Plain));
    }

    /// <summary>The same with the texts of a list.</summary>
    public Heatmap Rows(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        _rows = [.. names.Select(RowKit.OneRow)];
        return Redrawn();
    }

    /// <summary>The names of the columns, from the left.</summary>
    [OverloadResolutionPriority(1)]
    public Heatmap Columns(params StyledLine[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return Columns(names.Select(StyledLines.Plain));
    }

    /// <summary>The same with the texts of a list.</summary>
    public Heatmap Columns(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        _columns = [.. names.Select(RowKit.OneRow)];
        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="HeatmapStyles"/>.</summary>
    public Heatmap Style(HeatmapStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>Own colors from the lowest to the highest value: <c>.Colors("#1b2838", "#ff9e3d")</c>.</summary>
    public Heatmap Colors(params UiColor[] colors)
    {
        _colors = colors is { Length: > 0 } ? new Gradient(colors) : null;
        return Redrawn();
    }

    /// <summary>The value of the lowest color. Without it the data decides.</summary>
    public Heatmap Min(double value)
    {
        _min = double.IsFinite(value) ? value : null;
        return Redrawn();
    }

    /// <summary>The value of the highest color. Without it the data decides.</summary>
    public Heatmap Max(double value)
    {
        _max = double.IsFinite(value) ? value : null;
        return Redrawn();
    }

    /// <summary>Writes the numbers with a .NET format such as "0.00" or "N0".</summary>
    public Heatmap Format(string format)
    {
        _format = format;
        return Redrawn();
    }

    /// <summary>Writes a unit behind the numbers of the legend: "%", " ms".</summary>
    public Heatmap Unit(StyledLine unit)
    {
        _unit = unit.Plain();
        return Redrawn();
    }

    /// <summary>Shows or hides the row that explains the colors.</summary>
    public Heatmap Legend(bool show)
    {
        _legend = show;
        return Redrawn();
    }

    /// <summary>The first day of a week in <see cref="Year"/> and <see cref="Days"/>. The default is Monday.</summary>
    public Heatmap StartsOn(DayOfWeek day)
    {
        _weekStart = day;
        return Redrawn();
    }

    // ------------------------------------------------------------------ data

    /// <summary>The different keys in their order, with a text for each.</summary>
    private static (Dictionary<object, int> Places, string[] Names) Keys(IEnumerable<object?> all)
    {
        var keys = new List<object>();
        var known = new HashSet<object>();
        foreach (object? key in all)
            if (known.Add(key ?? string.Empty)) keys.Add(key ?? string.Empty);

        if (keys.Count > 1 && keys.All(k => k is int or long or short or byte or float or double or decimal or DateTime or DateOnly or TimeOnly or TimeSpan or Enum) && keys.All(k => k.GetType() == keys[0].GetType()))
        {
            keys = [.. keys.OrderBy(k => k is DayOfWeek day ? ((int)day + 6) % 7 : k, Comparer<object>.Default)];
            // The hours 0 to 23 stay complete, also when nothing happened at one of them.
            if (keys[0] is int first && keys[^1] is int last && (long)last - first < Math.Min(100, keys.Count * 3L))
                keys = [.. Enumerable.Range(first, last - first + 1).Cast<object>()];
        }

        bool years = keys.OfType<DateOnly>().Select(d => d.Year).Concat(keys.OfType<DateTime>().Select(d => d.Year)).Distinct().Count() > 1;
        var places = new Dictionary<object, int>();
        foreach (object key in keys) places[key] = places.Count;
        return (places, [.. keys.Select(k => k switch
        {
            DayOfWeek day => DateWords.Short(day),
            DateOnly day when !years => DateWords.Text(day.ToDateTime(default), "MMM d"),
            DateTime { TimeOfDay.Ticks: 0 } day when !years => DateWords.Text(day, "MMM d"),
            TimeOnly time => time.ToString("HH:mm", UI.Culture),
            _ => RowKit.Text(k),
        })]);
    }

    /// <summary>The scale of the colors. Values around zero get two colors, one for each side.</summary>
    private readonly record struct Scale(double Low, double High, bool BothSides)
    {
        // When all values are the same, they are all the largest one. But nothing at all stays quiet.
        public double Place(double value) => High > Low ? Math.Clamp((value / 2 - Low / 2) / (High / 2 - Low / 2), 0, 1) : High == 0 ? 0 : 1;

        /// <summary>How far a value is from the quiet end: from 0 to 1.</summary>
        public double Strength(double value) => BothSides ? Math.Abs(Place(value) - 0.5) * 2 : Place(value);
    }

    // ------------------------------------------------------------------ picture

    private HeatmapStyle Look => _style ?? (_firstDay is null ? HeatmapStyles.Blocks : HeatmapStyles.Squares);

    private protected override bool IsAscii => Look.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        double low = double.MaxValue, high = double.MinValue;
        foreach (double value in _values)
        {
            if (!double.IsFinite(value)) continue;
            low = Math.Min(low, value);
            high = Math.Max(high, value);
        }

        if (low > high) return RowKit.NoData(theme);
        HeatmapStyle look = Look;
        if (theme.Glyphs == ThemeGlyphs.Ascii && !look.Ascii) look = look with { Ascii = true };
        bool bothSides = low < 0 && high > 0 && _min is null && _max is null && !look.Traffic && !look.Gradient && _colors is null;
        double far = Math.Max(Math.Abs(low), Math.Abs(high));
        Scale scale = bothSides ? new Scale(-far, far, true) : new Scale(_min ?? (low >= 0 && low <= high * 0.5 ? 0 : low), _max ?? high, false);
        return _firstDay is { } first ? Calendar(first, width, look, scale, theme) : Grid(width, look, scale, theme);
    }

    private List<Row> Grid(int width, HeatmapStyle look, Scale scale, UiTheme theme)
    {
        int rowCount = _values.GetLength(0), columnCount = _values.GetLength(1);
        int label = _rows.Take(rowCount).Select(CharacterWidth.Width).DefaultIfEmpty(0).Max();
        label = Math.Min(label, Math.Max(3, width / 4));
        int margin = label > 0 && width >= label + 1 + Math.Min(columnCount, 6) ? label + 1 : 0;
        int room = width - margin;

        // More columns than room: neighbors share a cell and show their average.
        int together = (columnCount + room - 1) / room;
        int cells = (columnCount + together - 1) / together;
        var values = new double[rowCount, cells];
        for (int y = 0; y < rowCount; y++)
        {
            for (int x = 0; x < cells; x++)
            {
                double sum = 0;
                int count = 0;
                for (int i = x * together; i < Math.Min(columnCount, (x + 1) * together); i++)
                {
                    if (!double.IsFinite(_values[y, i])) continue;
                    sum += _values[y, i];
                    count++;
                }

                values[y, x] = count > 0 ? sum / count : double.NaN;
            }
        }

        int decimals = _format is null ? ChartNumbers.Decimals(values.Cast<double>()) : 0;
        int number = 0;
        foreach (double value in values)
            if (double.IsFinite(value)) number = Math.Max(number, CharacterWidth.Width(ChartNumbers.Text(value, _format, decimals)));

        // A cell without a number is about as wide as it is high.
        bool numbers = look.ShowValues && room / cells >= number + 1;
        int name = _columns.Take(columnCount).Select(CharacterWidth.Width).DefaultIfEmpty(0).Max();
        int cell = Math.Min(room / cells, numbers ? Math.Max(number + 2, Math.Min(name + 1, 12)) : 2);
        if (!numbers && look.OnlyNumbers) look = look with { Glyphs = "░▒▓█" };

        var rows = new List<Row>();
        if (_columns.Length > 0)
        {
            // A name ends above the last digit of the numbers, or stands in the middle of the cell when it is longer.
            var names = new List<(int, string)>();
            for (int x = 0; x < cells && x * together < _columns.Length; x++)
            {
                int size = CharacterWidth.Width(_columns[x * together]), end = (cell - number + 1) / 2 + number - 1;
                names.Add((x * cell + (numbers && size <= number ? end - size / 2 : (cell - 1) / 2), _columns[x * together]));
            }

            var placed = ChartLabels.Texts(names, cells * cell, margin, 1);
            if (placed.Count > 0) rows.Add(ChartLabels.Row(placed, margin, theme.MutedStyle));
        }

        for (int y = 0; y < rowCount; y++)
        {
            Row row = margin > 0 ? RowKit.Of(y < _rows.Length ? RowKit.Shorten(_rows[y], label) : string.Empty, theme.TextStyle).Pad(margin) : [];
            for (int x = 0; x < cells; x++)
            {
                double value = values[y, x];
                string text = numbers && double.IsFinite(value) ? ChartNumbers.Text(value, _format, decimals) : string.Empty;
                Put(row, value, text.Length > 0 ? text.PadLeft(number) : text, cell, look, scale, theme);
            }

            rows.Add(row);
        }

        if (_legend) rows.Add(Explain(margin, width, look, scale, theme));
        return rows;
    }

    /// <summary>One cell: a filled block, a sign or a number.</summary>
    private void Put(Row row, double value, string text, int cell, HeatmapStyle look, Scale scale, UiTheme theme)
    {
        if (!double.IsFinite(value))
        {
            row.Put(Middle(look.Ascii || look.Glyphs[0] == '·' ? " " : "·", cell), theme.BorderStyle.Dim());
            return;
        }

        UiColor color = Heat(value, look, scale, theme);
        double strength = scale.Strength(value);
        if (text.Length > 0)
        {
            row.Put(Middle(text, cell), look.Filled && !look.Ascii ? RowKit.Filled(color) : strength > 0.75 ? UiStyle.Plain.Color(color).Bold() : color);
            return;
        }

        string glyphs = look.Ascii ? HeatmapStyle.AsciiLevels : look.Glyphs;
        char glyph = glyphs[(int)Math.Round(strength * (glyphs.Length - 1))];
        // A filled cell has one color for the sign and for the ground. The sign is only seen where there are no colors.
        if (look.Filled && !look.Ascii) row.Put(RowKit.Repeat(glyph, cell), UiStyle.Plain.Color(color).On(color));
        else if (look.Gap) row.Put(glyph + RowKit.Space(cell - 1), color);
        else row.Put(RowKit.Repeat(glyph, cell), color);
    }

    private static string Middle(string text, int width)
    {
        int free = Math.Max(0, width - text.Length);
        return RowKit.Space((free + 1) / 2) + text + RowKit.Space(free / 2);
    }

    private UiColor Heat(double value, HeatmapStyle look, Scale scale, UiTheme theme)
    {
        double place = scale.Place(value);
        if (_colors is not null) return _colors.At(place);
        if (look.Traffic) return place < 0.5 ? theme.Success.Mix(theme.Warning, place * 2) : theme.Warning.Mix(theme.Error, place * 2 - 1);
        if (look.Gradient) return theme.Gradient.At(place);
        if (look.OneColor) return theme.Accent;
        UiColor strong = scale.BothSides && place < 0.5 ? theme.Secondary : theme.Accent;
        double least = look.Filled ? 0.12 : 0.3; // a small sign needs more color than a filled cell
        return theme.Surface.Mix(strong, least + (1 - least) * scale.Strength(value));
    }

    /// <summary>The row that explains the colors: "0 ░▒▓█ 48".</summary>
    private Row Explain(int margin, int width, HeatmapStyle look, Scale scale, UiTheme theme)
    {
        // Three digits are enough here.
        double largest = Math.Max(Math.Abs(scale.Low), Math.Abs(scale.High));
        int decimals = largest > 0 ? (int)Math.Clamp(2 - Math.Floor(Math.Log10(largest)), 0, 15) : 0;
        string[] ends = ChartAxis.Texts([Math.Round(scale.Low, decimals), Math.Round(scale.High, decimals)], _format, _unit);
        int steps = look.Ascii ? HeatmapStyle.AsciiLevels.Length : look.Filled ? 10 : look.OneColor ? look.Glyphs.Length : 5;
        if (margin + ends[0].Length + ends[1].Length + steps + 2 > width) margin = 0;
        Row row = RowKit.Of(RowKit.Space(margin) + ends[0] + " ", theme.MutedStyle);
        for (int i = 0; i < steps; i++) Put(row, scale.Low + (scale.High - scale.Low) * ((double)i / (steps - 1)), string.Empty, 1, look, scale, theme);
        return row.Put(" " + ends[1], theme.MutedStyle);
    }

    // ------------------------------------------------------------------ calendar

    private int Weekday(DateOnly day) => ((int)day.DayOfWeek - (int)_weekStart + 7) % 7;

    private List<Row> Calendar(DateOnly first, int width, HeatmapStyle look, Scale scale, UiTheme theme)
    {
        const int Names = 4;
        int margin = width >= Names + 5 ? Names : 0;
        int months = (_lastDay.Year - first.Year) * 12 + _lastDay.Month - first.Month + 1;
        int WeeksOf(DateOnly from, DateOnly to) => (to.DayNumber - (from.DayNumber - Weekday(from))) / 7 + 1;

        // As many months beside each other as fit. The rest stands below.
        int beside = months;
        List<(DateOnly From, DateOnly To)> parts;
        while (true)
        {
            parts = [];
            var start = new DateOnly(first.Year, first.Month, 1);
            for (int m = 0; m < months; m += beside)
            {
                // The calendar ends with the year 9999, so there may be no month behind the last one.
                DateOnly from = start.AddMonths(m), to = m + beside >= months ? _lastDay : from.AddMonths(beside).AddDays(-1);
                parts.Add((from < first ? first : from, to));
            }

            if (beside == 1 || parts.Max(p => WeeksOf(p.From, p.To)) <= width - margin) break;
            beside = beside > 6 ? 6 : beside > 4 ? 4 : beside - 1;
        }

        int cell = parts.Max(p => WeeksOf(p.From, p.To)) * 2 <= width - margin ? 2 : 1;
        var rows = new List<Row>();
        foreach ((DateOnly from, DateOnly to) in parts)
        {
            int monday = from.DayNumber - Weekday(from), weeks = WeeksOf(from, to);
            var names = new List<(int Column, int Start, string Text)>();
            int free = 0;
            int count = (to.Year - from.Year) * 12 + to.Month - from.Month + 1;
            for (int m = 0; m < count; m++)
            {
                DateOnly month = m == 0 ? from : new DateOnly(from.Year, from.Month, 1).AddMonths(m);
                int start = (month.DayNumber - monday) / 7 * cell;
                if (start < free && names.Count == 1 && from.Day > 1) names.Clear(); // a few days of a month at the start
                else if (start < free) continue;
                string name = DateWords.Text(month.ToDateTime(default), "MMM");
                if (start + name.Length > weeks * cell) continue;
                names.Add((start, start, name));
                free = start + name.Length + 1;
            }

            if (names.Count > 0) rows.Add(ChartLabels.Row(names, margin, theme.MutedStyle));
            for (int day = 0; day < 7; day++)
            {
                string name = day % 2 == 0 && day < 6 ? DateWords.Short((DayOfWeek)(((int)_weekStart + day) % 7)) : string.Empty;
                Row row = margin > 0 ? RowKit.Of(name, theme.MutedStyle).Pad(margin) : [];
                for (int week = 0; week < weeks; week++)
                {
                    int number = monday + week * 7 + day;
                    if (number < from.DayNumber || number > to.DayNumber) row.Put(RowKit.Space(cell), default);
                    else if (look.Filled) Put(row, _values[0, number - first.DayNumber], string.Empty, cell, look, scale, theme);
                    else
                    {
                        Put(row, _values[0, number - first.DayNumber], string.Empty, 1, look, scale, theme);
                        if (cell > 1) row.Put(" ", default);
                    }
                }

                rows.Add(row);
            }
        }

        if (_legend) rows.Add(Explain(margin, width, look, scale, theme));
        return rows;
    }
}
