namespace Consolette;

/// <summary>
/// An error the way a person wants to read it: first the message, then the lines of your own code, and the errors that
/// caused it as a tree. Lines of .NET itself are folded. <c>new ExceptionView(error)</c> or <c>UI.Error(error)</c>.
/// </summary>
public sealed class ExceptionView : UiBlock<ExceptionView>
{
    private const int MostErrors = 30;

    private readonly Exception _error;
    private readonly List<string> _hidden = [];
    private readonly Dictionary<Exception, List<StackGroup>> _traces = new(ReferenceEqualityComparer.Instance); // read once, not for every picture
    private readonly Dictionary<string, string?> _files = [];
    private ExceptionStyle _style { get => UI.Plain ? ExceptionStyles.Clean : field; set; } = ExceptionStyles.Clean;
    private bool _full;
    private int _around = -1;

    /// <summary>Shows an error with everything that caused it.</summary>
    public ExceptionView(Exception error) => _error = error ?? throw new ArgumentNullException(nameof(error));

    /// <summary>Shows every line, whole paths and the names with their namespaces. Lines that repeat are still shown only once.</summary>
    public ExceptionView Full(bool full = true)
    {
        _full = full;
        return this;
    }

    /// <summary>
    /// Shows the code around the line where the error happened. The file must be on this computer, so it is good for
    /// development and changes nothing for your users.
    /// </summary>
    public ExceptionView Code(int linesAround = 2)
    {
        _around = Math.Max(0, linesAround);
        return this;
    }

    /// <summary>
    /// Folds the lines of these namespaces or types too, as it is with .NET itself: <c>.Hide("Dapper", "Shop.Generated")</c>.
    /// </summary>
    public ExceptionView Hide(params ReadOnlySpan<string> namespaces)
    {
        foreach (string name in namespaces)
        {
            if (name?.TrimEnd('.', '*') is { Length: > 0 } start) _hidden.Add(start);
        }

        return this;
    }

    /// <summary>Applies a preset from <see cref="ExceptionStyles"/>.</summary>
    public ExceptionView Style(ExceptionStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool DrawsTitle => _style.Frame is not null;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => CodeText.Fit(width, room => Arrange(room, theme));

    private List<Row> Arrange(int width, UiTheme theme)
    {
        PaneStyle? frame = width < 16 ? null : _style.Frame;
        char? bar = width < 10 ? null : _style.Bar;
        int inner = width - (frame is not null ? 4 : bar is not null ? 2 : 0);
        int left = MostErrors;
        List<Row> rows = _style.OneLine ? Short(_error, inner, theme) : Error(_error, inner, theme, ref left, typeInFrame: frame is not null && TitleText.Length == 0);
        if (frame is not null)
        {
            Row title = TitleText.Length > 0 ? TitleRow(theme, theme.ErrorStyle.Bold()) : RowKit.Of(TypeOf(_error), theme.ErrorStyle.Bold());
            int needed = Math.Max(RowKit.Widest(rows) + 4, title.Columns() + 6);
            return RowKit.Frame(rows, Math.Min(width, needed), frame, theme.ErrorStyle, theme, title);
        }

        return bar is { } line ? [.. rows.Select(row => RowKit.Of(line + " ", theme.ErrorStyle).Put(row))] : rows;
    }

    // ------------------------------------------------------------------ parts

    /// <summary>The stack trace. .NET builds its text anew every time, so it is kept.</summary>
    private List<StackGroup> Trace(Exception error)
    {
        lock (_traces)
        {
            if (!_traces.TryGetValue(error, out List<StackGroup>? groups)) _traces[error] = groups = StackGroup.Read(error.StackTrace);
            return groups;
        }
    }

    private StackPlaces Chooser(UiTheme theme) => new(CodeText.Dots(theme, _style.Ascii), _full, _hidden);

    /// <summary>The text of a source file, or null when it cannot be read.</summary>
    private string? Read(string file)
    {
        lock (_files)
        {
            if (_files.TryGetValue(file, out string? text)) return text;
            try
            {
                text = File.Exists(file) && new FileInfo(file).Length <= 5_000_000 ? File.ReadAllText(file) : null;
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
            {
                text = null; // an error while showing an error helps nobody
            }

            return _files[file] = text;
        }
    }

    private string TypeOf(Exception error) => _full ? error.GetType().ToString() : TypeNames.Of(error.GetType());

    /// <summary>The errors that caused this one. An error of several tasks has more than one.</summary>
    private static Exception[] Causes(Exception error) =>
        error is AggregateException many ? [.. many.InnerExceptions] : error.InnerException is { } one ? [one] : [];

    /// <summary>The message. An error of several tasks repeats all the others in it, these are left out.</summary>
    private static string Message(Exception error)
    {
        string text = CodeText.Clean(error.Message).Trim();
        if (error is AggregateException { InnerExceptions: { Count: > 0 } inner } && text.IndexOf($" ({inner[0].Message}", StringComparison.Ordinal) is > 0 and var end) text = text[..end];
        return text.Length > 0 ? text : TypeNames.Of(error.GetType());
    }

    private List<Row> Error(Exception error, int width, UiTheme theme, ref int left, bool typeInFrame = false)
    {
        CodePaint paint = CodePaint.For(theme);
        UiStyle red = theme.ErrorStyle;
        var rows = new List<Row>();
        List<StackGroup> trace = Trace(error);
        if (_style.Steps) rows.AddRange(Steps(trace, width, theme, paint));

        // The message, with the type before, behind or below it.
        string type = TypeOf(error);
        if (_style.Label && !typeInFrame) rows.Add(RowKit.Of($" {RowKit.Shorten(type, Math.Max(1, width - 2))} ", RowKit.Filled(theme.Error).Bold()));
        string lead = width < 12 || _style.Label || UI.Plain ? string.Empty : "✗ ";
        List<Row> message = RowKit.Wrap(UI.Plain ? "error: " + Message(error) : Message(error), red.Bold(), Math.Max(1, width - lead.Length));
        for (int i = 0; i < message.Count; i++) rows.Add(RowKit.Of(i == 0 ? lead : RowKit.Space(lead.Length), red.Bold()).Put(message[i]));
        if (!_style.Label && !typeInFrame) rows.AddRange(RowKit.Wrap(type, paint[CodePart.Type], Math.Max(1, width - lead.Length)).Select(row => RowKit.Of(RowKit.Space(lead.Length), default).Put(row)));

        string indent = RowKit.Space(lead.Length);
        int room = Math.Max(1, width - indent.Length);
        if (_around >= 0 && Source(trace, room, theme) is { } source)
        {
            rows.Add([]);
            rows.AddRange(source.Select(row => RowKit.Of(indent, default).Put(row)));
        }

        if (!_style.Steps && Places(trace, room, theme, paint) is { Count: > 0 } places)
        {
            rows.Add([]);
            rows.AddRange(places.Select(row => RowKit.Of(indent, default).Put(row)));
        }

        if (_full && error.Data.Count > 0)
        {
            rows.Add([]);
            foreach (System.Collections.DictionaryEntry entry in error.Data)
                rows.AddRange(RowKit.Wrap($"{RowKit.Text(entry.Key)}: {RowKit.Text(entry.Value)}", theme.MutedStyle, room).Select(row => RowKit.Of(indent, default).Put(row)));
        }

        Exception[] causes = Causes(error);
        for (int i = 0; i < causes.Length; i++)
        {
            rows.Add(RowKit.Of(indent + "│", theme.BorderStyle));
            if (--left <= 0 || width < 8)
            {
                rows.Add(RowKit.Of(indent + "╰─ ", theme.BorderStyle).Put($"{CodeText.Dots(theme, _style.Ascii)} {causes.Length - i} more", theme.MutedStyle));
                break;
            }

            bool last = i == causes.Length - 1;
            List<Row> inner = Error(causes[i], Math.Max(1, room - 3), theme, ref left);
            for (int r = 0; r < inner.Count; r++)
                rows.Add(RowKit.Of(indent + (r == 0 ? last ? "╰─ " : "├─ " : last ? "   " : "│  "), theme.BorderStyle).Put(inner[r]));
        }

        return rows;
    }

    // ------------------------------------------------------------------ the lines of the stack trace

    /// <summary>The places in the code. Lines of .NET between your own ones become one row that counts them.</summary>
    private List<Row> Places(List<StackGroup> trace, int width, UiTheme theme, CodePaint paint)
    {
        StackPlaces chooser = Chooser(theme);
        var shown = new List<(Row Method, Row Place)>();
        foreach ((StackLine line, string? note, _) in chooser.Choose(trace))
            shown.Add(note is not null ? (RowKit.Of(note, theme.MutedStyle).Cut(width), []) : (Method(line, chooser.IsQuiet(line), theme, paint, width), Place(line, chooser.IsQuiet(line), theme)));
        if (shown.Count == 0) return [];

        // Method on the left, file on the right. When this is too wide, the file moves below the method.
        int left = shown.Max(row => row.Place.Count == 0 ? 0 : row.Method.Columns()), right = shown.Max(row => row.Place.Columns());
        bool beside = left + right + 2 <= width;
        var rows = new List<Row>();
        foreach ((Row method, Row place) in shown)
        {
            if (place.Count == 0) rows.Add(method);
            else if (beside) rows.Add(new Row().Put(method).Pad(left + 2).Put(place));
            else
            {
                rows.Add(method);
                foreach (var (part, _, _) in CodeText.Wrap(place, Math.Max(1, width - 2), theme.MutedStyle)) rows.Add(RowKit.Of(width > 8 ? "  " : "", default).Put(part));
            }
        }

        return rows;
    }

    private Row Method(StackLine line, bool quiet, UiTheme theme, CodePaint paint, int width)
    {
        if (line.Type.Length == 0 && line.Parameters.Length == 0 && line.File.Length == 0) return RowKit.Of(line.Method, theme.MutedStyle).Cut(width);
        UiStyle type = quiet ? theme.MutedStyle : paint[CodePart.Type], method = quiet ? theme.MutedStyle : paint[CodePart.Function].Bold(), rest = theme.MutedStyle;
        var row = new Row();
        if (_full && line.Space.Length > 0) row.Put(line.Space + ".", rest);
        if (!line.Method.StartsWith("new ", StringComparison.Ordinal) && line.Type.Length > 0) row.Put(line.Type, type).Put(".", rest);
        row.Put(line.Method, method);
        string parameters = line.ShortParameters();
        if (row.Columns() + CharacterWidth.Width(parameters) + 2 > width) parameters = CodeText.Dots(theme, _style.Ascii);
        return row.Put("(" + parameters + ")", rest).Cut(width);
    }

    /// <summary>
    /// The file and the line. A click opens the file. Nobody looks here if the file exists: a stack trace can name a slow
    /// network drive, and drawing must never wait for one.
    /// </summary>
    private Row Place(StackLine line, bool quiet, UiTheme theme)
    {
        if (line.File.Length == 0) return [];
        UiStyle style = quiet ? theme.MutedStyle : theme.InfoStyle;
        if (Path.IsPathFullyQualified(line.File) && !line.File.StartsWith("/_/", StringComparison.Ordinal) && Uri.TryCreate(line.File, UriKind.Absolute, out Uri? address)) style = style.Link(address.AbsoluteUri);
        string file = _full ? line.File : ShortPath(line.File);
        return RowKit.Of(line.Line > 0 ? $"{file}:{line.Line}" : file, style);
    }

    /// <summary>The path from the current folder, or the file with the folder that it is in.</summary>
    private static string ShortPath(string path)
    {
        string here = Environment.CurrentDirectory;
        if (here.Length > 1 && path.StartsWith(here, StringComparison.Ordinal) && path.Length > here.Length + 1 && path[here.Length] is '/' or '\\') return path[(here.Length + 1)..];
        int last = path.LastIndexOfAny(['/', '\\']);
        int before = last > 0 ? path.LastIndexOfAny(['/', '\\'], last - 1) : -1;
        return before >= 0 ? path[(before + 1)..] : path;
    }

    /// <summary>The code around the first own line whose file can be read, or null.</summary>
    private List<Row>? Source(List<StackGroup> trace, int width, UiTheme theme)
    {
        StackPlaces chooser = Chooser(theme);
        foreach (StackGroup group in trace)
        {
            foreach (StackLine line in group.Lines)
            {
                if (line.File.Length == 0 || line.Line < 1 || chooser.IsQuiet(line)) continue;
                if (Read(line.File) is not { } text) continue;
                return new CodeBlock(text, Path.GetFileName(line.File)).Style(CodeStyles.Numbered with { Ascii = _style.Ascii })
                    .Only(line.Line - _around, line.Line + _around).Highlight(line.Line).RowsFor(width);
            }
        }

        return null;
    }

    /// <summary>The way of the program from the first call down to the error, one step below the other.</summary>
    private List<Row> Steps(List<StackGroup> trace, int width, UiTheme theme, CodePaint paint)
    {
        StackPlaces chooser = Chooser(theme);
        var rows = new List<Row>();
        foreach ((StackLine line, string? note, _) in chooser.Choose(trace, fromStart: true))
        {
            if (note is not null)
            {
                rows.Add(RowKit.Of("┊ ", theme.BorderStyle).Put(note, theme.MutedStyle).Cut(width));
                rows.Add(RowKit.Of("│", theme.BorderStyle));
                continue;
            }

            Row place = Place(line, chooser.IsQuiet(line), theme), method = Method(line, chooser.IsQuiet(line), theme, paint, Math.Max(1, width - 2));
            bool beside = method.Columns() + place.Columns() + 4 <= width;
            rows.Add(RowKit.Of("○ ", theme.AccentStyle).Put(method).Put(beside && place.Count > 0 ? "  " : "", default).Put(beside ? place : []));
            if (!beside && place.Count > 0) rows.Add(RowKit.Of("│ ", theme.BorderStyle).Put(place));
            rows.Add(RowKit.Of("│", theme.BorderStyle));
        }

        return rows;
    }

    /// <summary>The first own line that has a file.</summary>
    private StackLine? Origin(Exception error, UiTheme theme)
    {
        StackPlaces chooser = Chooser(theme);
        foreach (StackGroup group in Trace(error))
        {
            foreach (StackLine line in group.Lines)
            {
                if (line.File.Length > 0 && !chooser.IsQuiet(line)) return line;
            }
        }

        return null;
    }

    /// <summary>One row for every error: message, type and place.</summary>
    private List<Row> Short(Exception error, int width, UiTheme theme)
    {
        CodePaint paint = CodePaint.For(theme);
        var rows = new List<Row>();
        int left = MostErrors;
        Add(error, 0);
        return rows;

        void Add(Exception one, int level)
        {
            if (left-- <= 0) return;
            string indent = level == 0 ? "✗ " : RowKit.Space(Math.Min(level * 2, width / 3)) + "╰ ";
            Row row = RowKit.Of(Message(one), level == 0 ? theme.ErrorStyle.Bold() : theme.ErrorStyle).Put("  ", default).Put(TypeOf(one), paint[CodePart.Type]);
            if (Origin(one, theme) is { } place) row.Put("  ", default).Put(Place(place, quiet: false, theme));
            List<Row> parts = TextLayout.Wrap(row, Math.Max(1, width - indent.Length));
            for (int i = 0; i < parts.Count; i++)
                rows.Add(RowKit.Of(i == 0 ? indent : RowKit.Space(indent.Length), level == 0 ? theme.ErrorStyle.Bold() : theme.BorderStyle).Put(parts[i]));
            foreach (Exception cause in Causes(one)) Add(cause, level + 1);
        }
    }
}

/// <summary>The look of an <see cref="ExceptionView"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record ExceptionStyle
{
    /// <summary>A frame around the error, with the type as its title, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>A bar on the left side, or null.</summary>
    public char? Bar { get; init; }

    /// <summary>The type of the error stands above the message, on a filled background.</summary>
    public bool Label { get; init; }

    /// <summary>The way of the program from its start down to the error.</summary>
    public bool Steps { get; init; }

    /// <summary>One row for every error.</summary>
    public bool OneLine { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for an <see cref="ExceptionView"/>.</summary>
public static class ExceptionStyles
{
    /// <summary>Message, type and places. The default.</summary>
    public static ExceptionStyle Clean { get; } = new();

    /// <summary>A rounded frame in the color of errors.</summary>
    public static ExceptionStyle Pane { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>A bar on the left.</summary>
    public static ExceptionStyle Bar { get; } = new() { Bar = '┃' };

    /// <summary>The type as a filled label above the message.</summary>
    public static ExceptionStyle Label { get; } = new() { Label = true };

    /// <summary>The way of the program from its start down to the error.</summary>
    public static ExceptionStyle Steps { get; } = new() { Steps = true };

    /// <summary>One row for every error, for logs.</summary>
    public static ExceptionStyle OneLine { get; } = new() { OneLine = true };

    /// <summary>ASCII characters only.</summary>
    public static ExceptionStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<ExceptionStyle> All { get; } = [Clean, Pane, Bar, Label, Steps, OneLine, Ascii];
}
