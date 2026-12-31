namespace Consolette;

/// <summary>
/// How often values come: raw numbers go in, the chart finds round steps by itself and counts.
/// <code>
/// Histogram.From(requests, r => r.Time).Unit(" ms").Mark(200, "limit", Tone.Error).Print();
/// </code>
/// </summary>
public sealed partial class Histogram : UiBlock<Histogram>
{
    private const string Eighths = "▁▂▃▄▅▆▇█";
    private const int MostRows = 200;

    private readonly double[] _values;
    private readonly List<(double Value, string Label, Tone Tone)> _marks = [];
    private HistogramStyle _style = HistogramStyles.Solid;
    private int _height, _steps; // a height of 0: 8 rows, or what the area has
    private double _step;
    private string _unit = string.Empty;
    private bool _summary;

    /// <summary>Counts these numbers. What is not a number is left out.</summary>
    public Histogram(params double[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        _values = Array.FindAll(values, double.IsFinite);
        for (int i = 0; i < _values.Length; i++) _values[i] = ChartAxis.Tame(_values[i]);
        Array.Sort(_values);
    }

    /// <summary>Counts one number for every item of a list.</summary>
    public static Histogram From<T>(IEnumerable<T> items, Func<T, double> value)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(value);
        return new Histogram([.. items.Select(value)]);
    }

    /// <summary>About how many steps the values are put into. Without it the number of values decides.</summary>
    public Histogram Steps(int count)
    {
        (_steps, _step) = (Math.Clamp(count, 1, 500), 0);
        return Redrawn();
    }

    /// <summary>How big one step is, for example 10 for 0 to 10, 10 to 20 and so on.</summary>
    public Histogram Step(double size)
    {
        _step = double.IsFinite(size) && size > 0 ? size : 0;
        return Redrawn();
    }

    /// <summary>Sets how many rows the chart is high, without the axis. The default is 8, and in an area of a fixed size as many as it has.</summary>
    public Histogram Height(int rows)
    {
        _height = Math.Clamp(rows, 1, MostRows);
        return Redrawn();
    }

    /// <summary>Writes a unit behind the values: " ms", " MB".</summary>
    public Histogram Unit(StyledLine unit)
    {
        _unit = unit.Plain();
        return Redrawn();
    }

    /// <summary>Marks a value with an upright line, for example the most that is allowed.</summary>
    public Histogram Mark(double value, StyledLine? label = null, Tone tone = Tone.Warning)
    {
        if (!double.IsFinite(value)) return this;
        lock (Gate) _marks.Add((ChartAxis.Tame(value), label.Plain(), tone));
        return Redrawn();
    }

    /// <summary>Marks the value in the middle: one half of all values is smaller, the other half is bigger.</summary>
    public Histogram MarkMiddle(StyledLine? label = null, Tone tone = Tone.Warning) => _values.Length == 0 ? this : Mark(Tidy(Part(0.5)), label ?? Said("middle"), tone);

    /// <summary>Writes a line below the chart: how many values, the middle, and where 95 of 100 values end.</summary>
    public Histogram Summary(bool show = true)
    {
        _summary = show;
        return Redrawn();
    }

    /// <summary>Applies a preset from <see cref="HistogramStyles"/>.</summary>
    public Histogram Style(HistogramStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    private protected override Lock Gate { get; } = new();

    private protected override bool IsAscii => _style.Ascii;

    /// <summary>The value that this part of all values does not go over, from 0 to 1.</summary>
    private double Part(double part)
    {
        double at = part * (_values.Length - 1);
        int low = (int)at;
        return low + 1 < _values.Length ? _values[low] + (_values[low + 1] - _values[low]) * (at - low) : _values[low];
    }

    private string Number(double value) => RowKit.Number(value) + _unit;

    internal override bool CanGrow => _height == 0 && !Areas.HeightIsOfNeighbours && _style.Shape is not (HistogramShape.Lying or HistogramShape.Strip);

    private protected override List<Row> Layout(int width, UiTheme theme) => Picture(width, _height > 0 ? _height : 8, theme);

    /// <summary>The columns of an area get the rows that the axis and the words leave.</summary>
    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        if (!CanGrow || _values.Length == 0) return Layout(width, theme);
        int rows = Math.Clamp(height - 2 - (_marks.Count > 0 ? 1 : 0) - (_summary ? 1 : 0), 1, MostRows);
        List<Row> picture = Picture(width, rows, theme);
        int better = Math.Clamp(rows + height - picture.Count, 1, MostRows);
        return better == rows ? picture : Picture(width, better, theme);
    }

    private List<Row> Picture(int width, int height, UiTheme theme)
    {
        if (_values.Length == 0) return RowKit.NoData(theme);
        bool ascii = _style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii;
        List<Row> rows = _style.Shape == HistogramShape.Lying ? Lying(width, theme, ascii) : Standing(width, height, theme, ascii);
        if (_summary) rows.AddRange(TextLayout.Wrap(RowKit.Of(Words(), theme.MutedStyle), width));
        return rows;
    }

    private string Words() => _values.Length == 1 ? Said($"1 value: {Number(_values[0])}")
        : Said($"{RowKit.Number(_values.Length)} values, middle {Number(Tidy(Part(0.5)))}, 95 of 100 up to {Number(Tidy(Part(0.95)))}");

    /// <summary>Three digits are enough for a sentence.</summary>
    private static double Tidy(double value)
    {
        if (value == 0 || Math.Abs(value) >= 1000) return Math.Round(value);
        double power = Math.Pow(10, 2 - Math.Floor(Math.Log10(Math.Abs(value))));
        return double.IsFinite(power) ? Math.Round(value * power) / power : value;
    }

    // ------------------------------------------------------------------ counting

    /// <summary>The values in steps of the same size. Every step begins with a round number.</summary>
    private HistogramSteps Count(int most)
    {
        double low = _values[0], high = _values[^1];
        foreach ((double value, _, _) in _marks) (low, high) = (Math.Min(low, value), Math.Max(high, value));
        bool whole = Array.TrueForAll(_values, value => value % 1 == 0);
        double wanted = Math.Min(most, _steps > 0 ? _steps : Wanted(high - low));
        double size = _step > 0 ? _step : high > low ? Round((high - low) / wanted) : whole ? 1 : ChartAxis.RoundUp(Math.Abs(low) / 10);
        while (_step == 0 && whole && size % 1 != 0) size = size < 1 ? 1 : ChartAxis.RoundUp(size * 1.01);
        size = Math.Max(size, Math.Max(Math.Abs(low), Math.Abs(high)) * 1e-12); // finer than the numbers themselves
        // The last value belongs to a step too, so there can be one more than wanted.
        while (StepOf(high, size) - StepOf(low, size) + 1 > Math.Max(1, most)) size = ChartAxis.RoundUp(Math.Max(size * 1.01, (high - low) / Math.Max(1, most)));

        double first = StepOf(low, size), last = StepOf(high, size);
        // The highest value on an edge stays in the step before it, when that one is not empty.
        if (last > first && IsEdge(high / size) && _values.Length > 1 && !(whole && size == 1)) last--;
        var counts = new int[(int)(last - first) + 1];
        foreach (double value in _values) counts[Math.Clamp((int)(StepOf(value, size) - first), 0, counts.Length - 1)]++;
        return new HistogramSteps(first, size, counts, whole && size == 1);
    }

    /// <summary>The number of the step that a value belongs to. 0.6 / 0.2 is 2.9999999999999996, and still 0.6 is the start of a step.</summary>
    private static double StepOf(double value, double size)
    {
        double steps = value / size;
        return IsEdge(steps) ? Math.Round(steps) : Math.Floor(steps);
    }

    private static bool IsEdge(double steps) => Math.Abs(steps - Math.Round(steps)) < 1e-9 + Math.Abs(steps) * 1e-14;

    /// <summary>The round number that is nearest. Steps that the user asked for are never more than wanted.</summary>
    private double Round(double size)
    {
        double above = ChartAxis.RoundUp(size), below = ChartAxis.RoundUp(size / 2);
        return _steps > 0 || above / size <= size / below ? above : below;
    }

    /// <summary>
    /// Many values want small steps, and a few values far away do not make the steps bigger: the half in the middle decides.
    /// </summary>
    private double Wanted(double range)
    {
        double root = Math.Cbrt(_values.Length), half = Part(0.75) - Part(0.25);
        return Math.Clamp(half > 0 ? range * root / (2 * half) : 2 * root, _values.Length < 20 ? 5 : 8, 40);
    }

    // ------------------------------------------------------------------ standing

    private List<Row> Standing(int width, int height, UiTheme theme, bool ascii)
    {
        HistogramSteps steps = Count(Math.Max(1, width - 1));
        int most = steps.Counts.Max();
        bool scaled = _style.Shape is not (HistogramShape.Strip or HistogramShape.Mirror) && height > 1;
        ChartAxis axis = ChartAxis.Fit(0, most, height, 0);
        int rows = _style.Shape == HistogramShape.Strip ? 1 : height;
        // One value is one mark, as long as there is room for all of them.
        if (_style.Shape == HistogramShape.Dots && most <= height) (rows, axis) = (most, new ChartAxis(0, most, most > 4 ? 2 : 1, most));
        else if (axis.Step < 1) axis = new ChartAxis(0, most, 1, height); // there is no half value

        List<(int Row, double Value)> marks = axis.Marks();
        string[] numbers = ChartAxis.Texts([.. marks.Select(mark => mark.Value)], null, string.Empty);
        int number = scaled ? numbers.Max(text => text.Length) : 0;
        int margin = scaled && width - number - 2 >= 12 ? number + 2 : 0;
        if (steps.Counts.Length > width - margin - 1) steps = Count(Math.Max(1, width - margin - 1));

        int count = steps.Counts.Length;
        int cell = Math.Clamp((width - margin - 1) / count, 1, 8);
        int plot = Math.Min(width - margin, count * cell + 1);
        var canvas = new ChartCanvas(plot, rows + 1);
        for (int x = 0; x < plot; x++) canvas.Put(x, 0, '─', theme.BorderStyle);
        List<(int Column, int Start, string Text)> below = Labels(steps, cell, plot, margin);
        foreach ((int column, _, _) in below) canvas.Put(column, 0, ascii ? '+' : '┬', theme.BorderStyle);

        var picture = new HistogramPicture(canvas, steps, cell, rows, axis.High, theme);
        switch (_style.Shape)
        {
            case HistogramShape.Outline: picture.Outline(_style.Paint); break;
            case HistogramShape.Dots: picture.Dots(_style.Glyph, _style.Paint, most > height); break;
            case HistogramShape.Curve: picture.Curve(_values, _style.Paint); break;
            case HistogramShape.Mirror: picture.Mirror(_style.Paint, ascii); break;
            case HistogramShape.Strip: picture.Strip(ascii); break;
            default: picture.Bars(_style.Glyph == '\0' ? Eighths : string.Empty, _style.Glyph, _style.Paint); break;
        }

        Row? names = Marks(canvas, steps, cell, rows, width - margin, theme);
        var all = new List<Row>();
        if (names is not null) all.Add(RowKit.Of(RowKit.Space(margin), default).Put(names));
        for (int y = rows; y >= 0; y--)
        {
            Row row = [];
            if (margin > 0)
            {
                int at = marks.FindIndex(mark => mark.Row == y);
                string text = at < 0 ? string.Empty : numbers[at];
                row.Put(RowKit.Space(margin - 2 - text.Length) + text + " ", theme.MutedStyle).Put(y == 0 ? "└" : at < 0 ? "│" : "┤", theme.BorderStyle);
            }

            all.Add(row.Put(canvas.Row(y)));
        }

        if (below.Count > 0) all.Add(ChartLabels.Row(below, margin, theme.MutedStyle));
        return all;
    }

    /// <summary>
    /// The numbers below the axis. A step that is one number has it below its middle, all others have them at their edges:
    /// at every one, or at every second, fifth or tenth, until there is room.
    /// </summary>
    private List<(int Column, int Start, string Text)> Labels(HistogramSteps steps, int cell, int width, int margin)
    {
        int count = steps.Counts.Length;
        if (steps.Single) return ChartLabels.Texts([.. Enumerable.Range(0, count).Select(i => (i * cell + (cell - 1) / 2, Number(steps.Edge(i))))], width, margin, 2);
        foreach (int every in (ReadOnlySpan<int>)[1, 2, 5, 10, 20, 50, 100])
        {
            int[] edges = [.. Enumerable.Range(0, count + 1).Where(i => (steps.First + i) % every == 0)];
            if (edges.Length < 2) break;
            string[] texts = ChartAxis.Texts([.. edges.Select(steps.Edge)], null, _unit);
            var placed = ChartLabels.Texts([.. edges.Select((edge, i) => (edge * cell, texts[i]))], width, margin, 2);
            if (placed.Count == edges.Length) return placed;
        }

        return ChartLabels.Texts([(0, Number(steps.Edge(0))), (count * cell, Number(steps.Edge(count)))], width, margin, 2);
    }

    /// <summary>Draws the upright lines of the marks and returns the row with their names.</summary>
    private Row? Marks(ChartCanvas canvas, HistogramSteps steps, int cell, int rows, int room, UiTheme theme)
    {
        if (_marks.Count == 0) return null;
        var names = new Row();
        int used = 0;
        foreach ((double value, string label, Tone tone) in _marks.OrderBy(mark => mark.Value))
        {
            int column = Math.Clamp((int)Math.Round((value - steps.Edge(0)) / steps.Size * cell), 0, canvas.Width - 1);
            UiStyle color = tone.Style(theme).Bold(false);
            for (int y = 1; y <= rows; y++)
            {
                if (canvas.IsFree(column, y)) canvas.Put(column, y, '╎', color);
                else if (canvas.GlyphAt(column, y) == '█' && canvas.StyleAt(column, y).Foreground is { Kind: not ColorKind.None } back) canvas.Put(column, y, '╎', RowKit.Filled(back));
            }

            string text = label.Length > 0 ? $"{label} {Number(value)}" : Number(value);
            int size = CharacterWidth.Width(text);
            int start = Math.Max(used, Math.Min(column - size / 2, room - size));
            if (start < 0 || start + size > room) continue; // no room beside the other names
            names.Put(RowKit.Space(start - used), default).Put(text, color);
            used = start + size + 2;
            names.Put("  ", default);
        }

        return names.Count > 0 ? names : null;
    }

    // ------------------------------------------------------------------ lying

    /// <summary>One row for every step, with its two ends and the number.</summary>
    private List<Row> Lying(int width, UiTheme theme, bool ascii)
    {
        HistogramSteps steps = Count(100);
        int count = steps.Counts.Length, most = steps.Counts.Max();
        string dash = ascii ? "-" : "–";
        string[] edges = ChartAxis.Texts([.. Enumerable.Range(0, count + 1).Select(steps.Edge)], null, string.Empty);
        string[] labels = [.. Enumerable.Range(0, count).Select(i => steps.Single ? edges[i] + _unit : $"{edges[i]} {dash} {edges[i + 1]}{_unit}")];
        int label = labels.Max(CharacterWidth.Width), number = RowKit.Number(most).Length;
        if (width < label + number + 6) label = 0; // only the bars and the numbers
        int bar = Math.Max(1, Math.Min(60, width - (label > 0 ? label + 1 : 0) - number - 1));
        var rows = new List<Row>(count);
        for (int i = 0; i < count; i++)
        {
            double part = (double)steps.Counts[i] / most;
            UiStyle color = HistogramPicture.Paint(_style.Paint, theme, i, part);
            string text = BarChart.Fill(part * bar, "█", BarChartStyle.Eighths, string.Empty, steps.Counts[i] > 0);
            Row row = label > 0 ? RowKit.Of(RowKit.Space(label - CharacterWidth.Width(labels[i])) + labels[i] + " ", theme.MutedStyle) : [];
            string found = RowKit.Number(steps.Counts[i]);
            row.Put(text, color);
            if (text.Length > 0) row.Put(" ", default);
            rows.Add(row.Put(found, steps.Counts[i] == most ? theme.TextStyle.Bold() : theme.TextStyle));
        }

        return rows;
    }
}

/// <summary>The values of a <see cref="Histogram"/> in steps. The first one begins at <paramref name="First"/> times the size.</summary>
/// <param name="Single">Every step is one whole number.</param>
internal readonly record struct HistogramSteps(double First, double Size, int[] Counts, bool Single)
{
    /// <summary>The start of a step, and the end of the one before it.</summary>
    public double Edge(int index) => (First + index) * Size;
}
