using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// Lines that show how values change: one or more series on the same axes. The scale gets round numbers, the lines
/// fill the width of the window, and a missing value (<c>null</c> or NaN) leaves a gap.
/// <code>
/// new LineChart().Add("CPU", cpu).Add("Memory", memory).Unit("%").Limit(80, "limit").Print();
/// </code>
/// </summary>
public sealed partial class LineChart : PlotChart<LineChart>
{
    /// <summary>The values of a line from the left to the right.</summary>
    private sealed class Series(string name)
    {
        private readonly List<double> _at = [], _values = [];
        private bool _mixed; // a value came later than one that stands to the right of it

        public string Name => name;

        public List<double> At => Sorted()._at;

        public List<double> Values => Sorted()._values;

        /// <summary>How many values have come, also those that are not kept any more.</summary>
        public long Count { get; private set; }

        public void Put(double at, double value)
        {
            _mixed |= _at.Count > 0 && at < _at[^1];
            _at.Add(at);
            _values.Add(double.IsFinite(value) ? ChartAxis.Tame(value) : double.NaN);
            Count++;
        }

        /// <summary>Forgets the oldest values when there are clearly more than so many. One at a time would move all others for every new value.</summary>
        public void Keep(int most)
        {
            int over = _at.Count - most;
            if (over <= most / 10) return;
            Sorted();
            _at.RemoveRange(0, over);
            _values.RemoveRange(0, over);
        }

        /// <summary>Values can come in any order. They are sorted together when somebody looks at them, and equal places keep their order.</summary>
        private Series Sorted()
        {
            if (!_mixed) return this;
            _mixed = false;
            (double At, double Value)[] all = [.. _at.Zip(_values).OrderBy(one => one.First)];
            for (int i = 0; i < all.Length; i++) (_at[i], _values[i]) = all[i];
            return this;
        }
    }

    private const int Kept = 10_000; // of a line that shows only its last values

    private readonly List<Series> _series = [];
    private readonly List<double> _at = [];
    private ChartPositions _kind;
    private string[] _labels = [];
    private int _last;
    private LineChartStyle _style = LineChartStyles.Smooth;

    /// <summary>One point for every item. <paramref name="x"/> is a time, a date, a number or a text.</summary>
    public static LineChart From<T>(IEnumerable<T> items, Func<T, object?> x, Func<T, double?> y) => From(items, x, (string.Empty, y));

    /// <summary>Several lines from the same items: <c>LineChart.From(items, i => i.Time, ("CPU", i => i.Cpu), ("Memory", i => i.Memory))</c>.</summary>
    public static LineChart From<T>(IEnumerable<T> items, Func<T, object?> x, params (string Name, Func<T, double?> Value)[] series)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(series);
        List<T> all = [.. items];
        var chart = new LineChart();
        object?[] places = [.. all.Select(x)];
        chart._kind = KindOf(places);
        if (chart._kind == ChartPositions.Text) chart._labels = [.. places.Select(place => RowKit.OneRow(RowKit.Text(place)))];
        // All times get the clock of the first one, so an hour stays an hour, also at the end of summer time.
        TimeSpan clock = places.OfType<DateTimeOffset>().Select(time => time.Offset).FirstOrDefault();
        double[] at = [.. places.Select((place, i) => chart._kind == ChartPositions.Text ? i : NumberOf(place, clock))];
        int[] order = [.. Enumerable.Range(0, at.Length).Where(i => double.IsFinite(at[i])).OrderBy(i => at[i])];
        chart._at.AddRange(order.Select(i => at[i]));
        foreach ((string name, Func<T, double?> value) in series)
        {
            ArgumentNullException.ThrowIfNull(value);
            chart.Add(name, order.Select(i => value(all[i])));
        }

        return chart;
    }

    /// <summary>Adds a line. When the name is already there, the values are added to the end of that line.</summary>
    public LineChart Add(StyledLine name, params IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        double[] more = [.. values]; // the program can need some time for them
        lock (Gate)
        {
            Series series = Find(name);
            foreach (double value in more) series.Put(NextPlace(series), value);
            KeepLast(series);
        }

        return Redrawn();
    }

    /// <summary>Adds a line in which some values are missing. A <c>null</c> leaves a gap.</summary>
    public LineChart Add(StyledLine name, params IEnumerable<double?> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return Add(name, values.Select(v => v ?? double.NaN));
    }

    /// <summary>Adds a line of whole numbers or of any other kind of number.</summary>
    public LineChart Add<T>(StyledLine name, IEnumerable<T> values) where T : struct, INumber<T>
    {
        ArgumentNullException.ThrowIfNull(values);
        return Add(name, values.Select(double.CreateSaturating));
    }

    /// <summary>Adds one point at a time, for charts that grow while they are shown.</summary>
    public LineChart Add(StyledLine name, DateTime time, double value)
    {
        lock (Gate)
        {
            _kind = ChartPositions.Time;
            Series series = Find(name);
            series.Put(time.Ticks, value);
            KeepLast(series);
        }

        return Redrawn();
    }

    /// <summary>The texts below the chart, one for every value.</summary>
    [OverloadResolutionPriority(1)]
    public LineChart Labels(params StyledLine[] labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        return Labels(labels.Select(StyledLines.Plain));
    }

    /// <summary>The same with the texts of a list.</summary>
    public LineChart Labels(IEnumerable<string> labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        string[] all = [.. labels.Select(RowKit.OneRow)];
        lock (Gate)
        {
            _labels = all;
            if (all.Length > 0) _kind = ChartPositions.Text;
        }

        return Redrawn();
    }

    /// <summary>
    /// Shows only the last values, the newest one at the right side, so a live chart moves to the left. Older ones are forgotten after some time, so it can
    /// run for months.
    /// </summary>
    public LineChart Last(int points)
    {
        lock (Gate)
        {
            _last = Math.Max(1, points);
            foreach (Series series in _series) KeepLast(series);
        }

        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="LineChartStyles"/>.</summary>
    public LineChart Style(LineChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    // ------------------------------------------------------------------ data

    private Series Find(StyledLine label)
    {
        string name = RowKit.OneRow(label.Plain());
        foreach (Series known in _series)
            if (known.Name == name) return known;
        var series = new Series(name);
        _series.Add(series);
        return series;
    }

    /// <summary>Without <see cref="Last"/> all values are shown, so all of them stay.</summary>
    private void KeepLast(Series series)
    {
        if (_last > 0) series.Keep(Math.Max(_last, Kept));
    }

    /// <summary>The place of the next value: the one of the item, or one step after the last one.</summary>
    private double NextPlace(Series series)
    {
        long index = series.Count;
        List<double> at = series.At;
        if (_at.Count == 0) return index == 0 ? 0 : _kind == ChartPositions.Time ? 2 * at[^1] - at[Math.Max(0, at.Count - 2)] : at[^1] + 1;
        if (index < _at.Count) return _at[(int)index];
        double step = _at.Count > 1 ? (_at[^1] - _at[0]) / (_at.Count - 1) : 1;
        return _at[^1] + step * (index - _at.Count + 1);
    }

    private static ChartPositions KindOf(object?[] places) => places.FirstOrDefault(p => p is not null) switch
    {
        null => ChartPositions.Order,
        DateTime or DateTimeOffset or DateOnly or TimeOnly => ChartPositions.Time,
        TimeSpan => ChartPositions.Duration,
        byte or short or int or long or float or double or decimal or uint or ulong => ChartPositions.Number,
        _ => ChartPositions.Text,
    };

    private static double NumberOf(object? place, TimeSpan clock) => place switch
    {
        null => double.NaN,
        DateTime time => time.Ticks,
        DateTimeOffset time => time.UtcTicks + clock.Ticks,
        DateOnly day => day.ToDateTime(TimeOnly.MinValue).Ticks,
        TimeOnly time => time.Ticks,
        TimeSpan time => time.Ticks,
        IConvertible number => number.ToDouble(CultureInfo.InvariantCulture),
        _ => double.NaN,
    };

    // ------------------------------------------------------------------ picture

    private protected override bool IsAscii => _style.Ascii;

    private protected override bool Grid => _style.Grid;

    private protected override bool Filled => _style.Shape == LineShape.Area;

    private protected override IReadOnlyList<string> Names => [.. _series.Select(s => s.Name)];

    private protected override double? LastValue(int series)
    {
        List<double> values = _series[series].Values;
        int last = values.FindLastIndex(double.IsFinite);
        return last < 0 ? null : values[last];
    }

    /// <summary>The first value of a series that is shown.</summary>
    private int First(Series series) => _last > 0 ? Math.Max(0, series.Values.Count - _last) : 0;

    private protected override (double Low, double High)? Values
    {
        get
        {
            double low = double.MaxValue, high = double.MinValue;
            foreach (Series series in _series)
            {
                for (int i = First(series); i < series.Values.Count; i++)
                {
                    double value = series.Values[i];
                    if (double.IsNaN(value)) continue;
                    low = Math.Min(low, value);
                    high = Math.Max(high, value);
                }
            }

            return low > high ? null : (low, high);
        }
    }

    private protected override (ChartPositions Kind, double Low, double High, IReadOnlyList<string> Texts) Positions
    {
        get
        {
            double low = double.MaxValue, high = double.MinValue;
            foreach (Series series in _series.Where(s => s.At.Count > 0))
            {
                low = Math.Min(low, series.At[First(series)]);
                high = Math.Max(high, series.At[^1]);
            }

            if (_kind is ChartPositions.Order or ChartPositions.Text && _last > 0) low = high - _last + 1; // the newest value is at the right side
            else if (_kind == ChartPositions.Text) high = Math.Max(high, _labels.Length - 1);
            return (_kind, low, high, _labels);
        }
    }

    private protected override string Mark(int series, bool ascii) => _style.Shape switch
    {
        _ when ascii => series == 0 ? "--" : LineGlyphs.AsciiMark(series).ToString(),
        LineShape.Area => "██",
        LineShape.Dots => "•",
        LineShape.Braille => "⠶⠶",
        _ => new string(LineGlyphs.Of(_style, series)[0], 2),
    };

    private protected override void Plot(ChartCanvas canvas, ChartAxis axis, double low, double high, UiTheme theme, bool ascii)
    {
        if (_style.Shape == LineShape.Area && !ascii)
        {
            Areas(canvas, axis, low, high, theme);
            return;
        }

        bool gradient = _style.Gradient && _series.Count == 1;
        (double Value, UiColor Color)? limit = _series.Count == 1 ? OnlyLimit(theme) : null;
        // The first series is drawn last: where two lines meet, it is on top.
        for (int s = _series.Count - 1; s >= 0; s--)
        {
            UiColor color = ColorOf(s, theme);
            int over = limit is { } l ? (int)Math.Round(axis.Place(l.Value)) : int.MaxValue;
            var styles = new UiStyle[axis.Rows + 1];
            for (int y = 0; y < styles.Length; y++)
                styles[y] = y > over ? limit!.Value.Color : gradient ? theme.Gradient.At((double)y / axis.Rows) : color;

            switch (_style.Shape)
            {
                case LineShape.Braille when !ascii:
                    Fine(canvas, Sample(_series[s], canvas.Width * 2, axis, low, high, out _), styles);
                    break;
                case LineShape.Dots when !ascii:
                    Points(canvas, Sample(_series[s], canvas.Width, axis, low, high, out bool[] real), real, styles);
                    break;
                default:
                    double[] line = Sample(_series[s], canvas.Width, axis, low, high, out _);
                    if (_style.Shadow && s == 0) Shadows(canvas, line, ascii ? ':' : '░', styles);
                    if (ascii && s > 0) Marks(canvas, line, LineGlyphs.AsciiMark(s), styles);
                    else Line(canvas, line, ascii ? LineGlyphs.Ascii : LineGlyphs.Of(_style, s), styles);
                    break;
            }
        }
    }

    /// <summary>
    /// One height for every column, in rows of the axis; NaN is a gap. When several values share a column, the one
    /// that changes the shape of the line most is taken, so no peak gets lost. Columns between two values lie on the
    /// straight line between them.
    /// </summary>
    private double[] Sample(Series series, int columns, ChartAxis axis, double low, double high, out bool[] real)
    {
        var heights = new double[columns];
        Array.Fill(heights, double.NaN);
        real = new bool[columns];
        List<double> at = series.At, values = series.Values;
        int before = -1;
        bool gap = false;
        for (int i = First(series); i < values.Count;)
        {
            int column = Column(at[i]), end = i + 1;
            while (end < values.Count && Column(at[end]) == column) end++;
            int best = Pick(i, end);
            if (best < 0)
            {
                gap = true;
                i = end;
                continue;
            }

            heights[column] = axis.Place(values[best]);
            real[column] = true;
            // A missing value at the edge of a column is a gap too, when there is room to show it.
            gap |= double.IsNaN(values[i]);
            for (int x = before + 1; before >= 0 && !gap && x < column; x++)
                heights[x] = _style.Steps ? heights[before] : heights[before] + (heights[column] - heights[before]) * (x - before) / (column - before);
            before = column;
            gap = double.IsNaN(values[end - 1]);
            i = end;
        }

        return heights;

        int Column(double place) => high > low ? Math.Clamp((int)Math.Round((place - low) / (high - low) * (columns - 1)), 0, columns - 1) : (columns - 1) / 2;

        int Pick(int from, int to)
        {
            if (to == from + 1) return double.IsNaN(values[from]) ? -1 : from;
            // The neighbors: the height before and the average of what comes after.
            double left = before >= 0 ? heights[before] : double.NaN, sum = 0;
            int count = 0;
            for (int i = to; i < Math.Min(values.Count, to + (to - from)); i++)
            {
                if (double.IsNaN(values[i])) continue;
                sum += axis.Place(values[i]);
                count++;
            }

            double right = count > 0 ? sum / count : left;
            if (double.IsNaN(left)) left = right;
            double middle = double.IsNaN(left) ? 0 : (left + right) / 2, most = -1;
            int best = -1;
            for (int i = from; i < to; i++)
            {
                if (double.IsNaN(values[i])) continue;
                double away = Math.Abs(axis.Place(values[i]) - middle);
                if (away > most) (most, best) = (away, i);
            }

            return best;
        }
    }

    /// <summary>A line of box characters: straight parts, corners and walls.</summary>
    private static void Line(ChartCanvas canvas, double[] heights, string glyphs, UiStyle[] styles)
    {
        int before = -1;
        for (int x = 0; x < heights.Length; x++)
        {
            if (double.IsNaN(heights[x]))
            {
                before = -1;
                continue;
            }

            int here = (int)Math.Round(heights[x]);
            if (before < 0 || before == here)
            {
                bool alone = before < 0 && (x + 1 == heights.Length || double.IsNaN(heights[x + 1]));
                canvas.Draw(x, here, alone ? glyphs[6] : glyphs[0], styles[here]);
            }
            else
            {
                bool up = here > before;
                canvas.Draw(x, before, up ? glyphs[5] : glyphs[3], styles[before]);
                canvas.Draw(x, here, up ? glyphs[2] : glyphs[4], styles[here]);
                for (int y = Math.Min(before, here) + 1; y < Math.Max(before, here); y++) canvas.Draw(x, y, glyphs[1], styles[y]);
            }

            before = here;
        }
    }

    /// <summary>A raster from the axis up to the line.</summary>
    private static void Shadows(ChartCanvas canvas, double[] heights, char glyph, UiStyle[] styles)
    {
        for (int x = 0; x < heights.Length; x++)
        {
            int top = double.IsNaN(heights[x]) ? 0 : (int)Math.Round(heights[x]);
            for (int y = 1; y < top; y++) canvas.Put(x, y, glyph, styles[y].Dim());
        }
    }

    /// <summary>One mark in every column, and more where the line is steep.</summary>
    private static void Marks(ChartCanvas canvas, double[] heights, char mark, UiStyle[] styles)
    {
        int before = -1;
        for (int x = 0; x < heights.Length; x++)
        {
            int here = double.IsNaN(heights[x]) ? -1 : (int)Math.Round(heights[x]);
            if (here >= 0)
            {
                canvas.Draw(x, here, mark, styles[here]);
                for (int y = before < 0 ? here : Math.Min(before, here) + 1; y < Math.Max(before, here); y++) canvas.Draw(x, y, mark, styles[y]);
            }

            before = here;
        }
    }

    /// <summary>The values as dots, and small ones on the way from one to the next.</summary>
    private static void Points(ChartCanvas canvas, double[] heights, bool[] real, UiStyle[] styles)
    {
        for (int x = 0; x < heights.Length; x++)
        {
            if (double.IsNaN(heights[x])) continue;
            int y = (int)Math.Round(heights[x]);
            canvas.Draw(x, y, real[x] ? '•' : '·', styles[y]);
        }
    }

    /// <summary>A fine line of braille dots.</summary>
    private static void Fine(ChartCanvas canvas, double[] heights, UiStyle[] styles)
    {
        var dots = new DotCanvas(canvas.Width, canvas.Height);
        for (int x = 0; x < heights.Length; x++)
        {
            if (double.IsNaN(heights[x])) continue;
            double y = heights[x] * 4 + 1.5;
            if (x > 0 && !double.IsNaN(heights[x - 1])) dots.Line(x - 1, heights[x - 1] * 4 + 1.5, x, y);
            else dots.Set(x, (int)Math.Round(y));
        }

        for (int y = 0; y < canvas.Height; y++)
            for (int x = 0; x < canvas.Width; x++)
                if (dots.Glyph(x, y) is var glyph and not '\0') canvas.Draw(x, y, glyph, styles[y]);
    }

    /// <summary>Filled areas. A lower one stands in front of a higher one.</summary>
    private void Areas(ChartCanvas canvas, ChartAxis axis, double low, double high, UiTheme theme)
    {
        double[][] heights = [.. _series.Select(s => Sample(s, canvas.Width, axis, low, high, out _))];
        var order = new int[heights.Length];
        for (int x = 0; x < canvas.Width; x++)
        {
            for (int s = 0; s < order.Length; s++) order[s] = s;
            int column = x;
            Array.Sort(order, (a, b) => heights[a][column].CompareTo(heights[b][column])); // NaN comes first
            for (int y = 1; y <= axis.Rows; y++)
            {
                // The lowest area that reaches into this cell, and the one that is seen above its edge.
                int front = -1, behind = -1;
                foreach (int s in order)
                {
                    double part = heights[s][x] - (y - 0.5);
                    if (!(part > 0.0625 || (y == 1 && heights[s][x] > 0))) continue;
                    if (front < 0) front = s;
                    else if (behind < 0 && part >= 0.5) behind = s;
                }

                if (front < 0) break;
                double fill = heights[front][x] - (y - 0.5);
                UiColor color = Shade(front, y);
                if (fill >= 0.9375) canvas.Draw(x, y, LineGlyphs.Textures[front % LineGlyphs.Textures.Length], UiStyle.Plain.Color(color).On(color));
                else
                {
                    UiStyle style = color;
                    if (behind >= 0) style = style.On(Shade(behind, y));
                    canvas.Draw(x, y, "▁▂▃▄▅▆▇"[Math.Clamp((int)Math.Round(fill * 8) - 1, 0, 6)], style);
                }
            }
        }

        // One area flows through the gradient of the theme. Several ones keep their color and get darker to the bottom.
        UiColor Shade(int series, int y)
        {
            double place = axis.Rows < 2 ? 1 : (y - 1.0) / (axis.Rows - 1);
            UiColor color = ColorOf(series, theme);
            return _series.Count == 1 && _style.Gradient ? theme.Gradient.At(place)
                : theme.Background.Kind == ColorKind.None ? color : theme.Background.Mix(color, 0.45 + 0.55 * place);
        }
    }
}
