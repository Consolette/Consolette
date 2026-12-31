namespace Consolette;

/// <summary>
/// Points with two numbers, to see whether one has to do with the other. Several series stand on the same axes.
/// <code>
/// ScatterChart.From(requests, r => r.Size, r => r.Time).Unit(" ms").Trend().Print();
/// </code>
/// </summary>
public sealed partial class ScatterChart : PlotChart<ScatterChart>
{
    private readonly List<(string Name, List<(double X, double Y)> Points)> _series = [];
    private ScatterChartStyle _style = ScatterChartStyles.Dots;
    private bool _trend;

    /// <summary>One point for every item of a list.</summary>
    public static ScatterChart From<T>(IEnumerable<T> items, Func<T, double> x, Func<T, double> y) => From(items, x, y, _ => string.Empty);

    /// <summary>One point for every item. Items of the same group have the same color.</summary>
    public static ScatterChart From<T>(IEnumerable<T> items, Func<T, double> x, Func<T, double> y, Func<T, StyledLine> group)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        ArgumentNullException.ThrowIfNull(group);
        var chart = new ScatterChart();
        foreach (T item in items) chart.Add(group(item), (x(item), y(item)));
        return chart;
    }

    /// <summary>Adds points. When the name is already there, they are added to that series.</summary>
    public ScatterChart Add(StyledLine name, params IEnumerable<(double X, double Y)> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        string series = RowKit.OneRow(name.Plain());
        (double X, double Y)[] more = [.. points]; // the program can need some time for them
        lock (Gate)
        {
            int at = _series.FindIndex(s => s.Name == series);
            if (at < 0)
            {
                at = _series.Count;
                _series.Add((series, []));
            }

            foreach ((double x, double y) in more)
                if (double.IsFinite(x) && double.IsFinite(y)) _series[at].Points.Add((ChartAxis.Tame(x), ChartAxis.Tame(y)));
        }

        return Redrawn();
    }

    /// <summary>Draws the straight line that fits the points of every series best.</summary>
    public ScatterChart Trend(bool show = true)
    {
        _trend = show;
        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="ScatterChartStyles"/>.</summary>
    public ScatterChart Style(ScatterChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override bool Grid => _style.Grid;

    private protected override bool RoundPositions => true;

    private protected override IReadOnlyList<string> Names => [.. _series.Select(s => s.Name)];

    private protected override double? LastValue(int series) => _series[series].Points is { Count: > 0 } points ? points.MaxBy(p => p.X).Y : null;

    private protected override (double Low, double High)? Values => Ends(p => p.Y);

    private protected override (ChartPositions Kind, double Low, double High, IReadOnlyList<string> Texts) Positions =>
        Ends(p => p.X) is { } ends ? (ChartPositions.Number, ends.Low, ends.High, []) : (ChartPositions.Number, 0, 1, []);

    private (double Low, double High)? Ends(Func<(double X, double Y), double> part)
    {
        double low = double.MaxValue, high = double.MinValue;
        foreach ((_, List<(double X, double Y)> points) in _series)
        {
            foreach (var point in points)
            {
                low = Math.Min(low, part(point));
                high = Math.Max(high, part(point));
            }
        }

        return low > high ? null : (low, high);
    }

    private protected override string Mark(int series, bool ascii) =>
        ascii ? "ox+*#"[series % 5].ToString() : _style.Shape switch
        {
            ScatterShape.Fine => "⠶⠶",
            ScatterShape.Density => "▓▓",
            ScatterShape.Count => "3",
            _ => _style.Marks[series % _style.Marks.Length].ToString(),
        };

    private protected override void Plot(ChartCanvas canvas, ChartAxis axis, double low, double high, UiTheme theme, bool ascii)
    {
        for (int s = _series.Count - 1; s >= 0; s--)
        {
            List<(double X, double Y)> points = _series[s].Points;
            UiStyle style = ColorOf(s, theme);
            if (_trend) Line(points, _series.Count == 1 ? theme.SeriesColor(1) : style);

            if (_style.Shape == ScatterShape.Fine && !ascii)
            {
                var dots = new DotCanvas(canvas.Width, canvas.Height);
                foreach ((double x, double y) in points)
                    dots.Set((int)Math.Round(Place(x) * (canvas.Width * 2 - 1)), (int)Math.Round(axis.Place(y) * 4 + 1.5));
                for (int y = 0; y < canvas.Height; y++)
                    for (int x = 0; x < canvas.Width; x++)
                        if (dots.Glyph(x, y) is var glyph and not '\0') canvas.Draw(x, y, glyph, style);
                continue;
            }

            if (_style.Shape is ScatterShape.Density or ScatterShape.Count && !ascii)
            {
                Many(points, s);
                continue;
            }

            char mark = Mark(s, ascii)[0];
            foreach ((double x, double y) in points)
            {
                (int column, int row) = Cell(x, y);
                if (_style.Shape == ScatterShape.Stems)
                    for (int below = 1; below < row; below++) canvas.Draw(column, below, ascii ? '|' : '│', style.Dim());
                canvas.Draw(column, row, mark, style);
            }
        }

        double Place(double x) => high > low ? Math.Clamp((x - low) / (high - low), 0, 1) : 0.5;

        (int Column, int Row) Cell(double x, double y) => ((int)Math.Round(Place(x) * (canvas.Width - 1)), (int)Math.Round(axis.Place(y)));

        // How many points share a cell.
        void Many(List<(double X, double Y)> points, int series)
        {
            var counts = new int[canvas.Width * canvas.Height];
            int most = 0;
            foreach ((double x, double y) in points)
            {
                (int column, int row) = Cell(x, y);
                most = Math.Max(most, ++counts[row * canvas.Width + column]);
            }

            UiColor color = ColorOf(series, theme);
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] == 0) continue;
                double part = most < 2 ? 1 : (counts[i] - 1.0) / (most - 1);
                char glyph = _style.Shape == ScatterShape.Count ? counts[i] > 9 ? '+' : (char)('0' + counts[i]) : "░▒▓█"[(int)Math.Round(part * 3)];
                UiStyle style = _series.Count == 1 ? theme.Gradient.At(part) : color;
                canvas.Draw(i % canvas.Width, i / canvas.Width, glyph, _style.Shape == ScatterShape.Count && part > 0.5 ? style.Bold() : style);
            }
        }

        void Line(List<(double X, double Y)> points, UiStyle style)
        {
            if (points.Count < 2) return;
            double middleX = points.Average(p => p.X), middleY = points.Average(p => p.Y);
            double wide = points.Sum(p => (p.X - middleX) * (p.X - middleX));
            if (!(wide > 0) || !double.IsFinite(wide)) return;
            double slope = points.Sum(p => (p.X - middleX) * (p.Y - middleY)) / wide;
            int first = Cell(points.Min(p => p.X), 0).Column, last = Cell(points.Max(p => p.X), 0).Column;
            var dots = new DotCanvas(canvas.Width, canvas.Height);
            for (int x = first * 2; x <= last * 2 + 1; x++)
            {
                double value = middleY + slope * (low + (high - low) * x / (canvas.Width * 2 - 1) - middleX);
                if (value < axis.Low || value > axis.High) continue;
                if (ascii) canvas.Put(x / 2, (int)Math.Round(axis.Place(value)), '-', style);
                else dots.Set(x, (int)Math.Round(axis.Place(value) * 4 + 1.5));
            }

            for (int y = 0; !ascii && y < canvas.Height; y++)
                for (int x = 0; x < canvas.Width; x++)
                    if (dots.Glyph(x, y) is var glyph and not '\0') canvas.Put(x, y, glyph, style);
        }
    }
}
