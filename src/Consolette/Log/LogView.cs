namespace Consolette;

/// <summary>
/// The last lines of a log as a component, for a live screen: put it into a pane or a grid and write with
/// <see cref="Log"/>. It can be written from any thread.
/// </summary>
/// <param name="rows">How many rows it has at most.</param>
/// <param name="clock">Another clock, for tests. Without it the real time counts.</param>
public sealed class LogView(int rows = 8, TimeProvider? clock = null) : UiBlock<LogView>
{
    private readonly int _rows = Math.Max(1, rows);
    private readonly Queue<LogEntry> _entries = [];
    private readonly Lock _lock = new();
    private LogStyle _style { get => UI.Plain ? LogStyles.Columns : field; set; } = LogStyles.Columns;
    private int _widest = 8;
    private bool _fills;
    private HighlightRules? _highlight;
    private UiLog? _log;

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
            _entries.Enqueue(entry);
            if (_entries.Count > _rows) _entries.Dequeue(); // every line needs at least one row
            _widest = Math.Max(_widest, CharacterWidth.Width(entry.Category));
        }

        return this;
    }

    /// <summary>Takes all lines away.</summary>
    public LogView Clear()
    {
        lock (_lock) _entries.Clear();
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

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        LogEntry[] entries;
        int widest;
        lock (_lock) (entries, widest) = ([.. _entries], _widest);

        // From the last line up, until there is no room for more.
        var parts = new List<List<Row>>();
        int count = 0;
        for (int i = entries.Length - 1; i >= 0 && count < _rows; i--)
        {
            List<Row> own = _style.Rows(entries[i] with { Text = entries[i].Text.Highlight(_highlight) }, width, widest, theme);
            // Of a line that does not fit completely the first rows say the most.
            if (count + own.Count > _rows) own = parts.Count == 0 ? own[.._rows] : [];
            if (own.Count == 0) break;
            parts.Add(own);
            count += own.Count;
        }

        parts.Reverse();
        List<Row> rows = [.. parts.SelectMany(p => p)];
        if (rows.Count == 0 && !_fills) return [RowKit.Of("no lines yet", theme.MutedStyle)];
        while (_fills && rows.Count < _rows) rows.Add([]);
        if (_fills) rows[0] = rows[0].Pad(width);
        return rows;
    }
}
