using System.Globalization;

namespace Consolette;

/// <summary>
/// What happened and when: <c>new Timeline().Add("09:12", "Build started").Add("09:14", "Tests passed")</c>. An entry
/// can have any component as details.
/// </summary>
public sealed class Timeline : UiBlock<Timeline>
{
    private readonly record struct Entry(string Time, StyledLine Title, UiComponent? Details, Tone Tone);

    private const int Between = 3;

    private readonly List<Entry> _entries = [];
    private TimelineStyle _style { get => UI.Plain ? TimelineStyles.Quiet : field; set; } = TimelineStyles.Line;
    private bool _horizontal;

    /// <summary>Adds an entry with a time, a title and, if you want, details below the title. The tone gives the color.</summary>
    /// <param name="time">A text, a time or a date.</param>
    /// <param name="title">What happened.</param>
    /// <param name="details">A text or any component.</param>
    /// <param name="tone">The color of the entry.</param>
    public Timeline Add(object? time, StyledLine title, UiComponent? details = null, Tone tone = Tone.Default)
    {
        ArgumentNullException.ThrowIfNull(title);
        _entries.Add(new Entry(time is null ? string.Empty : RowKit.Text(time), title, details, tone));
        return this;
    }

    /// <summary>Adds an entry with a time, a title and a color.</summary>
    public Timeline Add(object? time, StyledLine title, Tone tone) => Add(time, title, null, tone);

    /// <summary>Adds an entry without a time.</summary>
    public Timeline Add(StyledLine title) => Add(null, title);

    /// <summary>
    /// One entry for every item of a list: <c>Timeline.From(events, e => e.Time, e => e.Title)</c>. Times of one day
    /// are shown without the date.
    /// </summary>
    public static Timeline From<T>(IEnumerable<T> items, Func<T, object?> time, Func<T, string> title,
        Func<T, UiComponent?>? details = null, Func<T, Tone>? tone = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(title);
        List<(T Item, object? Time)> list = [.. items.Select(item => (item, time(item)))];
        DateTime[] times = [.. list.Select(i => i.Time).OfType<DateTime>()];
        bool oneDay = times.Length == list.Count && times.Length > 0 && times.All(t => t.Date == times[0].Date) && times.Any(t => t.TimeOfDay != TimeSpan.Zero);
        var timeline = new Timeline();
        foreach (var (item, value) in list)
        {
            timeline.Add(oneDay ? ((DateTime)value!).ToString("HH:mm", CultureInfo.InvariantCulture) : value, title(item), details?.Invoke(item), tone?.Invoke(item) ?? Tone.Default);
        }

        return timeline;
    }

    /// <summary>Goes from left to right. When the entries do not fit beside each other they stand below each other.</summary>
    public Timeline Horizontal()
    {
        _horizontal = true;
        return this;
    }

    /// <summary>Applies a preset from <see cref="TimelineStyles"/>.</summary>
    public Timeline Style(TimelineStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (_entries.Count == 0) return RowKit.NoData(theme);
        if ((_horizontal || _style.Horizontal) && !UI.Plain && Across(width, theme) is { } across) return across;
        int time = _entries.Max(e => CharacterWidth.Width(e.Time));
        if (width < 6) return Bare(width, theme);
        if (_style.Sides && width >= 2 * (time + 4 + 14) + 1) return Sides(width, time, theme);
        // A card has the time in its frame.
        if (time > 0 && (_style.Frame is not null || width < time + 4 + 14)) return Below(width, 0, theme);
        if (_style.Inline) return Inline(width, time, theme);
        return Below(width, time, theme);
    }

    private static UiStyle Color(Entry entry, UiTheme theme) => (entry.Tone == Tone.Default ? Tone.Accent : entry.Tone).Style(theme).WithBold(false);

    /// <summary>The title is bold. An entry with a color shows it here too, so a mistake is seen at once.</summary>
    private Row TitleOf(Entry entry, UiTheme theme) => entry.Title.Row(theme, entry.Tone is Tone.Default ? theme.TextStyle.WithBold(!_style.Quiet) : entry.Tone.Style(theme).WithBold(!_style.Quiet));

    /// <summary>The rows of the details. A plain text is quieter than the title.</summary>
    private static List<Row> DetailsOf(Entry entry, int width, UiTheme theme) => entry.Details switch
    {
        null => [],
        StyledLine text => text.Layout(width, theme.MutedStyle),
        { } component => component.RowsFor(width),
    };

    private List<Row> TextOf(Entry entry, int width, UiTheme theme) => [.. TextLayout.Wrap(TitleOf(entry, theme), width), .. DetailsOf(entry, width, theme)];

    private string Sign(int index) => (index == _entries.Count - 1 ? _style.LastSign ?? _style.Sign : _style.Sign).ToString();

    /// <summary>Entries below each other. <paramref name="time"/> is the width of the times, 0 puts them above the titles.</summary>
    private List<Row> Below(int width, int time, UiTheme theme)
    {
        var rows = new List<Row>();
        for (int i = 0; i < _entries.Count; i++)
        {
            Entry entry = _entries[i];
            bool last = i == _entries.Count - 1;
            UiStyle color = Color(entry, theme);
            int left = (time > 0 ? time + 2 : 0) + _style.SignWidth;
            List<Row>? card = Boxed(entry, width - left, color, theme);
            List<Row> text = card ?? TextOf(entry, width - left, theme);
            if (card is null && time == 0 && entry.Time.Length > 0) text.InsertRange(0, RowKit.Wrap(entry.Time, theme.MutedStyle, width - left));
            // The sign stands beside the first row of the text. In a card that is the row below the frame.
            int start = card is null ? 0 : 1;
            if (_style.Gap && !last) text.Add([]);
            for (int y = 0; y < text.Count; y++)
            {
                var row = new Row();
                if (time > 0) row.Put(RowKit.Of(y == 0 ? entry.Time : string.Empty, theme.MutedStyle).Aligned(time, TextAlignment.Right)).Put("  ", default);
                if (_style.SignWidth > 0) row.Put(Axis(i, y == start, last && y > start || i == 0 && y < start, card is not null), y == start ? color : theme.BorderStyle);
                rows.Add(row.Put(text[y]));
            }
        }

        return rows;
    }

    /// <summary>The columns between time and text: the sign, a branch, or the line.</summary>
    private string Axis(int index, bool first, bool empty, bool card)
    {
        if (_style.Quiet) return RowKit.Space(_style.SignWidth);
        if (_style.Branch)
        {
            LineKind line = _style.Line == '║' ? LineKind.Double : LineKind.Light;
            char joint = BoxLines.Joint(index == 0 ? LineKind.None : line, line, index == _entries.Count - 1 ? LineKind.None : line, LineKind.None);
            return first ? $"{joint}{BoxLines.Horizontal(line)} " : empty ? "   " : $"{_style.Line}  ";
        }

        string start = first ? Sign(index) : empty ? " " : _style.Line.ToString();
        return first && card ? start + "─" : start + RowKit.Space(_style.SignWidth - 1);
    }

    /// <summary>The entry in a frame of its own, or null when the look has none.</summary>
    private List<Row>? Boxed(Entry entry, int width, UiStyle color, UiTheme theme)
    {
        if (_style.Frame is not { } frame || width < 12) return null;
        Row time = RowKit.Of(entry.Time, color);
        List<Row> text = TextOf(entry, width - 4, theme);
        List<Row> card = RowKit.Frame(text, Math.Min(width, Math.Max(RowKit.Widest(text) + 4, time.Columns() + 6)), frame, theme.BorderStyle, theme, time);
        if (card[1].Count > 0 && card[1][0].Text == "│") card[1][0] = new TextSegment("┤", card[1][0].Style);
        return card;
    }

    /// <summary>One row for every entry: the details stand behind the title when they are short.</summary>
    private List<Row> Inline(int width, int time, UiTheme theme)
    {
        var rows = new List<Row>();
        foreach (Entry entry in _entries)
        {
            int left = time > 0 ? time + 3 : 2;
            Row start = new Row();
            if (time > 0) start.Put(RowKit.Of(entry.Time, theme.MutedStyle).Aligned(time, TextAlignment.Right)).Put(" ", default);
            UiStyle color = Color(entry, theme);
            start.Put(_style.Line + " ", color);
            Row title = TitleOf(entry, theme);
            List<Row> details = DetailsOf(entry, width - left, theme), text;
            if (details.Count == 1 && title.Columns() + 2 + details[0].Columns() <= width - left) text = [title.Put("  ", default).Put(details[0])];
            else text = [.. TextLayout.Wrap(title, width - left), .. details];
            foreach (Row row in text)
            {
                rows.Add(start.Put(row));
                start = new Row().Put(RowKit.Space(time > 0 ? time + 1 : 0), default).Put(_style.Line + " ", color);
            }
        }

        return rows;
    }

    /// <summary>The line in the middle, the texts left and right of it in turns.</summary>
    private List<Row> Sides(int width, int time, UiTheme theme)
    {
        // Both sides are as wide as the widest text needs, so the picture stays together in a wide window.
        int beside = time > 0 ? time + 4 : 2, most = (width - 1 - 2 * beside) / 2;
        List<Row>[] texts = [.. _entries.Select(e => TextOf(e, most, theme))];
        int side = texts.Where((_, i) => i % 2 == 0).Select(RowKit.Widest).DefaultIfEmpty(0).Max();
        var rows = new List<Row>();
        for (int i = 0; i < _entries.Count; i++)
        {
            bool last = i == _entries.Count - 1, onLeft = i % 2 == 0;
            Entry entry = _entries[i];
            List<Row> text = texts[i];
            if (_style.Gap && !last) text.Add([]);
            for (int y = 0; y < text.Count; y++)
            {
                Row label = new Row().Put("  ", default);
                if (time > 0) label.Put(RowKit.Of(y == 0 ? entry.Time : string.Empty, theme.MutedStyle).Aligned(time, TextAlignment.Left)).Put("  ", default);
                var row = new Row();
                if (onLeft) row.Put(text[y].Aligned(side, TextAlignment.Right)).Put(label);
                else row.Put(RowKit.Space(side + beside), default);
                row.Put(y == 0 ? Sign(i) : last ? " " : _style.Line.ToString(), y == 0 ? Color(entry, theme) : theme.BorderStyle);
                if (!onLeft) row.Put(label).Put(text[y]);
                rows.Add(row);
            }
        }

        return rows;
    }

    /// <summary>From left to right: times above the line, texts below it. Null when it does not fit.</summary>
    private List<Row>? Across(int width, UiTheme theme)
    {
        int count = _entries.Count;
        int most = (width + Between) / count - Between;
        int least = Math.Max(10, _entries.Max(e => CharacterWidth.Width(e.Time)));
        if (most < least) return null;
        // Every entry gets the same width: what the widest one needs, at most its part of the window.
        int[] wanted = [.. _entries.Select(e => Math.Max(e.Title.Row(theme, default).Columns(), Math.Max(CharacterWidth.Width(e.Time), e.Details?.Measure(most).Width ?? 0)))];
        int cell = Math.Clamp(wanted.Max(), least, most);
        List<Row>[] texts = [.. _entries.Select(e => TextOf(e, cell, theme))];
        char line = _style.Quiet ? ' ' : _style.Line switch { '┃' => '━', '║' => '═', '┊' => '┈', '|' => '-', _ => '─' };
        var rows = new List<Row>();
        if (_entries.Any(e => e.Time.Length > 0)) rows.Add(Cells(i => RowKit.Of(_entries[i].Time, theme.MutedStyle)));
        if (!_style.Quiet)
        {
            var axis = new Row();
            for (int i = 0; i < count; i++)
            {
                axis.Put(_style.Branch ? BoxLines.Joint(LineKind.None, i == count - 1 ? LineKind.None : KindOf(line), KindOf(line), i == 0 ? LineKind.None : KindOf(line)).ToString() : Sign(i), Color(_entries[i], theme));
                if (i < count - 1) axis.Put(RowKit.Repeat(line, cell + Between - 1), theme.BorderStyle);
            }

            rows.Add(axis);
        }

        for (int y = 0; y < texts.Max(t => t.Count); y++) rows.Add(Cells(i => y < texts[i].Count ? texts[i][y] : []));
        return rows;

        Row Cells(Func<int, Row> text)
        {
            var row = new Row();
            for (int i = 0; i < count; i++) row.Pad(i * (cell + Between)).Put(text(i));
            return row;
        }

        static LineKind KindOf(char line) => line switch { '━' => LineKind.Heavy, '═' => LineKind.Double, _ => LineKind.Light };
    }

    /// <summary>Less than six columns: only the texts.</summary>
    private List<Row> Bare(int width, UiTheme theme)
    {
        var rows = new List<Row>();
        foreach (Entry entry in _entries)
        {
            if (entry.Time.Length > 0) rows.AddRange(RowKit.Wrap(entry.Time, theme.MutedStyle, width));
            rows.AddRange(TextOf(entry, width, theme));
        }

        return rows;
    }
}

/// <summary>The look of a <see cref="Timeline"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record TimelineStyle
{
    /// <summary>The sign of an entry.</summary>
    public char Sign { get; init; } = '●';

    /// <summary>Another sign for the last entry, or null.</summary>
    public char? LastSign { get; init; }

    /// <summary>The line between two signs.</summary>
    public char Line { get; init; } = '│';

    /// <summary>An empty row between two entries.</summary>
    public bool Gap { get; init; } = true;

    /// <summary>The columns of the sign and the space behind it.</summary>
    internal int SignWidth => Quiet ? 0 : Branch ? 3 : 2 + (Wide ? 1 : 0);

    /// <summary>More space between sign and text.</summary>
    public bool Wide { get; init; }

    /// <summary>Every entry is a branch of the line, without a sign.</summary>
    public bool Branch { get; init; }

    /// <summary>One row for every entry, short details stand behind the title.</summary>
    public bool Inline { get; init; }

    /// <summary>The line stands in the middle, the texts left and right of it in turns.</summary>
    public bool Sides { get; init; }

    /// <summary>A frame around every entry, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>From left to right.</summary>
    public bool Horizontal { get; init; }

    /// <summary>Only times and texts, without line and signs.</summary>
    public bool Quiet { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Timeline"/>.</summary>
public static class TimelineStyles
{
    /// <summary>A thin line with a dot for every entry. The default.</summary>
    public static TimelineStyle Line { get; } = new();

    /// <summary>Empty circles on a dotted line. The last one is filled.</summary>
    public static TimelineStyle Hollow { get; } = new() { Sign = '○', LastSign = '●', Line = '┊' };

    /// <summary>Squares on a thick line.</summary>
    public static TimelineStyle Heavy { get; } = new() { Sign = '■', Line = '┃', Wide = true };

    /// <summary>One row for every entry.</summary>
    public static TimelineStyle Compact { get; } = new() { Line = '▎', Inline = true, Gap = false };

    /// <summary>A double line with a branch to every entry.</summary>
    public static TimelineStyle Double { get; } = new() { Line = '║', Branch = true };

    /// <summary>The line in the middle, texts left and right in turns.</summary>
    public static TimelineStyle Sides { get; } = new() { Sides = true };

    /// <summary>Every entry in a frame with its time.</summary>
    public static TimelineStyle Cards { get; } = new() { Frame = PaneStyles.Rounded, Gap = false };

    /// <summary>From left to right, below each other when the window is narrow.</summary>
    public static TimelineStyle Horizontal { get; } = new() { Horizontal = true };

    /// <summary>Only times and texts.</summary>
    public static TimelineStyle Quiet { get; } = new() { Quiet = true, Gap = false };

    /// <summary>ASCII characters only.</summary>
    public static TimelineStyle Ascii { get; } = new() { Sign = '*', Line = '|', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<TimelineStyle> All { get; } = [Line, Hollow, Heavy, Compact, Double, Sides, Cards, Horizontal, Quiet, Ascii];
}
