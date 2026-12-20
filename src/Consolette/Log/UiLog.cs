namespace Consolette;

/// <summary>How important a line of a log is.</summary>
public enum LogKind
{
    /// <summary>Only for the people who write the program.</summary>
    Debug,

    /// <summary>Something normal happened.</summary>
    Info,

    /// <summary>Something went well.</summary>
    Success,

    /// <summary>Something needs attention.</summary>
    Warning,

    /// <summary>Something went wrong.</summary>
    Error,
}

/// <summary>One line of a log.</summary>
internal sealed record LogEntry(
    DateTimeOffset Time, LogKind Kind, string Category, StyledLine Text, (string Name, object? Value)[] Values, Exception? Error);

/// <summary>
/// A small log for the console: <c>UI.Log.Warn("Disk is almost full", ("free", "2 GB"))</c>. A plain text is written
/// as it is. In a text with values, <c>$"&lt;b&gt;{name}&lt;/&gt; came back"</c>, tags give colors, and the values are never
/// read as tags. It can be used from any thread.
/// </summary>
public sealed class UiLog
{
    /// <summary>What a log and everything that comes from it have in common.</summary>
    private sealed class Settings
    {
        private volatile LogStyle? _style;

        public LogStyle Style { get => _style ?? LogStyles.Columns; set => _style = value; }

        public volatile LogKind Least = LogKind.Debug;
        public volatile LogView? View;
        public volatile HighlightRules? Highlight;
        public volatile int Widest = 8; // the longest category so far, so that the texts stand below each other
    }

    private readonly Settings _settings;
    private readonly string _category = string.Empty;
    private readonly (string Name, object? Value)[] _values = [];

    internal UiLog(LogView? view = null) => _settings = new Settings { View = view };

    private UiLog(Settings settings, string category, (string Name, object? Value)[] values) =>
        (_settings, _category, _values) = (settings, category, values);

    // ------------------------------------------------------------------ settings

    /// <summary>Applies a look from <see cref="LogStyles"/>, also for the logs that came from this one.</summary>
    public UiLog Style(LogStyle style)
    {
        _settings.Style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Writes only lines that are at least this important.</summary>
    public UiLog Level(LogKind least)
    {
        _settings.Least = least;
        return this;
    }

    /// <summary>Colors the values in the texts: numbers, addresses, paths, dates and more. See <see cref="StyledLine.Highlight()"/>.</summary>
    public UiLog Highlight(bool highlight = true)
    {
        _settings.Highlight = (_settings.Highlight ?? HighlightRules.None).WithValues(highlight);
        return this;
    }

    /// <summary>Gives a word a color in every line: <c>UI.Log.Highlight("timeout", Tone.Error)</c>.</summary>
    public UiLog Highlight(string word, Tone tone = Tone.Accent)
    {
        _settings.Highlight = (_settings.Highlight ?? HighlightRules.None).With(word, tone, default);
        return this;
    }

    /// <summary>True when a line of this kind is written. Ask before you collect something expensive for it.</summary>
    public bool Shows(LogKind kind) => kind >= _settings.Least;

    /// <summary>A log for one part of the program. Its name stands in every line.</summary>
    public UiLog From(string category) => new(_settings, category ?? string.Empty, _values);

    /// <summary>A log that adds this value to every line, for example the number of an order.</summary>
    public UiLog With(string name, object? value) => new(_settings, _category, [.. _values, (name, value)]);

    /// <summary>A log with the same name and values, but with a look and a level of its own.</summary>
    public UiLog Copy() => new(new Settings { Style = _settings.Style, Least = _settings.Least, View = _settings.View, Highlight = _settings.Highlight }, _category, _values);

    /// <summary>
    /// Sends the lines into a <see cref="LogView"/> until the result is disposed, for example while a live screen
    /// stands on the terminal.
    /// </summary>
    public IDisposable Into(LogView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        LogView? before = _settings.View;
        _settings.View = view;
        return new Back(_settings, before);
    }

    private sealed class Back(Settings settings, LogView? before) : IDisposable
    {
        public void Dispose() => settings.View = before;
    }

    // ------------------------------------------------------------------ lines

    /// <summary>Writes something for the people who write the program.</summary>
    public void Debug(string text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Debug, text, null, values);

    /// <summary>Writes something for the people who write the program, with tags.</summary>
    public void Debug(MarkupText text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Debug, UI.Markup(text), null, values);

    /// <summary>Writes that something normal happened.</summary>
    public void Info(string text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Info, text, null, values);

    /// <summary>Writes that something normal happened, with tags.</summary>
    public void Info(MarkupText text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Info, UI.Markup(text), null, values);

    /// <summary>Writes that something went well.</summary>
    public void Ok(string text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Success, text, null, values);

    /// <summary>Writes that something went well, with tags.</summary>
    public void Ok(MarkupText text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Success, UI.Markup(text), null, values);

    /// <summary>Writes that something needs attention.</summary>
    public void Warn(string text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Warning, text, null, values);

    /// <summary>Writes that something needs attention, with tags.</summary>
    public void Warn(MarkupText text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Warning, UI.Markup(text), null, values);

    /// <summary>Writes that something needs attention, with the error below it.</summary>
    public void Warn(string text, Exception error, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Warning, text, error, values);

    /// <summary>Writes that something went wrong.</summary>
    public void Error(string text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Error, text, null, values);

    /// <summary>Writes that something went wrong, with tags.</summary>
    public void Error(MarkupText text, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Error, UI.Markup(text), null, values);

    /// <summary>Writes that something went wrong, with the error below it.</summary>
    public void Error(string text, Exception error, params ReadOnlySpan<(string Name, object? Value)> values) => Write(LogKind.Error, text, error, values);

    /// <summary>Writes a line of any kind. Use it to connect another log with this one.</summary>
    public void Write(LogKind kind, StyledLine text, Exception? error = null, params ReadOnlySpan<(string Name, object? Value)> values)
    {
        if (!Shows(kind)) return;
        UiOutput output = UI.Output;
        LogView? view = _settings.View;
        DateTimeOffset time = (view?.Clock ?? output.Clock).GetLocalNow();
        var entry = new LogEntry(time, kind, _category, text.Highlight(_settings.Highlight), [.. _values, .. values], error);
        if (view is not null)
        {
            view.Add(entry);
            return;
        }

        int category = CharacterWidth.Width(_category);
        if (category > _settings.Widest) _settings.Widest = category;
        bool wide = !output.IsInteractive; // a file has no width, so a long line stays in one row
        output.Print(new LogLines(UI.Plain && _settings.Style.Shape != LogShape.Fields ? LogStyles.Columns : _settings.Style, entry, _settings.Widest, wide), wide);
    }

    private sealed class LogLines(LogStyle style, LogEntry entry, int categoryWidth, bool wide) : UiBlock<LogLines>
    {
        private protected override bool IsAscii => style.Ascii;

        private protected override List<Row> Layout(int width, UiTheme theme) => style.Rows(entry, wide ? 0 : width, categoryWidth, theme);
    }
}
