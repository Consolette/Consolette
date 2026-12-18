using System.Globalization;

namespace Consolette;

/// <summary>
/// What changed between two texts: <c>DiffView.Of(before, after).Title("Cart.cs")</c>. Changed words inside of a line are
/// marked, lines without a change are folded. It reads the output of <c>git diff</c> too.
/// </summary>
public sealed class DiffView : UiBlock<DiffView>
{
    private readonly List<DiffLine> _lines;
    private readonly bool _whole; // all lines are known, not only the ones around the changes
    private readonly bool _lineEndsOnly;
    private DiffStyle _style { get => UI.Plain ? DiffStyles.Unified : field; set; } = DiffStyles.Unified;
    private CodeLanguage.Kind _language = CodeLanguage.Kind.Plain;
    private int _context = 3;
    private bool _cut;

    private DiffView(List<DiffLine> lines, bool whole, bool lineEndsOnly = false) => (_lines, _whole, _lineEndsOnly) = (lines, whole, lineEndsOnly);

    /// <summary>Compares two texts line by line.</summary>
    public static DiffView Of(string before, string after)
    {
        (before, after) = (before ?? string.Empty, after ?? string.Empty);
        string old = CodeText.Clean(before), now = CodeText.Clean(after);
        return new DiffView(TextDiff.Lines(CodeText.Lines(old), CodeText.Lines(now)), whole: true, lineEndsOnly: old == now && before != after);
    }

    /// <summary>Reads changes that another program found, for example <c>git diff</c>. Several files are fine.</summary>
    public static DiffView FromPatch(string patch) => new(PatchText.Read(CodeText.Clean(patch)), whole: false);

    /// <summary>How many lines without a change stay above and below every change. The default is 3.</summary>
    public DiffView Context(int lines)
    {
        _context = Math.Max(0, lines);
        return this;
    }

    /// <summary>Shows every line, also those without a change.</summary>
    public DiffView Full() => Context(int.MaxValue);

    /// <summary>Gives the code its colors. The changes are shown by the background then.</summary>
    public DiffView Language(string language)
    {
        _language = CodeLanguage.Find(language);
        return this;
    }

    /// <summary>Cuts long lines with "…". Without this they go on in the next row, behind a small sign.</summary>
    public DiffView Cut(bool cut = true)
    {
        _cut = cut;
        return this;
    }

    /// <summary>Applies a preset from <see cref="DiffStyles"/>.</summary>
    public DiffView Style(DiffStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>The number of new lines.</summary>
    public int Added => _lines.Count(line => line.Change == Change.Added);

    /// <summary>The number of lines that are gone.</summary>
    public int Removed => _lines.Count(line => line.Change == Change.Removed);

    private protected override bool DrawsTitle => true;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => CodeText.Fit(width, room => Arrange(room, theme));

    private List<Row> Arrange(int width, UiTheme theme)
    {
        PaneStyle? frame = width < 20 ? null : _style.Frame;
        int inner = frame is null ? width : width - 4;
        Row title = TitleRow(theme, theme.HeadingStyle);
        if (Added + Removed == 0)
        {
            string text = _lineEndsOnly ? "Only the line ends are different." : "No changes";
            List<Row> none = RowKit.Wrap(text, theme.MutedStyle, inner);
            return title.Count > 0 ? [title, .. none] : none;
        }

        List<Row> rows = new Painter(this, theme, inner).Rows();
        Row totals = RowKit.Of($"+{Added}", theme.SuccessStyle).Put(" ", default).Put($"-{Removed}", theme.ErrorStyle);
        if (frame is not null)
        {
            var box = new Frame(frame, theme) { Title = title, Footer = totals };
            return box.Around(rows, Math.Min(width, Math.Max(RowKit.Widest(rows) + 4, box.LeastWidth)));
        }

        if (title.Count > 0)
        {
            Row head = new Row().Put(title).Put("  ", default).Put(totals);
            rows.Insert(0, head.Columns() <= width ? head : title);
        }

        return rows;
    }

    /// <summary>The lines that are shown. Long parts without a change became one line that says how many there were.</summary>
    private List<DiffLine> Folded()
    {
        if (!_whole || _context == int.MaxValue) return _lines;
        var near = new bool[_lines.Count];
        for (int i = 0, last = -1; i < near.Length; i++)
        {
            if (_lines[i].Change != Change.Same) last = i;
            near[i] = last >= 0 && i - last <= _context;
        }

        for (int i = near.Length - 1, next = -1; i >= 0; i--)
        {
            if (_lines[i].Change != Change.Same) next = i;
            near[i] |= next >= 0 && next - i <= _context;
        }

        var shown = new List<DiffLine>();
        for (int i = 0; i < near.Length; i++)
        {
            int start = i;
            while (i < near.Length && !near[i]) i++;
            int hidden = i - start;
            if (hidden == 1) shown.Add(_lines[start]); // the line itself is as long as the note
            else if (hidden > 1) shown.Add(new DiffLine(Change.Gap, 0, hidden, string.Empty));
            if (i < near.Length) shown.Add(_lines[i]);
        }

        return shown;
    }

    /// <summary>Draws the lines in one look, at one width.</summary>
    private sealed class Painter
    {
        private readonly DiffView _view;
        private readonly DiffStyle _style;
        private readonly UiTheme _theme;
        private readonly int _width, _digits;
        private readonly List<DiffLine> _lines;
        private readonly List<Row>? _code;

        public Painter(DiffView view, UiTheme theme, int width)
        {
            (_view, _style, _theme, _width) = (view, view._style, theme, width);
            _lines = view.Folded();
            _digits = 1;
            foreach (DiffLine line in _lines)
                if (line.Change is not Change.Gap) _digits = Math.Max(_digits, Text(Math.Max(line.Old, line.New)).Length);
            if (view._language != CodeLanguage.Kind.Plain) _code = Highlighted();
        }

        private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

        /// <summary>The colors of all lines. The old and the new text are read separately, so that comments over several lines are right.</summary>
        private List<Row> Highlighted()
        {
            CodePaint paint = CodePaint.For(_theme);
            var rows = new Row[_lines.Count];
            foreach (Change other in (Change[])[Change.Added, Change.Removed])
            {
                List<int> places = [];
                var text = new System.Text.StringBuilder();
                for (int i = 0; i < _lines.Count; i++)
                {
                    if (_lines[i].Change == other || _lines[i].Change is Change.Gap or Change.File) continue;
                    places.Add(i);
                    text.Append(_lines[i].Text).Append('\n');
                }

                List<Row> colored = Highlighter.Rows(text.ToString(), _view._language, paint);
                for (int i = 0; i < places.Count && i < colored.Count; i++) rows[places[i]] = colored[i];
            }

            return [.. rows.Select(row => row ?? [])];
        }

        public List<Row> Rows()
        {
            if (_style.SideBySide && _width >= 60) return Beside();
            if (_style.Words) return Words();
            var rows = new List<Row>();
            int numbers = _width >= 30 ? _style.Numbers : 0;
            string between = _style.NumberLine is { } stroke && numbers > 0 ? $" {stroke} " : numbers > 0 ? " " : string.Empty;
            int room = Math.Max(1, _width - numbers * (_digits + 1) + (numbers > 0 ? 1 : 0) - between.Length - (_width >= 8 ? 2 : 0));
            var changed = new List<(int Row, UiColor Back)>();
            for (int i = 0; i < _lines.Count; i++)
            {
                DiffLine line = _lines[i];
                if (Note(line, numbers > 0 ? numbers * (_digits + 1) - 1 + between.Length : 0) is { } note)
                {
                    if (note.Count > 0 && line.Change == Change.File && rows.Count > 0) rows.Add([]);
                    if (note.Count > 0) rows.Add(note);
                    continue;
                }

                UiStyle tone = Tone(line.Change);
                string sign = _width < 8 ? string.Empty : line.Change switch { Change.Added => "+ ", Change.Removed => "- ", _ => "  " };
                bool first = true;
                foreach (Row part in Parts(i, room))
                {
                    var row = new Row();
                    if (numbers == 1) row.Put(Number(first ? Math.Max(line.Old * (line.Change == Change.Removed ? 1 : 0), line.New) : 0), Quiet(line.Change));
                    if (numbers == 2) row.Put(Number(first ? line.Old : 0) + " " + Number(first ? line.New : 0), Quiet(line.Change));
                    row.Put(between, _theme.BorderStyle).Put(sign, tone.Bold()).Put(part);
                    if (Back(line.Change) is { } back) changed.Add((rows.Count, back));
                    rows.Add(row);
                    first = false;
                }
            }

            int widest = RowKit.Widest(rows);
            foreach ((int row, UiColor back) in changed) rows[row] = rows[row].Pad(widest).On(back);
            return rows;
        }

        private string Number(int number) => (number > 0 ? Text(number) : string.Empty).PadLeft(_digits);

        private UiStyle Quiet(Change change) => change == Change.Same ? _theme.MutedStyle : Tone(change);

        private UiStyle Tone(Change change) => change switch { Change.Added => _theme.SuccessStyle, Change.Removed => _theme.ErrorStyle, _ => _theme.TextStyle };

        /// <summary>The background of a changed line, when the look or the colors of the code need one.</summary>
        private UiColor? Back(Change change) => change is Change.Added or Change.Removed && (_style.Filled || _code is not null) ? Tint(change, 0.16) : default(UiColor?);

        private UiColor Tint(Change change, double amount)
        {
            UiColor page = _theme.Background.Kind == ColorKind.None ? _theme.IsLight ? UiColor.Rgb(255, 255, 255) : UiColor.Rgb(16, 18, 22) : _theme.Background;
            return page.Mix(change == Change.Added ? _theme.Success : _theme.Error, amount);
        }

        /// <summary>The background of a changed word. It is as strong as the text of the theme allows.</summary>
        private UiColor Marked(Change change)
        {
            double amount = 0.38;
            while (amount > 0.2 && UiTheme.Contrast(_theme.Text, Tint(change, amount)) < 4.5) amount -= 0.04;
            return Tint(change, amount);
        }

        /// <summary>The style with a color that can be read on this background.</summary>
        private UiStyle Clear(UiStyle style, UiColor back) => style.Color(UiTheme.Readable(style.Foreground, back, _theme.Text, 4.5));

        /// <summary>The text of a line in its colors, in as many parts as it needs.</summary>
        private IEnumerable<Row> Parts(int index, int room)
        {
            DiffLine line = _lines[index];
            Row text = _code is null ? RowKit.Of(line.Text, Tone(line.Change)) : _code[index];
            // The colors of the code were made for the page, not for the background of a change.
            if (_code is not null && line.Change is Change.Added or Change.Removed) text = [.. text.Select(part => part with { Style = Clear(part.Style, Tint(line.Change, 0.16)) })];
            if (line.Marks is { Count: > 0 } marks)
            {
                UiColor back = Marked(line.Change);
                text = CodeText.Mark(text, marks, style => Clear(style, back).On(back).Bold());
            }

            return _view._cut && !UI.Plain ? [text.Cut(room)] : CodeText.Wrap(text, room, _theme.MutedStyle).Select(part => part.Row);
        }

        /// <summary>The row for hidden lines or for another file. Null for a line of text.</summary>
        private Row? Note(DiffLine line, int start)
        {
            if (line.Change == Change.File) return RowKit.Of(line.Text, _theme.HeadingStyle);
            if (line.Change != Change.Gap) return null;
            string dots = CodeText.Dots(_theme, _style.Ascii);
            string text = line.New > 1 ? $"{dots} {line.New} lines" : line.New == 1 ? dots + " 1 line" : line.Text.Length > 0 ? dots : string.Empty;
            if (text.Length == 0) return [];
            Row row = RowKit.Of(RowKit.Space(Math.Min(start, _width / 2)) + text, _theme.MutedStyle);
            return line.Text.Length > 0 ? row.Put("  " + line.Text, _theme.InfoStyle) : row;
        }

        // -------------------------------------------------------------- old and new beside each other

        private List<Row> Beside()
        {
            var rows = new List<(Row Left, Row Right, Row? Whole)>();
            string between = _style.NumberLine is null ? "  " : " │ ";
            int gutter = _digits + 3, half = (_width - between.Length) / 2;
            int widest = _lines.Max(line => line.Change == Change.File ? 0 : CharacterWidth.Width(line.Text)) + gutter;
            half = Math.Min(half, Math.Max(widest, 24));
            for (int i = 0; i < _lines.Count; i++)
            {
                if (Note(_lines[i], gutter) is { } note)
                {
                    if (_lines[i].Change == Change.File && rows.Count > 0) rows.Add(([], [], []));
                    if (note.Count > 0) rows.Add(([], [], note));
                    continue;
                }

                if (_lines[i].Change == Change.Same)
                {
                    Put(i, i);
                    continue;
                }

                int removed = 0, added = 0;
                while (i + removed < _lines.Count && _lines[i + removed].Change == Change.Removed) removed++;
                while (i + removed + added < _lines.Count && _lines[i + removed + added].Change == Change.Added) added++;
                int a = 0, b = 0;
                foreach ((int nextA, int nextB) in TextDiff.Pairs(_lines, i, removed, added).Append((removed, added)))
                {
                    // Lines without a partner share the rows above the next pair.
                    while (a < nextA || b < nextB) Put(a < nextA ? i + a++ : -1, b < nextB ? i + removed + b++ : -1);
                    if (a < removed && b < added) Put(i + a++, i + removed + b++);
                }

                i += removed + added - 1;
            }

            return [.. rows.Select(row => row.Whole ?? new Row().Put(row.Left).Pad(half).Put(between, _theme.BorderStyle).Put(row.Right))];

            void Put(int left, int right)
            {
                List<Row> one = Side(left, old: true), other = Side(right, old: false);
                for (int i = 0; i < Math.Max(one.Count, other.Count); i++)
                    rows.Add((i < one.Count ? one[i] : [], i < other.Count ? other[i] : [], null));
            }

            List<Row> Side(int index, bool old)
            {
                var side = new List<Row>();
                if (index < 0) return side;
                DiffLine line = _lines[index];
                string sign = line.Change switch { Change.Added => " + ", Change.Removed => " - ", _ => "   " };
                foreach (Row part in Parts(index, Math.Max(1, half - gutter)))
                {
                    Row row = RowKit.Of(Number(side.Count == 0 ? old ? line.Old : line.New : 0), Quiet(line.Change)).Put(sign, Tone(line.Change).Bold()).Put(part);
                    side.Add(Back(line.Change) is { } back ? row.Pad(half).On(back) : row);
                }

                return side;
            }
        }

        // -------------------------------------------------------------- both in one line

        private List<Row> Words()
        {
            var rows = new List<Row>();
            int numbers = _width >= 30 ? _style.Numbers : 0, gutter = numbers > 0 ? _digits + 2 : 0;
            for (int i = 0; i < _lines.Count; i++)
            {
                DiffLine line = _lines[i];
                if (Note(line, gutter) is { } note)
                {
                    if (line.Change == Change.File && rows.Count > 0) rows.Add([]);
                    if (note.Count > 0) rows.Add(note);
                    continue;
                }

                if (line.Change == Change.Same)
                {
                    Put(line.New, RowKit.Of(line.Text, _theme.TextStyle));
                    continue;
                }

                int removed = 0, added = 0;
                while (i + removed < _lines.Count && _lines[i + removed].Change == Change.Removed) removed++;
                while (i + removed + added < _lines.Count && _lines[i + removed + added].Change == Change.Added) added++;
                int a = 0, b = 0;
                foreach ((int nextA, int nextB) in TextDiff.Pairs(_lines, i, removed, added).Append((removed, added)))
                {
                    for (; a < nextA; a++) Put(0, Changed(Change.Removed, _lines[i + a].Text));
                    for (; b < nextB; b++) Put(_lines[i + removed + b].New, Changed(Change.Added, _lines[i + removed + b].Text));
                    if (a >= removed || b >= added) continue;
                    var row = new Row();
                    foreach ((Change change, string text) in TextDiff.Merge(_lines[i + a++].Text, _lines[i + removed + b].Text))
                        row.Put(change == Change.Same ? RowKit.Of(text, _theme.TextStyle) : Changed(change, text));
                    Put(_lines[i + removed + b++].New, row);
                }

                i += removed + added - 1;
            }

            return rows;

            void Put(int number, Row row)
            {
                bool first = true;
                foreach (var (part, _, _) in _view._cut ? [(row.Cut(Math.Max(1, _width - gutter)), 0, 0)] : CodeText.Wrap(row, _width - gutter, _theme.MutedStyle))
                {
                    rows.Add(numbers > 0 ? RowKit.Of(Number(first ? number : 0) + "  ", _theme.MutedStyle).Put(part) : part);
                    first = false;
                }
            }

            // The signs of "git diff --word-diff", so that a text without colors can be read too.
            Row Changed(Change change, string text)
            {
                int start = text.Length - text.TrimStart().Length, end = Math.Max(start, text.TrimEnd().Length);
                bool added = change == Change.Added;
                UiStyle style = added ? Tone(change).Bold() : Tone(change).Strike();
                return RowKit.Of(text[..start], default)
                    .Put(added ? "{+" : "[-", Tone(change).Dim()).Put(text[start..end], style).Put(added ? "+}" : "-]", Tone(change).Dim()).Put(text[end..], default);
            }
        }
    }
}

/// <summary>Reads the text that <c>git diff</c> writes.</summary>
internal static class PatchText
{
    public static List<DiffLine> Read(string patch)
    {
        var lines = new List<DiffLine>();
        int old = 0, now = 0, leftOld = 0, leftNew = 0; // the next numbers, and how many lines of this part follow
        bool files = false;
        string before = string.Empty;
        foreach (string line in CodeText.Lines(patch))
        {
            if ((leftOld > 0 || leftNew > 0) && (line.Length == 0 || line[0] is ' ' or '+' or '-' or '\\'))
            {
                string text = line.Length > 0 ? line[1..] : line;
                char sign = line.Length > 0 ? line[0] : ' ';
                if (sign == '\\') continue; // "\ No newline at end of file"
                if (sign != '+') leftOld--;
                if (sign != '-') leftNew--;
                lines.Add(sign switch
                {
                    '+' => new DiffLine(Change.Added, 0, now++, text),
                    '-' => new DiffLine(Change.Removed, old++, 0, text),
                    _ => new DiffLine(Change.Same, old++, now++, text),
                });
                continue;
            }

            if (Part(line) is { } part)
            {
                int hidden = lines.Count == 0 || lines[^1].Change == Change.File ? part.New - 1 : part.New - now;
                lines.Add(new DiffLine(Change.Gap, 0, Math.Max(0, hidden), part.Text));
                (old, leftOld, now, leftNew) = (part.Old, part.OldCount, part.New, part.NewCount);
            }
            else if (line.StartsWith("--- ", StringComparison.Ordinal)) before = Name(line[4..]);
            else if (line.StartsWith("+++ ", StringComparison.Ordinal))
            {
                string after = Name(line[4..]);
                string name = after == "/dev/null" ? before + " (deleted)" : before == "/dev/null" ? after + " (new)" : before == after || before.Length == 0 ? after : $"{before} → {after}";
                lines.Add(new DiffLine(Change.File, 0, 0, name));
                files = true;
            }
            else if (line.StartsWith("Binary files ", StringComparison.Ordinal)) lines.Add(new DiffLine(Change.File, 0, 0, line));
        }

        Words(lines);
        // One file without a name needs no heading.
        if (!files) lines.RemoveAll(line => line.Change == Change.File && line.Text.Length == 0);
        return lines;
    }

    /// <summary>Marks the changed words in every block.</summary>
    private static void Words(List<DiffLine> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].Change != Change.Removed) continue;
            int removed = 0, added = 0;
            while (i + removed < lines.Count && lines[i + removed].Change == Change.Removed) removed++;
            while (i + removed + added < lines.Count && lines[i + removed + added].Change == Change.Added) added++;
            TextDiff.MarkWords(lines, i, removed, added);
            i += removed + added - 1;
        }
    }

    /// <summary>The name of a file without "a/", "b/" and the time behind it.</summary>
    private static string Name(string text)
    {
        int tab = text.IndexOf("    ", StringComparison.Ordinal); // the time stood behind a tab
        if (tab > 0) text = text[..tab];
        text = text.TrimEnd();
        return text.StartsWith("a/", StringComparison.Ordinal) || text.StartsWith("b/", StringComparison.Ordinal) ? text[2..] : text;
    }

    /// <summary>Reads "@@ -11,3 +11,4 @@ name", or null.</summary>
    private static (int Old, int OldCount, int New, int NewCount, string Text)? Part(string line)
    {
        if (!line.StartsWith("@@ -", StringComparison.Ordinal)) return null;
        int end = line.IndexOf(" @@", 4, StringComparison.Ordinal), plus = line.IndexOf(" +", 4, StringComparison.Ordinal);
        if (end < 0 || plus < 0 || plus > end) return null;
        if (!Numbers(line.AsSpan(4, plus - 4), out int old, out int oldCount) || !Numbers(line.AsSpan(plus + 2, end - plus - 2), out int now, out int newCount)) return null;
        return (old, oldCount, now, newCount, line[(end + 3)..].Trim());
    }

    private static bool Numbers(ReadOnlySpan<char> text, out int start, out int count)
    {
        count = 1;
        int comma = text.IndexOf(',');
        return int.TryParse(comma < 0 ? text : text[..comma], NumberStyles.None, CultureInfo.InvariantCulture, out start)
            && (comma < 0 || int.TryParse(text[(comma + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out count));
    }
}

/// <summary>The look of a <see cref="DiffView"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record DiffStyle
{
    /// <summary>The old text on the left, the new one on the right. A narrow window shows one column.</summary>
    public bool SideBySide { get; init; }

    /// <summary>Changed lines have a background over the whole width.</summary>
    public bool Filled { get; init; }

    /// <summary>Old and new words stand in one line: the old ones struck out, the new ones behind them.</summary>
    public bool Words { get; init; }

    /// <summary>How many numbers stand in front of a line: 0, 1, or 2 for the old and the new one.</summary>
    public int Numbers { get; init; } = 1;

    /// <summary>The line between numbers and text, or null.</summary>
    public char? NumberLine { get; init; }

    /// <summary>A frame around the changes, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="DiffView"/>.</summary>
public static class DiffStyles
{
    /// <summary>One column with a number and a sign for every line. The default.</summary>
    public static DiffStyle Unified { get; } = new();

    /// <summary>Old and new beside each other when the window is wide enough.</summary>
    public static DiffStyle SideBySide { get; } = new() { SideBySide = true, NumberLine = '│' };

    /// <summary>A colored background for every changed line.</summary>
    public static DiffStyle Filled { get; } = new() { Filled = true };

    /// <summary>Only the signs + and -.</summary>
    public static DiffStyle Signs { get; } = new() { Numbers = 0 };

    /// <summary>The old and the new number of every line.</summary>
    public static DiffStyle Numbers { get; } = new() { Numbers = 2, NumberLine = '│' };

    /// <summary>Old and new words in one line, good for sentences.</summary>
    public static DiffStyle Words { get; } = new() { Words = true };

    /// <summary>A rounded frame that counts the changes.</summary>
    public static DiffStyle Pane { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>ASCII characters only.</summary>
    public static DiffStyle Ascii { get; } = new() { Numbers = 2, NumberLine = '|', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<DiffStyle> All { get; } = [Unified, SideBySide, Filled, Signs, Numbers, Words, Pane, Ascii];
}
