namespace Consolette;

/// <summary>
/// The last lines of a log as a component, for a live screen: put it into a pane or a grid and write with
/// <see cref="Log"/>. It can be written from any thread. In an area of a window it shows as many lines as the area has rows, and
/// <c>view.Scroll()</c> lets the user go up to the older ones: the last 10,000 lines are kept.
/// </summary>
/// <param name="rows">How many rows it shows at most. Without a number it takes the height of its area, and it has 8 rows when it stands alone.</param>
/// <param name="clock">Another clock, for tests. Without it the real time counts.</param>
public sealed partial class LogView(int rows = 0, TimeProvider? clock = null) : UiBlock<LogView>
{
    private const int Alone = 8, Kept = 10_000;

    private readonly int _rows = rows == 0 ? 0 : Math.Max(1, rows);
    private readonly List<LogEntry> _entries = [];
    private int _dropped; // the number of older entries that are not there any more
    private readonly Lock _lock = new();
    private LogStyle _style { get => UI.Plain ? LogStyles.Columns : field; set; } = LogStyles.Columns;
    private int _widest = 8;
    private bool _fills;
    private HighlightRules? _highlight;
    private UiLog? _log;
    private UiScreen? _screen;

    internal TimeProvider? Clock { get; } = clock;

    /// <summary>The log that writes into this view.</summary>
    public UiLog Log => _log ??= new UiLog(this);

    /// <summary>Adds a line by hand. Without a time it is the time of now.</summary>
    public LogView Add(LogKind kind, StyledLine text, DateTime? time = null, string from = "", params ReadOnlySpan<(string Name, object? Value)> values)
    {
        DateTimeOffset at = time is { } given
            ? new DateTimeOffset(DateTime.SpecifyKind(given, DateTimeKind.Unspecified), TimeSpan.Zero)
            : (Clock ?? UI.Output.Clock).GetLocalNow();
        return Add(new LogEntry(at, kind, from ?? string.Empty, text, values.ToArray(), null));
    }

    internal LogView Add(LogEntry entry)
    {
        lock (_lock)
        {
            _entries.Add(entry);
            int most = Math.Max(Kept, _rows); // every line needs at least one row
            if (_entries.Count >= most + most / 10) Drop(_entries.Count - most); // many at once, because all others move up
            _widest = Math.Max(_widest, CharacterWidth.Width(entry.Category));
        }

        _screen?.Wake();
        return this;
    }

    private void Drop(int count)
    {
        _entries.RemoveRange(0, count);
        _dropped += count;
    }

    /// <summary>Takes all lines away.</summary>
    public LogView Clear()
    {
        lock (_lock) Drop(_entries.Count);
        _screen?.Wake();
        return this;
    }

    /// <summary>Applies a look from <see cref="LogStyles"/>.</summary>
    public LogView Style(LogStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Colors the values in the texts: numbers, addresses, paths, dates and more. See <see cref="StyledLine.Highlight()"/>.</summary>
    public LogView Highlight(bool highlight = true)
    {
        _highlight = (_highlight ?? HighlightRules.None).WithValues(highlight);
        return this;
    }

    /// <summary>Gives a word a color in every line: <c>.Highlight("timeout", Tone.Error)</c>.</summary>
    public LogView Highlight(string word, Tone tone = Tone.Accent)
    {
        _highlight = (_highlight ?? HighlightRules.None).With(word, tone, default);
        return this;
    }

    /// <summary>Always uses all its rows and columns, so that nothing around it moves while the lines come.</summary>
    public LogView Fill(bool fill = true)
    {
        _fills = fill;
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    // In an area it takes the room that the others leave. Between the lines of a program it has only a few rows.
    internal override bool WantsHeight => !LiveArea.IsAsking;

    private protected override List<Row> Layout(int width, UiTheme theme) => Last(width, _rows > 0 ? _rows : Alone, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme) => Last(width, _rows > 0 ? Math.Min(_rows, height) : height, theme);

    /// <summary>The newest lines that fit into this height.</summary>
    private List<Row> Last(int width, int height, UiTheme theme)
    {
        _screen = UiScreen.Drawing;
        List<LogEntry> entries;
        int widest;
        lock (_lock) // an entry has at least one row
        {
            int most = Math.Min(height, _entries.Count);
            (entries, widest) = (_entries.GetRange(_entries.Count - most, most), _widest);
        }

        // From the last line up, until there is no room for more.
        var parts = new List<List<Row>>();
        int count = 0;
        for (int i = entries.Count - 1; i >= 0 && count < height; i--)
        {
            List<Row> own = RowsOf(entries[i], width, widest, theme);
            // Of a line that does not fit completely the first rows say the most.
            if (count + own.Count > height) own = parts.Count == 0 ? own[..height] : [];
            if (own.Count == 0) break;
            parts.Add(own);
            count += own.Count;
        }

        parts.Reverse();
        List<Row> rows = [.. parts.SelectMany(p => p)];
        if (rows.Count == 0 && !_fills) return [RowKit.Of(Said("no lines yet"), theme.MutedStyle)];
        while (_fills && rows.Count < height) rows.Add([]);
        if (_fills) rows[0] = rows[0].Pad(width);
        return rows;
    }

    private List<Row> RowsOf(LogEntry entry, int width, int widest, UiTheme theme) =>
        _style.Rows(_highlight is null ? entry : entry with { Text = entry.Text.Highlight(_highlight) }, width, widest, theme);
}
