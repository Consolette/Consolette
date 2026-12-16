namespace Consolette;

/// <summary>
/// Program code in colors: <c>new CodeBlock(code, "csharp").Title("Program.cs").LineNumbers().Highlight(3, 5)</c>.
/// A language that is not known is shown as plain text.
/// </summary>
public sealed class CodeBlock : UiBlock<CodeBlock>
{
    private readonly string _code;
    private readonly CodeLanguage.Kind _language;
    private readonly string _languageName;
    private readonly HashSet<int> _marked = [];
    private readonly List<(int Line, int Column, string Text, Tone Tone)> _notes = [];
    private CodeStyle _style { get => UI.Plain ? CodeStyles.Plain : field; set; } = CodeStyles.Pane;
    private (CodePaint Paint, List<Row> Rows)? _drawn;
    private int _first = 1, _skip, _take = int.MaxValue;
    private bool? _numbers;
    private bool _cut;

    /// <summary>
    /// Code in a language such as "csharp", "json" or "bash". A file name such as "Program.cs" works too.
    /// Without a language it is plain text.
    /// </summary>
    public CodeBlock(string code, string language = "")
    {
        _code = CodeText.Clean(code);
        _language = CodeLanguage.Find(language);
        _languageName = _language == CodeLanguage.Kind.Plain ? string.Empty : (language ?? string.Empty).Trim();
    }

    /// <summary>The languages that get colors. Many have short names too, for example "cs" and "ts".</summary>
    public static IReadOnlyList<string> Languages { get; } = CodeLanguage.Names;

    /// <summary>Reads a file. Its name is the title and says the language.</summary>
    public static CodeBlock FromFile(string path) => new CodeBlock(File.ReadAllText(path), Path.GetFileName(path)).Title(Path.GetFileName(path));

    /// <summary>Shows or hides the number of every line. Without this the look decides.</summary>
    public CodeBlock LineNumbers(bool show = true)
    {
        _numbers = show;
        return this;
    }

    /// <summary>
    /// Marks lines, by the number that stands beside them. After <see cref="From"/>, smaller numbers count from the
    /// first line, so <c>Highlight(1)</c> is always the first one.
    /// </summary>
    public CodeBlock Highlight(params int[] lines)
    {
        foreach (int line in lines ?? []) _marked.Add(line);
        return this;
    }

    /// <summary>Sets the number of the first line, for a part of a file.</summary>
    public CodeBlock From(int line)
    {
        _first = line;
        return this;
    }

    /// <summary>Shows only some lines of the code, for example <c>Only(10, 20)</c>. They keep their numbers.</summary>
    public CodeBlock Only(int from, int to)
    {
        (_skip, _take) = (Math.Max(0, from - 1), Math.Max(0, to - Math.Max(1, from) + 1));
        return this;
    }

    /// <summary>Writes a message below a line and points to a column, like a compiler. Both numbers start at 1.</summary>
    public CodeBlock Note(int line, int column, string text, Tone tone = Tone.Error)
    {
        _notes.Add((line, Math.Max(1, column), text ?? string.Empty, tone));
        return this;
    }

    /// <summary>Cuts long lines with "…". Without this they go on in the next row, behind a small sign.</summary>
    public CodeBlock Cut(bool cut = true)
    {
        _cut = cut;
        return this;
    }

    /// <summary>Applies a preset from <see cref="CodeStyles"/>.</summary>
    public CodeBlock Style(CodeStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool DrawsTitle => _style.Frame is not null || _style.Rules is not null || _style.Header || _style.Window;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => CodeText.Fit(width, room => Arrange(room, theme));

    private List<Row> Arrange(int width, UiTheme theme)
    {
        // A window that is very narrow has only room for the code.
        bool narrow = width < 14;
        PaneStyle? frame = narrow ? null : _style.Frame;
        char? bar = narrow ? null : _style.Bar;
        bool filled = _style.Filled, padded = filled && !narrow;
        int around = frame is not null ? 4 : (bar is null ? 0 : 2) + (padded && bar is null ? 2 : padded ? 1 : 0);

        List<Row> rows = Lines(width - around, theme, narrow);
        Row title = TitleRow(theme, theme.HeadingStyle);
        int columns = Math.Max(RowKit.Widest(rows), Math.Max(1, title.Columns()));
        if (_style.Window) columns = Math.Max(columns, title.Columns() + 14);
        if (_style.Header && _languageName.Length > 0) columns = Math.Max(columns, title.Columns() + _languageName.Length + 2);
        columns = Math.Min(columns, width - around);

        if (frame is not null)
        {
            if (_style.Window)
            {
                rows.Insert(0, Window(columns, title, theme));
                rows.Insert(1, []);
                title = [];
            }

            int needed = Math.Max(columns, title.Count == 0 ? 0 : title.Columns() + 2) + 4;
            return RowKit.Frame(rows, Math.Min(width, needed), frame, null, theme, title);
        }

        if (_style.Rules is { } rule)
        {
            columns = Math.Min(width, Math.Max(columns, title.Count == 0 ? 0 : title.Columns() + 6));
            Row top = title.Count == 0 || narrow
                ? RowKit.Of(RowKit.Repeat(rule, columns), theme.BorderStyle)
                : RowKit.Of(RowKit.Repeat(rule, 2) + " ", theme.BorderStyle).Put(title.Cut(columns - 6)).Put(" ", default);
            top.Put(RowKit.Repeat(rule, columns - top.Columns()), theme.BorderStyle);
            return [top, .. rows, RowKit.Of(RowKit.Repeat(rule, columns), theme.BorderStyle)];
        }

        if (_style.Header && (title.Count > 0 || _languageName.Length > 0))
        {
            int name = RowKit.Shorten(_languageName, columns).Length;
            Row head = title.Cut(Math.Max(1, columns - name - 1));
            head = head.Columns() + name + 1 <= columns
                ? new Row().Put(head).Pad(columns - name).Put(_languageName, UiTheme.Readable(theme.Muted, theme.Selection, theme.Text, 3.5))
                : head;
            rows.Insert(0, head.Pad(columns).On(theme.Selection));
        }

        for (int i = 0; i < rows.Count; i++)
        {
            var row = new Row();
            if (bar is { } line) row.Put(line.ToString(), theme.AccentStyle.WithBold(false)).Put(" ", default);
            else if (padded) row.Put(" ", default);
            row.Put(rows[i]);
            if (filled)
            {
                UiColor back = i == 0 && _style.Header && rows[0].Count > 0 && rows[0][0].Style.Background == theme.Selection ? theme.Selection : theme.Surface;
                row = row.Pad(columns + around).On(back);
            }

            rows[i] = row;
        }

        return rows;
    }

    /// <summary>The three buttons of a window, and the title in the middle.</summary>
    private static Row Window(int columns, Row title, UiTheme theme)
    {
        Row row = RowKit.Of("●", theme.ErrorStyle).Put(" ", default).Put("●", theme.WarningStyle).Put(" ", default).Put("●", theme.SuccessStyle);
        title = title.Cut(Math.Max(0, columns - 7));
        return row.Put(RowKit.Space(Math.Max(2, (columns - title.Columns()) / 2 - 5)), default).Put(title);
    }

    /// <summary>The code with its numbers, marks and notes, without anything around it.</summary>
    private List<Row> Lines(int width, UiTheme theme, bool narrow)
    {
        CodePaint paint = CodePaint.For(theme);
        if (_drawn is not { } drawn || !ReferenceEquals(drawn.Paint, paint)) _drawn = drawn = (paint, Highlighter.Rows(_code, _language, paint));
        List<Row> code = drawn.Rows;
        int from = Math.Min(_skip, code.Count), to = _take < code.Count - from ? from + _take : code.Count;
        if (to <= from) return RowKit.NoData(theme);

        // [mark][number][line] code
        bool numbers = (_numbers ?? _style.Numbers) && !narrow, marks = _marked.Count > 0 && width > 2;
        int digits = numbers ? Math.Max(Digits(from + _first), Digits(to - 1 + _first)) : 0;
        string after = _style.NumberLine is { } line ? $" {line} " : "  ";
        int gutter = (marks ? 2 : 0) + (numbers ? digits + after.Length : 0);
        if (numbers && width - gutter < 16)
        {
            numbers = false; // the code is more important than its numbers
            gutter = marks ? 2 : 0;
        }

        int room = Math.Max(1, width - gutter);

        var rows = new List<Row>(to - from);
        var changed = new List<int>();
        for (int i = from; i < to; i++)
        {
            int number = i + _first;
            bool marked = _marked.Contains(number) || (i + 1 < _first && _marked.Contains(i + 1));
            int less = 0;
            Row text = room < 36 ? CodeText.Closer(code[i], out less) : code[i];
            var parts = _cut && !UI.Plain ? [(text.Cut(room), 0, 0)] : CodeText.Wrap(text, room, theme.MutedStyle);
            for (int p = 0; p < parts.Count; p++)
            {
                (Row part, int start, int shift) = parts[p];
                Row row = Gutter(p == 0 ? number.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty, marked);
                if (marked) changed.Add(rows.Count);
                rows.Add(row.Put(part));
                foreach (var note in _notes)
                {
                    int column = Math.Max(0, note.Column - 1 - less);
                    bool here = note.Line == number && column >= start && (p == parts.Count - 1 || column < parts[p + 1].Start);
                    if (here) rows.AddRange(NoteRows(note.Text, note.Tone.Style(theme), Math.Min(column - start + shift, room - 1)));
                }
            }
        }

        // The background of a marked line goes over the whole block.
        int widest = RowKit.Widest(rows);
        foreach (int i in changed)
            rows[i] = [.. rows[i].Pad(widest).On(theme.Selection).Select(part => part with { Style = part.Style.Foreground.Kind == ColorKind.None ? part.Style : part.Style.Color(UiTheme.Readable(part.Style.Foreground, theme.Selection, theme.Text, 3.5)) })];
        return rows;

        Row Gutter(string number, bool marked)
        {
            var row = new Row();
            if (marks) row.Put(marked ? _style.Mark + " " : "  ", theme.AccentStyle);
            if (!numbers) return row;
            row.Put(number.PadLeft(digits), marked ? theme.AccentStyle : theme.MutedStyle);
            return row.Put(after, theme.BorderStyle);
        }

        IEnumerable<Row> NoteRows(string text, UiStyle style, int column)
        {
            if (UI.Plain) (text, column) = ("note: " + text, 0);
            int beside = room - column - 2;
            int needed = CharacterWidth.Width(text);
            if (needed <= beside || beside >= 24)
            {
                List<Row> lines = RowKit.Wrap(text, style, Math.Max(1, beside));
                for (int i = 0; i < lines.Count; i++)
                    yield return Gutter(string.Empty, false).Put(RowKit.Space(column) + (i == 0 && !UI.Plain ? "▲ " : "  "), style.Bold()).Put(lines[i]);
                yield break;
            }

            if (needed + 1 <= column)
            {
                yield return Gutter(string.Empty, false).Put(RowKit.Space(column - needed - 1) + text + " ", style).Put("▲", style.Bold());
                yield break;
            }

            yield return Gutter(string.Empty, false).Put(RowKit.Space(column) + "▲", style.Bold());
            foreach (Row row in RowKit.Wrap(text, style, room)) yield return Gutter(string.Empty, false).Put(row);
        }
    }

    private static int Digits(int number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
}

/// <summary>The look of a <see cref="CodeBlock"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record CodeStyle
{
    /// <summary>A frame around the code, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>A bar on the left side, or null.</summary>
    public char? Bar { get; init; }

    /// <summary>Lines above and below, or null.</summary>
    public char? Rules { get; init; }

    /// <summary>The code stands on the card color of the theme.</summary>
    public bool Filled { get; init; }

    /// <summary>A row above the code with the title and the language.</summary>
    public bool Header { get; init; }

    /// <summary>Three buttons above the code, like a window on the screen. Needs a frame.</summary>
    public bool Window { get; init; }

    /// <summary>Every line has its number. <see cref="CodeBlock.LineNumbers"/> changes it for one block.</summary>
    public bool Numbers { get; init; }

    /// <summary>The line between numbers and code, or null for two spaces.</summary>
    public char? NumberLine { get; init; } = '│';

    /// <summary>The sign in front of a marked line.</summary>
    public char Mark { get; init; } = '▌';

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="CodeBlock"/>.</summary>
public static class CodeStyles
{
    /// <summary>Only the colored code, easy to copy.</summary>
    public static CodeStyle Plain { get; } = new();

    /// <summary>A rounded frame with the title in it. The default.</summary>
    public static CodeStyle Pane { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>A number in front of every line.</summary>
    public static CodeStyle Numbered { get; } = new() { Numbers = true };

    /// <summary>A bar on the left.</summary>
    public static CodeStyle Bar { get; } = new() { Bar = '▌' };

    /// <summary>On the card color of the theme, with title and language above.</summary>
    public static CodeStyle Filled { get; } = new() { Filled = true, Header = true };

    /// <summary>Like an editor: filled, with title, language and numbers.</summary>
    public static CodeStyle Editor { get; } = new() { Filled = true, Header = true, Numbers = true, NumberLine = null };

    /// <summary>Like a window on the screen, with three colored buttons.</summary>
    public static CodeStyle Window { get; } = new() { Frame = PaneStyles.Rounded, Window = true };

    /// <summary>A line above and below, the title in the upper one.</summary>
    public static CodeStyle Lines { get; } = new() { Rules = '─' };

    /// <summary>ASCII characters only, with numbers.</summary>
    public static CodeStyle Ascii { get; } = new() { Frame = PaneStyles.Ascii, Numbers = true, Mark = '>', NumberLine = '|', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<CodeStyle> All { get; } = [Plain, Pane, Numbered, Bar, Filled, Editor, Window, Lines, Ascii];
}
