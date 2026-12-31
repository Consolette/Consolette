namespace Consolette;

/// <summary>
/// Shows how full something is: one value between a lowest and a highest one.
/// <code>
/// new Gauge("Disk", 72).Unit("%").Zones((70, Tone.Warning), (90, Tone.Error)).Style(GaugeStyles.Arc).Print();
/// </code>
/// </summary>
public sealed partial class Gauge : ValueChart<Gauge>
{
    /// <summary>The space between two gauges that stand beside each other.</summary>
    private const int Gap = 3;

    private GaugeStyle _style = GaugeStyles.Segments;
    private double _low, _high = 100;
    private (double From, Tone Tone)[] _zones = [];
    private int _height;

    /// <summary>An empty one. Add values with <c>Add</c>.</summary>
    public Gauge()
    {
    }

    /// <summary>One value from 0 to 100, or in the range that you set with <see cref="Range(double, double)"/>.</summary>
    public Gauge(double value) : this(string.Empty, value)
    {
    }

    /// <summary>One value with a name.</summary>
    public Gauge(StyledLine label, double value) => Add(label, value);

    /// <summary>One gauge for every item of a list. They stand below or beside each other.</summary>
    public static Gauge From<T>(IEnumerable<T> items, Func<T, StyledLine> label, Func<T, double> value) => Fill(new Gauge(), items, label, value);

    /// <summary>The slider that uses this gauge as its picture and gets the clicks on its bar, or null.</summary>
    internal IKeyTaker? Owner { get; set; }

    /// <summary>The lowest and the highest value. The default is 0 to 100.</summary>
    public Gauge Range(double low, double high)
    {
        if (double.IsFinite(low)) _low = ChartAxis.Tame(low);
        if (double.IsFinite(high)) _high = ChartAxis.Tame(high);
        if (_high < _low) (_low, _high) = (_high, _low);
        Limit = null;
        return Redrawn();
    }

    /// <summary>
    /// The value from which on another color counts: <c>.Zones((70, Tone.Warning), (90, Tone.Error))</c>.
    /// Everything below the first zone is good.
    /// </summary>
    public Gauge Zones(params (double From, Tone Tone)[] zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        _zones = [.. zones.OrderBy(z => z.From)];
        return Redrawn();
    }

    /// <summary>Sets how many rows an arc, a needle or a thermometer is high. The others have a fixed height.</summary>
    public Gauge Height(int rows)
    {
        _height = Math.Clamp(rows, 2, 60);
        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="GaugeStyles"/>.</summary>
    public Gauge Style(GaugeStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    private protected override bool IsAscii => _style.Ascii;

    private double High => Limit is { } limit && limit > _low ? limit : _high;

    /// <summary>How full it is, from 0 to 1.</summary>
    private double Part(double value) => double.IsNaN(value) || High <= _low ? 0 : Math.Clamp((value - _low) / (High - _low), 0, 1);

    private string Text(ChartItem item) => double.IsFinite(item.Value) ? Number(item.Value) : "–";

    /// <summary>The color of a place between 0 and 1. Its zone decides, or the color that the value was given.</summary>
    private UiColor ColorAt(ChartItem item, double part, UiTheme theme)
    {
        if (item.Color is { } own) return own;
        if (item.Tone != Tone.Default) return item.Tone.Color(theme);
        if (_zones.Length == 0) return _style.Gradient ? theme.Gradient.At(part) : theme.Accent;
        Tone tone = Tone.Success;
        foreach ((double from, Tone zone) in _zones)
            if (_low + part * (High - _low) >= from - (High - _low) * 1e-9) tone = zone;
        return tone.Color(theme);
    }

    /// <summary>The color of what is not filled: quiet, with a little of the color of its zone.</summary>
    private UiColor RestAt(ChartItem item, double part, UiTheme theme) =>
        _zones.Length == 0 ? theme.Border : theme.Border.Mix(ColorAt(item, part, theme), 0.35);

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        List<ChartItem> items = Shown();
        if (items.Count == 0) return RowKit.NoData(theme);
        GaugeStyle look = _style;
        // Braille has no ASCII form, so a theme without line characters shows a bar.
        if (theme.Glyphs == ThemeGlyphs.Ascii && look.Shape is GaugeShape.Bar or GaugeShape.Arc or GaugeShape.Needle) look = GaugeStyles.Ascii;
        switch (look.Shape)
        {
            case GaugeShape.Meter when width >= 16:
                return Meters(items, width, theme);
            case GaugeShape.Arc or GaugeShape.Needle:
                int rows = _height > 0 ? _height : 6;
                rows = Math.Min(rows, width / 4);
                if (rows >= 3) return Beside(items, width, rows * 4, item => Round(item, rows, look.Shape == GaugeShape.Needle, theme));
                break;
            case GaugeShape.Thermometer:
                string[] ends = ChartAxis.Texts([_low, High], null, string.Empty);
                int size = Math.Max(items.Max(i => Math.Max(CharacterWidth.Width(i.Label), CharacterWidth.Width(Text(i)))), 6 + ends.Max(e => e.Length));
                bool named = items.Exists(i => i.Label.Length > 0);
                if (size <= width || width >= 5) return Beside(items, width, Math.Min(size, width), item => Standing(item, _height > 0 ? _height : 6, Math.Min(size, width), named, theme));
                break;
        }

        return Bars(items, width, look.Shape == GaugeShape.Bar ? look : GaugeStyles.Segments, theme);
    }

    // ------------------------------------------------------------------ in one row

    private List<Row> Bars(List<ChartItem> items, int width, GaugeStyle look, UiTheme theme)
    {
        string[] numbers = [.. items.Select(Text)];
        // Room for the largest number, so nothing moves when the value changes.
        int number = look.Inside ? 0 : numbers.Append(Number(High)).Append(Number(_low)).Max(CharacterWidth.Width) + 1;
        int label = items.Max(i => CharacterWidth.Width(i.Label));
        if (label > 0) label = Math.Min(label, Math.Max(1, width / 3)) + 1;
        int edges = look.Open.Length + look.Close.Length;
        if (width - label - number - edges < 5) number = 0; // in a very narrow window the bar says more than the number
        int room = Math.Min(look.Longest, width - label - number - edges);
        if (room < 1) (label, room) = (0, Math.Max(1, Math.Min(look.Longest, width - edges)));

        var rows = new List<Row>();
        for (int i = 0; i < items.Count; i++)
        {
            ChartItem item = items[i];
            Row row = label > 0 ? RowKit.Of(RowKit.Shorten(item.Label, label - 1), theme.TextStyle).Pad(label) : [];
            row.Put(look.Open, theme.BorderStyle);
            var bar = new Row();
            Bar(bar, item, numbers[i], room, look, theme);
            row.Put(SliderPicture.Marked(bar, bar.Columns(), Owner));
            row.Put(look.Close, theme.BorderStyle);
            if (number > 0) row.Put(RowKit.Space(number - CharacterWidth.Width(numbers[i])) + numbers[i], UiStyle.Plain.Color(ColorAt(item, Part(item.Value), theme)).Bold());
            rows.Add(row);
        }

        return rows;
    }

    private void Bar(Row row, ChartItem item, string text, int room, GaugeStyle look, UiTheme theme)
    {
        double part = Part(item.Value);
        if (look.Inside)
        {
            // One solid bar, exact to an eighth of a cell, with the number on it.
            UiColor color = ColorAt(item, part, theme);
            string bar = BarChart.Fill(part * room, "█", BarChartStyle.Eighths, string.Empty, part > 0);
            int size = CharacterWidth.Width(text), full = Math.Max(0, bar.Length - 1);
            if (full >= size + 2)
                row.Put(RowKit.Repeat('█', full - size - 1), color).Put(text + " ", RowKit.Filled(color).Bold()).Put(bar[full..], UiStyle.Plain.Color(color).On(theme.Surface)).Put(RowKit.Space(room - bar.Length), UiStyle.Plain.On(theme.Surface));
            else
            {
                string after = room - bar.Length >= size + 1 ? " " + text : string.Empty;
                row.Put(bar, UiStyle.Plain.Color(color).On(theme.Surface)).Put(after, UiStyle.Plain.Color(color).On(theme.Surface).Bold())
                    .Put(RowKit.Space(room - bar.Length - CharacterWidth.Width(after)), UiStyle.Plain.On(theme.Surface));
            }

            return;
        }

        // Pieces of the same size, some of them with a space between them.
        int size1 = Math.Max(1, look.Piece), pitch = size1 + (look.Spaced ? 1 : 0);
        int count = look.Pieces > 0 ? look.Pieces : (room + pitch - size1) / pitch;
        if (count * pitch - (pitch - size1) > room) (size1, pitch) = (1, look.Spaced && count * 2 - 1 <= room ? 2 : 1);
        count = Math.Min(count, (room + pitch - size1) / pitch);
        int filled = (int)Math.Round(part * count);
        if (part > 0) filled = Math.Max(1, filled);
        if (part < 1) filled = Math.Min(filled, Math.Max(1, count - 1)); // full means full
        for (int i = 0; i < count; i++)
        {
            double place = count < 2 ? part : (i + 0.5) / count;
            bool on = i < filled && part > 0;
            row.Put(RowKit.Repeat(on ? look.Full : look.Empty, size1), on ? ColorAt(item, place, theme) : RestAt(item, place, theme));
            if (i < count - 1) row.Put(RowKit.Space(pitch - size1), default);
        }
    }

    // ------------------------------------------------------------------ with a scale

    private List<Row> Meters(List<ChartItem> items, int width, UiTheme theme)
    {
        var rows = new List<Row>();
        (string on, string off) = theme.Glyphs == ThemeGlyphs.Ascii ? ("#", "-") : ("▆", "▁");
        int size = Math.Min(width, 61);
        double low = _low, high = High;
        var marks = ChartLabels.Fit(ChartPositions.Number, low, high, [], size, 0);
        for (int i = 0; i < items.Count; i++)
        {
            ChartItem item = items[i];
            double part = Part(item.Value);
            string text = Text(item);
            if (i > 0) rows.Add([]);
            int free = size - CharacterWidth.Width(text) - 1;
            rows.Add(RowKit.Of(RowKit.Shorten(item.Label, free), theme.TextStyle).Pad(free + 1).Put(text, UiStyle.Plain.Color(ColorAt(item, part, theme)).Bold()));

            int filled = (int)Math.Round(part * size);
            if (part > 0) filled = Math.Max(1, filled);
            var bar = new Row();
            var scale = new Row();
            for (int x = 0; x < size; x++)
            {
                double place = (x + 0.5) / size;
                bar.Put(x < filled ? on : off, x < filled ? ColorAt(item, place, theme) : RestAt(item, place, theme));
                bool mark = marks.Any(m => m.Column == x);
                scale.Put(mark ? "┴" : "─", _zones.Length == 0 ? theme.Border : ColorAt(item, place, theme));
            }

            rows.Add(bar);
            rows.Add(scale);
            rows.Add(ChartLabels.Row(marks, 0, theme.MutedStyle));
        }

        return rows;
    }

    // ------------------------------------------------------------------ round

    /// <summary>A half circle: a thick ring that fills up, or a needle that points to the value.</summary>
    private List<Row> Round(ChartItem item, int rows, bool needle, UiTheme theme)
    {
        int width = rows * 4;
        double part = Part(item.Value), radius = rows * 4 - 0.5;
        var ring = new DotCanvas(width, rows);
        double thick = Math.Max(2, radius / 4.5);
        for (int y = 0; y < rows * 4; y++)
        {
            for (int x = 0; x < width * 2; x++)
            {
                // The middle of the circle is at the bottom, between the two dots in the middle.
                double across = x - (width - 0.5), up = y + 0.5, away = Math.Sqrt(across * across + up * up);
                double at = 1 - Math.Atan2(up, across) / Math.PI;
                bool inside = needle ? away <= radius && away > radius - 1.6
                    : at <= part && part > 0 ? away <= radius && away > radius - thick
                    : away <= radius - thick / 2 + 0.8 && away > radius - thick / 2 - 0.8;
                if (inside) ring.Set(x, y);
            }
        }

        var canvas = new ChartCanvas(width, rows);
        if (needle)
        {
            for (int i = 0; i <= 10; i++) Ray(ring, i / 10.0, radius - (i % 5 == 0 ? 4.5 : 3), radius - 1);
        }

        for (int y = 0; y < rows; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (ring.Glyph(x, y) is not (var glyph and not '\0')) continue;
                double place = 1 - Math.Atan2(y * 4 + 2, x * 2 + 1 - width) / Math.PI;
                canvas.Put(x, y, glyph, needle && _zones.Length > 0 || !needle && place <= part ? ColorAt(item, place, theme) : RestAt(item, place, theme));
            }
        }

        string text = Text(item);
        UiStyle strong = UiStyle.Plain.Color(ColorAt(item, part, theme)).Bold();
        if (needle)
        {
            var hand = new DotCanvas(width, rows);
            Ray(hand, part, 0, radius - 6);
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < width; x++)
                    if (double.IsFinite(item.Value) && hand.Glyph(x, y) is var glyph and not '\0') canvas.Put(x, y, glyph, theme.TextStyle.Bold());
        }
        else if (CharacterWidth.Width(text) <= width - 2 * (thick / 2 + 1))
            canvas.PutText((width - CharacterWidth.Width(text)) / 2, 0, text, strong);

        var picture = new List<Row>();
        for (int y = rows - 1; y >= 0; y--) picture.Add(canvas.Row(y));
        // Below: the two ends of the scale, and between them the name or the number.
        string[] ends = ChartAxis.Texts([_low, High], null, string.Empty);
        string middle = needle ? text : item.Label;
        int free = width - ends[0].Length - ends[1].Length - 2;
        Row last = RowKit.Of(ends[0] + " ", theme.MutedStyle);
        if (CharacterWidth.Width(middle) > free && !needle) middle = RowKit.Shorten(middle, Math.Max(1, free));
        int start = Math.Max(ends[0].Length + 1, (width - CharacterWidth.Width(middle)) / 2);
        last.Pad(start).Put(middle, needle ? strong : theme.TextStyle);
        picture.Add(last.Pad(width - ends[1].Length).Put(ends[1], theme.MutedStyle));
        if (needle && item.Label.Length > 0) picture.Add(new Row().Put(item.Label, theme.TextStyle).Aligned(width, TextAlignment.Center));
        return picture;

        void Ray(DotCanvas canvas, double at, double from, double to)
        {
            double angle = Math.PI * (1 - at), middle = width - 0.5;
            canvas.Line(middle + Math.Cos(angle) * from, Math.Sin(angle) * from, middle + Math.Cos(angle) * to, Math.Sin(angle) * to);
        }
    }

    // ------------------------------------------------------------------ standing

    private List<Row> Standing(ChartItem item, int rows, int width, bool named, UiTheme theme)
    {
        double part = Part(item.Value);
        UiStyle glass = theme.BorderStyle;
        UiColor color = ColorAt(item, part, theme);
        List<(int Row, double Value)> marks = ChartAxis.Fit(_low, High, rows - 1, _low, High).Marks();
        string[] texts = ChartAxis.Texts([.. marks.Select(m => m.Value)], null, string.Empty);
        bool scale = width >= 5 + texts.Max(t => t.Length);
        var picture = new List<Row> { RowKit.Of(" ╭─╮", glass) };
        double level = part * (rows - 1) + 0.5;
        for (int y = rows - 1; y >= 0; y--)
        {
            int eighths = (int)Math.Round(Math.Clamp(level - y, 0, 1) * 8);
            if (y == 0) eighths = Math.Max(eighths, 1);
            double place = rows < 2 ? 0 : (double)y / (rows - 1);
            Row row = RowKit.Of(" │", glass).Put(eighths == 0 ? " " : "▁▂▃▄▅▆▇█"[eighths - 1].ToString(), color).Put("│", _zones.Length > 0 ? ColorAt(item, place, theme) : theme.Border);
            int mark = marks.FindIndex(m => m.Row == y);
            if (mark >= 0 && scale) row.Put(" " + texts[mark], theme.MutedStyle);
            picture.Add(row);
        }

        picture.Add(RowKit.Of("╭╯", glass).Put("█", color).Put("╰╮", glass));
        picture.Add(RowKit.Of("│", glass).Put("███", color).Put("│", glass));
        picture.Add(RowKit.Of("╰───╯", glass));
        picture.Add(RowKit.Of(RowKit.Shorten(Text(item), width), UiStyle.Plain.Color(color).Bold()));
        if (named) picture.Add(RowKit.Of(RowKit.Shorten(item.Label, width), theme.TextStyle));
        return picture;
    }

    /// <summary>Puts pictures of the same width beside each other, as many as fit, and the rest below.</summary>
    private static List<Row> Beside(List<ChartItem> items, int width, int size, Func<ChartItem, List<Row>> draw)
    {
        int columns = Math.Max(1, (width + Gap) / (size + Gap));
        var rows = new List<Row>();
        for (int i = 0; i < items.Count; i += columns)
        {
            if (i > 0) rows.Add([]);
            List<Row>[] line = [.. items.Skip(i).Take(columns).Select(draw)];
            int height = line.Max(picture => picture.Count); // a picture without a name has one row less
            for (int y = 0; y < height; y++)
            {
                var row = new Row();
                for (int k = 0; k < line.Length; k++)
                {
                    if (y < line[k].Count) row.Pad(k * (size + Gap)).Put(line[k][y]);
                }

                rows.Add(row);
            }
        }

        return rows;
    }
}
