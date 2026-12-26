using System.Buffers;
using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>How a <see cref="UiLog"/> shows the kind of a line.</summary>
public enum LogMark
{
    /// <summary>A short word: debug, info, ok, warn, error.</summary>
    Word,

    /// <summary>One letter: D I O W E.</summary>
    Letter,

    /// <summary>A sign such as ✓ or ✗.</summary>
    Sign,

    /// <summary>A word on a filled background.</summary>
    Pill,

    /// <summary>A colored bar in front of all rows of the entry.</summary>
    Bar,
}

/// <summary>How a line of a <see cref="UiLog"/> is built.</summary>
public enum LogShape
{
    /// <summary>Everything in one row.</summary>
    Line,

    /// <summary>Every value has a row of its own below the text.</summary>
    Details,

    /// <summary>Everything as name=value, for programs that read the log.</summary>
    Fields,

    /// <summary>Every line is JSON. Numbers stay numbers, and an error has its type, its message and its places.</summary>
    Json,
}

/// <summary>The look of a <see cref="UiLog"/>. Take a preset from <see cref="LogStyles"/> or change one with <c>with</c>.</summary>
public sealed record LogStyle
{
    /// <summary>How a line is built.</summary>
    public LogShape Shape { get; init; }

    /// <summary>How the kind of a line is shown.</summary>
    public LogMark Mark { get; init; }

    /// <summary>The format of the time, for example "HH:mm:ss.fff". Empty: no time.</summary>
    public string Time { get; init; } = "HH:mm:ss";

    /// <summary>The time stands on the right side.</summary>
    public bool TimeRight { get; init; }

    /// <summary>What stands before and behind the kind, for example "[" and "]".</summary>
    public (string Open, string Close) Around { get; init; } = (string.Empty, string.Empty);

    /// <summary>How many places of the program are shown for an error. 0: only what the error says.</summary>
    public int StackLines { get; init; } = 4;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    private static readonly string[] Words = ["debug", "info", "ok", "warn", "error"];
    private static readonly string[] Pills = [" DEBUG ", " INFO  ", "  OK   ", " WARN  ", " ERROR "];
    private static readonly string[] Signs = ["·", "i", "✓", "!", "✗"];

    private static Tone ToneOf(LogKind kind) => kind switch
    {
        LogKind.Info => Tone.Info,
        LogKind.Success => Tone.Success,
        LogKind.Warning => Tone.Warning,
        LogKind.Error => Tone.Error,
        _ => Tone.Muted,
    };

    /// <summary>The rows of an entry. A width of 0 means that there is no limit.</summary>
    internal List<Row> Rows(LogEntry entry, int width, int categoryWidth, UiTheme theme)
    {
        int kind = Math.Clamp((int)entry.Kind, 0, Words.Length - 1);
        UiStyle color = ToneOf(entry.Kind).Style(theme).Bold(false);
        if (Shape == LogShape.Fields) return Fields(entry, kind, width, color, theme);
        if (Shape == LogShape.Json)
        {
            Row line = JsonLine.Of(entry, Words[kind], Time, StackLines > 0, color, theme);
            return width > 0 ? JsonLine.Wrapped(line, width) : [line];
        }


        bool narrow = width is > 0 and < 40;
        string time = Time.Length == 0 || narrow ? string.Empty : entry.Time.ToString(Time, CultureInfo.InvariantCulture);
        var head = new Row();
        if (Mark == LogMark.Bar) head.Put("▌ ", color);
        if (time.Length > 0 && (!TimeRight || width == 0)) head.Put(time + "  ", theme.MutedStyle);
        head.Put(Around.Open, theme.MutedStyle);
        head = Mark switch
        {
            LogMark.Word => head.Put(Words[kind].PadRight(5), color),
            LogMark.Letter => head.Put(Words[kind][..1].ToUpperInvariant(), color.Bold()),
            LogMark.Sign => head.Put(Signs[kind], color),
            LogMark.Pill => head.Put(Pills[kind], entry.Kind == LogKind.Debug ? theme.MutedStyle.On(theme.Surface) : RowKit.Filled(ToneOf(entry.Kind).Color(theme)).Bold()),
            _ => head,
        };
        head.Put(Around.Close, theme.MutedStyle);
        if (Mark != LogMark.Bar) head.Put(Mark == LogMark.Word && Around.Close.Length == 0 ? "  " : " ", default);
        int indent = head.Columns(); // the next rows begin below the text
        if (entry.Category.Length > 0)
        {
            // Names stand below each other, but one long name must not push all texts to the right.
            bool column = Mark is LogMark.Word or LogMark.Pill && Around.Close.Length == 0 && !narrow;
            int room = column ? Math.Min(categoryWidth, 16) : 0;
            string category = RowKit.OneRow(entry.Category);
            head.Put(category + (column ? string.Empty : ":"), theme.AccentStyle.Bold(false));
            head.Put(RowKit.Space(Math.Max(room - CharacterWidth.Width(category), 0) + (column ? 2 : 1)), default);
            if (column && head.Columns() <= width * 2 / 5) indent = head.Columns();
        }

        Row text = entry.Text.Row(theme, entry.Kind switch
        {
            LogKind.Debug => theme.MutedStyle,
            LogKind.Error => theme.ErrorStyle,
            _ => theme.TextStyle,
        });
        if (text.Count > 0) text[^1] = text[^1] with { Text = text[^1].Text.TrimEnd('\r', '\n') }; // the end of the last line is no row of its own
        // The head and the text wrap together, so a long name of a part never leaves a small column for the text.
        Row all = new Row(head).Put(text);
        if (Shape == LogShape.Line)
        {
            foreach ((string name, object? value) in entry.Values)
                all.Put("  ", default).Put(RowKit.OneRow(name) + "=", theme.MutedStyle).Put(ValueText(value), theme.InfoStyle);
        }

        if (width > 0 && indent > width * 2 / 5) indent = Math.Min(2, width / 3);
        Row below = Mark == LogMark.Bar ? RowKit.Of("▌ ", color) : RowKit.Of(RowKit.Space(indent), default);
        List<Row> rows = Hang(all, below, width, right: TimeRight && width > 0 && time.Length > 0 ? time : string.Empty, theme);

        if (Shape == LogShape.Details)
        {
            string[] titles = Array.ConvertAll(entry.Values, v => RowKit.OneRow(v.Name));
            int names = titles.Select(CharacterWidth.Width).DefaultIfEmpty(0).Max();
            for (int i = 0; i < entry.Values.Length; i++)
            {
                Row row = new Row(below).Put(i == entry.Values.Length - 1 ? "└ " : "├ ", theme.BorderStyle)
                    .Put(RowKit.Of(titles[i], theme.MutedStyle).Pad(names + 2)).Put(RowKit.OneRow(RowKit.Text(entry.Values[i].Value)), theme.InfoStyle);
                rows.Add(width > 0 ? row.Cut(width) : row);
            }
        }

        if (entry.Error is not null)
        {
            foreach (Row row in ErrorRows(entry.Error, theme)) rows.AddRange(Hang(new Row(below).Put(row), below, width, string.Empty, theme));
        }

        return rows;
    }

    /// <summary>An entry as text for a file. What does not fit into one row is indented, so that every line at the left side is an entry.</summary>
    internal string Text(LogEntry entry, int categoryWidth)
    {
        var text = new StringBuilder();
        foreach (Row row in Rows(entry, 0, categoryWidth, ThemeManager.Current))
        {
            string line = RowKit.Clean(string.Concat(row.Select(part => part.Text))).TrimEnd().ReplaceLineEndings("\n    ");
            if (text.Length > 0) text.Append("\n    ").Append(line.AsSpan().TrimStart());
            else text.Append(line);
        }

        return text.ToString();
    }

    /// <summary>Wraps a row. The following rows begin with <paramref name="below"/>. With a width of 0 only a line break begins one.</summary>
    private static List<Row> Hang(Row all, Row below, int width, string right, UiTheme theme)
    {
        if (width <= 0) width = int.MaxValue;
        int indent = below.Columns(), room = width - indent;
        // The first row is as long as the others: the time on the right side keeps its column free.
        int rightWidth = right.Length > 0 && room >= right.Length + 20 ? right.Length + 2 : 0;
        if (all.Columns() <= width - rightWidth && !all.Any(s => s.Text.Contains('\n')))
            return [rightWidth > 0 ? all.Pad(width - right.Length).Put(right, theme.MutedStyle) : all];

        Row start = all.Take(0, indent), rest = all.Take(indent, all.Columns());
        List<Row> rows = TextLayout.Wrap(rest, Math.Max(1, room - rightWidth));
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i] = new Row(i == 0 ? start : below).Put(rows[i]);
            if (i == 0 && rightWidth > 0) rows[i].Pad(width - right.Length).Put(right, theme.MutedStyle);
        }

        return rows;
    }

    private List<Row> ErrorRows(Exception error, UiTheme theme)
    {
        var rows = new List<Row>();
        for (Exception? one = error; one is not null && rows.Count < 5; one = one.InnerException)
        {
            rows.Add(RowKit.Of(rows.Count > 0 ? Said("caused by") + " " : string.Empty, theme.MutedStyle)
                .Put(one.GetType().Name, theme.ErrorStyle).Put(": ", theme.MutedStyle).Put(RowKit.Clean(ErrorText.Of(one)), theme.TextStyle));
        }

        if (StackLines <= 0) return rows;
        // The lines of the program say more than the ones of .NET. When there are none, the first ones help.
        int shown = 0, all = 0;
        List<StackGroup> trace = StackGroup.Read(error.StackTrace);
        bool own = trace.Exists(group => group.Lines.Exists(line => line.IsOwn));
        foreach (StackGroup group in trace)
        {
            all += group.Lines.Count * (group.Again + 1);
            foreach (StackLine line in group.Lines)
            {
                if (shown >= StackLines || (own && !line.IsOwn)) continue;
                shown++;
                // Only the name of the file: the way to it is long and the same in every line.
                string file = line.File[(line.File.LastIndexOfAny(['/', '\\']) + 1)..];
                rows.Add(RowKit.Of(line.Type.Length == 0 ? line.Raw : $"at {line.FullName}({line.ShortParameters()})", theme.MutedStyle));
                if (file.Length > 0) rows[^1].Put(" in ", theme.MutedStyle).Put(line.Line > 0 ? $"{file}:{line.Line}" : file, theme.InfoStyle);
            }
        }

        if (all > shown) rows.Add(RowKit.Of(Said($"… {all - shown:N0} more"), theme.MutedStyle));
        return rows;
    }

    // ------------------------------------------------------------------ name=value

    private static readonly SearchValues<char> Special = SearchValues.Create(" \"=\r\n\t");

    /// <summary>A value that can be read again: in quotes when it has spaces or signs that would end it.</summary>
    private static string ValueText(object? value)
    {
        string text = RowKit.Clean(value switch { null => "null", bool yes => yes ? "yes" : "no", _ => RowKit.Text(value) });
        return text.Length > 0 && !text.AsSpan().ContainsAny(Special)
            ? text : "\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r\n", "\n").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
    }

    private List<Row> Fields(LogEntry entry, int kind, int width, UiStyle color, UiTheme theme)
    {
        var row = new Row();
        void Put(string name, string value, UiStyle style) =>
            row.Put(row.Count > 0 ? " " : string.Empty, default).Put(RowKit.OneRow(name) + "=", theme.MutedStyle).Put(value, style);

        if (Time.Length > 0) Put("time", entry.Time.ToString(Time, CultureInfo.InvariantCulture), theme.TextStyle);
        Put("level", Words[kind], color);
        if (entry.Category.Length > 0) Put("from", ValueText(entry.Category), theme.AccentStyle.Bold(false));
        Put("text", ValueText(entry.Text.PlainText), entry.Kind == LogKind.Error ? theme.ErrorStyle : theme.TextStyle);
        foreach ((string name, object? value) in entry.Values) Put(name, ValueText(value), theme.InfoStyle);
        foreach ((string name, object? value) in entry.Data) Put(name, ValueText(value), theme.InfoStyle);
        if (entry.Error is { } error) Put("error", ValueText($"{error.GetType().Name}: {ErrorText.Of(error)}"), theme.ErrorStyle);
        return Hang(row, [], width, string.Empty, theme);
    }
}

/// <summary>Built-in looks for a <see cref="UiLog"/> and a <see cref="LogView"/>.</summary>
public static class LogStyles
{
    /// <summary>The default: time, kind, part of the program and text below each other.</summary>
    public static LogStyle Columns { get; } = new();

    /// <summary>Only a sign and the text, for programs that people use.</summary>
    public static LogStyle Signs { get; } = new() { Mark = LogMark.Sign, Time = string.Empty };

    /// <summary>The kind on a filled background.</summary>
    public static LogStyle Pills { get; } = new() { Mark = LogMark.Pill, Time = "HH:mm:ss" };

    /// <summary>A colored bar on the left, the time on the right.</summary>
    public static LogStyle Side { get; } = new() { Mark = LogMark.Bar, TimeRight = true };

    /// <summary>Short: one letter for the kind, the time without seconds.</summary>
    public static LogStyle Short { get; } = new() { Mark = LogMark.Letter, Time = "HH:mm", StackLines = 0 };

    /// <summary>Every value has a row of its own.</summary>
    public static LogStyle Details { get; } = new() { Mark = LogMark.Sign, Shape = LogShape.Details, Time = "HH:mm:ss.fff" };

    /// <summary>Everything as name=value, for programs that read the log.</summary>
    public static LogStyle Fields { get; } = new() { Shape = LogShape.Fields, Time = "yyyy-MM-ddTHH:mm:ss", StackLines = 0 };

    /// <summary>Every line is JSON, for programs that collect logs. A pipe gets each entry in one row, however long it is.</summary>
    public static LogStyle Json { get; } = new() { Shape = LogShape.Json, Time = "yyyy-MM-ddTHH:mm:ss.fffK" };

    /// <summary>ASCII characters only.</summary>
    public static LogStyle Ascii { get; } = new() { Around = ("[", "]"), Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<LogStyle> All { get; } = [Columns, Signs, Pills, Side, Short, Details, Fields, Json, Ascii];
}
