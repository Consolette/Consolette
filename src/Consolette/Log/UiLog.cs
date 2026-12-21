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
    DateTimeOffset Time, LogKind Kind, string Category, StyledLine Text, (string Name, object? Value)[] Values, Exception? Error)
{
    /// <summary>More values, that only a line for programs has.</summary>
    public (string Name, object? Value)[] Data { get; init; } = [];
}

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
        public volatile LogFile[] Files = [];
        public volatile HighlightRules? Highlight;
        public volatile int Widest = 8; // the longest category so far, so that the texts stand below each other
    }

    private readonly Settings _settings;
    private readonly string _category = string.Empty;
    private readonly (string Name, object? Value)[] _values = [], _data = [];

    internal UiLog(LogView? view = null) => _settings = new Settings { View = view };

    private UiLog(Settings settings, string category, (string Name, object? Value)[] values, (string Name, object? Value)[] data) =>
        (_settings, _category, _values, _data) = (settings, category, values, data);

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

    /// <summary>
    /// Writes every line at the end of a file too: <c>UI.Log.AlsoTo("app.log")</c>. The file gets all kinds of lines, also the ones that
    /// <see cref="Level"/> hides on the screen, or the ones from <paramref name="least"/> on. A file that ends with .json or .jsonl gets a
    /// line of JSON for every entry, every other one gets text. A folder that is missing is made.
    /// </summary>
    public UiLog AlsoTo(string file, LogKind least = LogKind.Debug, LogStyle? style = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(file);
        var added = new LogFile(file, least, style);
        lock (_settings)
        {
            // The same file again only changes how it is written.
            _settings.Files = [.. _settings.Files.Where(other => other.FilePath != added.FilePath), added];
        }

        return this;
    }

    /// <summary>True when a line of this kind is written. Ask before you collect something expensive for it.</summary>
    public bool Shows(LogKind kind)
    {
        if (kind >= _settings.Least) return true;
        foreach (LogFile file in _settings.Files)
        {
            if (kind >= file.Least) return true;
        }

        return false;
    }

    /// <summary>A log for one part of the program. Its name stands in every line.</summary>
    public UiLog From(string category) => new(_settings, category ?? string.Empty, _values, _data);

    /// <summary>A log that adds this value to every line, for example the number of an order.</summary>
    public UiLog With(string name, object? value) => new(_settings, _category, [.. _values, (name, value)], _data);

    /// <summary>
    /// A log that adds these values only to the lines that programs read, JSON and name=value: <c>UI.Log.WithData(("trace", id))</c>. People do
    /// not see them.
    /// </summary>
    public UiLog WithData(params ReadOnlySpan<(string Name, object? Value)> values) => new(_settings, _category, _values, [.. _data, .. values]);

    /// <summary>A log with the same name and values, but with a look and a level of its own.</summary>
    public UiLog Copy() => new(new Settings { Style = _settings.Style, Least = _settings.Least, View = _settings.View, Files = _settings.Files, Highlight = _settings.Highlight }, _category, _values, _data);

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
        var entry = new LogEntry(time, kind, _category, text.Highlight(_settings.Highlight), [.. _values, .. values], error) { Data = _data };
        int category = CharacterWidth.Width(_category);
        if (category > _settings.Widest) _settings.Widest = category;
        foreach (LogFile file in _settings.Files) WriteInto(file, entry);
        if (kind < _settings.Least) return;
        if (view is not null) view.Add(entry);
        else Print(output, entry);
    }

    private void Print(UiOutput output, LogEntry entry)
    {
        LogStyle style = UI.Plain && _settings.Style.Shape is not (LogShape.Fields or LogShape.Json) ? LogStyles.Columns : _settings.Style;
        bool wide = !output.IsInteractive; // a file has no width, so an entry stays in one row
        if (wide && style.Shape == LogShape.Json) output.WriteLine(style.Text(entry, _settings.Widest)); // a program reads it, so no colors and never cut
        else output.Print(new LogLines(style, entry, _settings.Widest, wide), wide);
    }

    private void WriteInto(LogFile file, LogEntry entry)
    {
        if (entry.Kind < file.Least || file.Write(entry, _settings.Widest) is not { } wrong) return;
        new UiLog(_settings, string.Empty, [], []).Warn($"The log file {file.FilePath} is not written: {wrong.Message}");
    }

    private sealed class LogLines(LogStyle style, LogEntry entry, int categoryWidth, bool wide) : UiBlock<LogLines>
    {
        private protected override bool IsAscii => style.Ascii;

        private protected override List<Row> Layout(int width, UiTheme theme) => style.Rows(entry, wide ? 0 : width, categoryWidth, theme);
    }
}
