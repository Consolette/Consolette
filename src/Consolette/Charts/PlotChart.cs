namespace Consolette;

/// <summary>Where a chart shows the names of its series.</summary>
public enum ChartLegend
{
    /// <summary>Above the chart, as soon as there is something to tell apart.</summary>
    Auto,

    /// <summary>Above the chart.</summary>
    Top,

    /// <summary>Below the chart.</summary>
    Bottom,

    /// <summary>To the right, beside the last value of every series. In a narrow window above the chart.</summary>
    Beside,

    /// <summary>No names.</summary>
    None,
}

/// <summary>The common part of the charts with two axes: <see cref="LineChart"/> and <see cref="ScatterChart"/>.</summary>
public abstract partial class PlotChart<TSelf> : UiBlock<TSelf> where TSelf : PlotChart<TSelf>
{
    private const int MostRows = 200;

    private readonly List<(double Value, string Label, Tone Tone)> _limits = [];
    private int _height; // 0: 8 rows, or what the area has
    private double? _min, _max;
    private string? _format;
    private string _unit = string.Empty;
    private ChartLegend _legend;
    private UiColor[] _colors = [];

    private protected PlotChart()
    {
    }

    private protected sealed override Lock Gate { get; } = new();

    /// <summary>Sets how many rows the plot is high, without the axis. The default is 8, and in an area of a fixed size as many as it has.</summary>
    public TSelf Height(int rows)
    {
        _height = Math.Clamp(rows, 1, MostRows);
        return Redrawn();
    }

    /// <summary>The value at the bottom. Without it the chart finds a round number.</summary>
    public TSelf Min(double value)
    {
        _min = double.IsFinite(value) ? value : null;
        return Redrawn();
    }

    /// <summary>The value at the top, such as 100 for percent. Without it the chart finds a round number.</summary>
    public TSelf Max(double value)
    {
        _max = double.IsFinite(value) ? value : null;
        return Redrawn();
    }

    /// <summary>Writes the numbers of the scale with a .NET format such as "0.00" or "N0".</summary>
    public TSelf Format(string format)
    {
        _format = format;
        return Redrawn();
    }

    /// <summary>Writes a unit behind every number of the scale: "%", " MB".</summary>
    public TSelf Unit(StyledLine unit)
    {
        _unit = unit.Plain();
        return Redrawn();
    }

    /// <summary>Marks a value with a line across the chart, for example the most that is allowed.</summary>
    public TSelf Limit(double value, StyledLine? label = null, Tone tone = Tone.Error)
    {
        if (!double.IsFinite(value)) return (TSelf)this;
        lock (Gate) _limits.Add((value, label.Plain(), tone));
        return Redrawn();
    }

    /// <summary>Sets where the names of the series stand.</summary>
    public TSelf Legend(ChartLegend place)
    {
        _legend = place;
        return Redrawn();
    }

    /// <summary>Own colors for the series, in their order. The theme colors the others.</summary>
    public TSelf Colors(params UiColor[] colors)
    {
        _colors = colors ?? [];
        return Redrawn();
    }

    /// <summary>The names of the series in their order.</summary>
    private protected abstract IReadOnlyList<string> Names { get; }

    /// <summary>The lowest and the highest value, or null when there is no data.</summary>
    private protected abstract (double Low, double High)? Values { get; }

    /// <summary>The kind, the ends and the texts of the horizontal axis.</summary>
    private protected abstract (ChartPositions Kind, double Low, double High, IReadOnlyList<string> Texts) Positions { get; }

    /// <summary>True when the look has quiet lines at the numbers of the scale.</summary>
    private protected abstract bool Grid { get; }

    /// <summary>True when the horizontal axis starts with a round number, so that no mark lies on an edge.</summary>
    private protected virtual bool RoundPositions => false;

    /// <summary>True when the data covers what is behind it.</summary>
    private protected virtual bool Filled => false;

    /// <summary>The mark of a series in the legend.</summary>
    private protected abstract string Mark(int series, bool ascii);

    /// <summary>Draws the data. The canvas has the axis in row 0 and the highest value in the last row.</summary>
    private protected abstract void Plot(ChartCanvas canvas, ChartAxis axis, double low, double high, UiTheme theme, bool ascii);

    /// <summary>The last value of a series, for a name beside it.</summary>
    private protected virtual double? LastValue(int series) => null;

    private protected UiColor ColorOf(int series, UiTheme theme) =>
        series < _colors.Length && _colors[series].Kind != ColorKind.None ? _colors[series] : theme.SeriesColor(series);

    /// <summary>The limit of a chart with only one: what lies above it can get its color.</summary>
    private protected (double Value, UiColor Color)? OnlyLimit(UiTheme theme) =>
        _limits.Count == 1 ? (_limits[0].Value, _limits[0].Tone.Color(theme)) : null;

    internal override bool CanGrow => _height == 0 && !Areas.HeightIsOfNeighbours;

    private protected override List<Row> Layout(int width, UiTheme theme) => Picture(width, _height > 0 ? _height : 8, theme);

    /// <summary>The plot of an area gets the rows that the axis and the names leave.</summary>
    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        if (!CanGrow || Names.Count == 0) return Layout(width, theme);
        int around = 1 + (Positions.Kind == ChartPositions.Order ? 0 : 1) + (LegendOf(Names) is ChartLegend.None or ChartLegend.Beside ? 0 : 1);
        int rows = Math.Clamp(height - around, 1, MostRows);
        List<Row> picture = Picture(width, rows, theme);
        int better = Math.Clamp(rows + height - picture.Count, 1, MostRows); // the names can have several rows
        if (better != rows) picture = Picture(width, better, theme);
        return picture.Count > height ? Picture(width, better, theme, named: false) : picture; // a very low area
    }

    private ChartLegend LegendOf(IReadOnlyList<string> names) =>
        !names.Any(n => n.Length > 0) || (_legend == ChartLegend.Auto && names.Count == 1 && TitleText.Length > 0) ? ChartLegend.None : _legend;

    private List<Row> Picture(int width, int height, UiTheme theme, bool named = true)
    {
        // Series without a value yet: the empty axes, so a live chart has its height from the start.
        bool empty = Values is null;
        if (empty && Names.Count == 0) return RowKit.NoData(theme);
        (double Low, double High) values = Values ?? (_min ?? 0, _max ?? 1);
        bool ascii = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii;
        foreach ((double value, _, _) in _limits) values = (Math.Min(values.Low, value), Math.Max(values.High, value));
        ChartAxis axis = ChartAxis.Fit(values.Low, values.High, height, _min, _max);

        // The scale at the left goes away first when the window is narrow, then the labels below.
        List<(int Row, double Value)> marks = axis.Marks();
        string[] numbers = ChartAxis.Texts([.. marks.Select(m => m.Value)], _format, _unit);
        var scale = new (string Text, UiStyle Style)[height + 1];
        for (int i = 0; i < numbers.Length && (!empty || _max is not null); i++) scale[marks[i].Row] = (numbers[i], theme.MutedStyle);
        // A limit writes its exact value beside its line, also when the line had to move to the nearest row.
        foreach ((double value, _, Tone tone) in _limits)
            if (value >= axis.Low && value <= axis.High) scale[(int)Math.Round(axis.Place(value))] = (ChartAxis.Texts([value], _format, _unit)[0], tone.Color(theme));
        int number = scale.Max(s => CharacterWidth.Width(s.Text ?? string.Empty));
        int margin = width - number - 2 >= 10 ? number + 2 : 0;

        IReadOnlyList<string> names = Names;
        int beside = 0;
        ChartLegend legend = named ? LegendOf(names) : ChartLegend.None;
        if (legend == ChartLegend.Beside)
        {
            int longest = Math.Min(names.Max(CharacterWidth.Width), 20);
            if (width - margin - longest - 1 >= 20 && names.Count <= height + 1) beside = longest + 1;
        }

        int plot = width - margin - beside;
        (ChartPositions kind, double low, double high, IReadOnlyList<string> texts) = Positions;
        if (!empty && RoundPositions && kind == ChartPositions.Number) (low, high) = ChartAxis.Around(low, high, plot / 12);

        var canvas = new ChartCanvas(plot, height + 1);
        var below = empty ? [] : ChartLabels.Fit(kind, low, high, texts, plot, margin);
        Background(canvas, axis, marks, below, theme, ascii);
        if (!empty) Plot(canvas, axis, low, high, theme, ascii);
        else if (plot >= 9) canvas.PutText((plot - 9) / 2, (height + 1) / 2, Said("(no data)"), theme.MutedStyle);
        Limits(canvas, axis, theme, ascii);

        var rows = new List<Row>();
        if (legend is ChartLegend.Auto or ChartLegend.Top || (legend == ChartLegend.Beside && beside == 0)) rows.AddRange(Legends(names, width, margin, theme, ascii));
        int[] ends = beside > 0 ? NamesBeside(names, axis, height) : [];
        for (int y = height; y >= 0; y--)
        {
            Row row = [];
            if (margin > 0)
            {
                (string? text, UiStyle style) = scale[y];
                row.Put(RowKit.Space(margin - 2 - CharacterWidth.Width(text ?? string.Empty)) + text + " ", style);
                row.Put(y == 0 ? "└" : text is null ? "│" : "┤", theme.BorderStyle);
            }

            row.Put(canvas.Row(y));
            if (beside > 0 && ends[y] >= 0) row.Put(" " + RowKit.Shorten(names[ends[y]], beside - 1), ColorOf(ends[y], theme));
            rows.Add(row);
        }

        if (kind != ChartPositions.Order) rows.Add(ChartLabels.Row(below, margin, theme.MutedStyle));
        if (legend == ChartLegend.Bottom) rows.AddRange(Legends(names, width, margin, theme, ascii));
        return rows;
    }

    private void Background(ChartCanvas canvas, ChartAxis axis, List<(int Row, double Value)> marks,
        List<(int Column, int Start, string Text)> below, UiTheme theme, bool ascii)
    {
        for (int x = 0; x < canvas.Width; x++) canvas.Put(x, 0, ascii ? '-' : '─', theme.BorderStyle);
        foreach ((int column, _, _) in below) canvas.Put(column, 0, ascii ? '+' : '┬', theme.BorderStyle);
        if (!Grid) return;
        UiStyle quiet = theme.BorderStyle.Dim();
        foreach ((int row, _) in marks)
        {
            if (row == 0) continue;
            for (int x = 0; x < canvas.Width; x += ascii ? 2 : 1) canvas.Put(x, row, ascii ? '.' : '┈', quiet);
        }
    }

    /// <summary>The limit lines. They run behind a line and over a filled area; their names stand where no data is.</summary>
    private void Limits(ChartCanvas canvas, ChartAxis axis, UiTheme theme, bool ascii)
    {
        foreach ((double value, string label, Tone tone) in _limits)
        {
            if (value < axis.Low || value > axis.High) continue;
            int row = (int)Math.Round(axis.Place(value));
            UiStyle style = tone.Color(theme);
            var free = new bool[canvas.Width];
            for (int x = 0; x < canvas.Width; x++)
            {
                free[x] = canvas.IsFree(x, row);
                if (free[x]) canvas.Put(x, row, ascii ? '=' : '╌', style);
                else if (Filled && !ascii && canvas.StyleAt(x, row).Background is { Kind: not ColorKind.None } back) canvas.Put(x, row, '╌', style.On(back));
            }

            int size = CharacterWidth.Width(label);
            for (int x = canvas.Width - size - 2; size > 0 && x >= 1; x--)
            {
                if (free.AsSpan(x - 1, size + 2).Contains(false)) continue;
                canvas.PutText(x - 1, row, " " + label + " ", style);
                break;
            }
        }
    }

    private List<Row> Legends(IReadOnlyList<string> names, int width, int margin, UiTheme theme, bool ascii) =>
        ChartLabels.Legend(names.Select((name, i) => (RowKit.Of(Mark(i, ascii), ColorOf(i, theme)), name)), width, theme, margin);

    /// <summary>Every name stands in the row of the last value. When two want the same row, they move apart.</summary>
    private int[] NamesBeside(IReadOnlyList<string> names, ChartAxis axis, int height)
    {
        var ends = new int[height + 1];
        Array.Fill(ends, -1);
        var wanted = Enumerable.Range(0, names.Count).Where(i => LastValue(i) is not null).Select(i => (Series: i, Place: axis.Place(LastValue(i)!.Value))).OrderBy(n => n.Place).ToList();
        int next = 0;
        for (int i = 0; i < wanted.Count; i++)
        {
            // As high as its value, but above the name before and with room for the names after.
            int row = Math.Min(Math.Max(next, (int)Math.Round(wanted[i].Place)), height + 1 - (wanted.Count - i));
            ends[row] = wanted[i].Series;
            next = row + 1;
        }

        return ends;
    }
}
