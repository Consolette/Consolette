namespace Consolette;

/// <summary>
/// The steps of a longer way and where you are: <c>new Steps("Order", "Payment", "Delivery").Current(1)</c>. The steps
/// stand beside each other, in a narrow window below each other.
/// </summary>
public sealed partial class Steps : UiBlock<Steps>
{
    private enum State
    {
        Done,
        Current,
        Waiting,
        Failed,
        Skipped,
    }

    /// <summary>A step does not become wider than this, or the signs stand too far from each other.</summary>
    private const int WidestStep = 30;

    private readonly record struct Step(StyledLine Name, UiComponent? Note);

    private readonly List<Step> _steps = [];
    private readonly HashSet<int> _failed = [], _skipped = [];
    private StepsStyle _style = StepsStyles.Line;
    private int? _current;

    /// <summary>One step for every name, in their order.</summary>
    public Steps(params string[] names) : this((IEnumerable<string>)names)
    {
    }

    /// <summary>One step for every name of a list.</summary>
    public Steps(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        foreach (string name in names) Add(name);
    }

    /// <summary>Adds a step with a name and, if you want, a short note or any other component below it.</summary>
    public Steps Add(StyledLine name, UiComponent? note = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        _steps.Add(new Step(name, note));
        return this;
    }

    /// <summary>One step for every item of a list: <c>Steps.From(stages, s => s.Name)</c>.</summary>
    public static Steps From<T>(IEnumerable<T> items, Func<T, string> name, Func<T, UiComponent?>? note = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        var steps = new Steps();
        foreach (T item in items) steps.Add(name(item), note?.Invoke(item));
        return steps;
    }

    /// <summary>Sets the step that runs now, counted from 0. The steps before it are done. The default is the first one.</summary>
    public Steps Current(int index)
    {
        _current = Math.Max(0, index);
        return this;
    }

    /// <summary>Sets the step that runs now by its name.</summary>
    public Steps Current(string name) => Current(IndexOf(name));

    /// <summary>Marks a step that went wrong, counted from 0.</summary>
    public Steps Failed(int index)
    {
        _failed.Add(index);
        return this;
    }

    /// <summary>Marks a step that went wrong by its name.</summary>
    public Steps Failed(string name) => Failed(IndexOf(name));

    /// <summary>Marks a step that was left out, counted from 0.</summary>
    public Steps Skipped(int index)
    {
        _skipped.Add(index);
        return this;
    }

    /// <summary>Marks a step that was left out by its name.</summary>
    public Steps Skipped(string name) => Skipped(IndexOf(name));

    /// <summary>All steps are done.</summary>
    public Steps Done() => Current(int.MaxValue);

    /// <summary>Applies a preset from <see cref="StepsStyles"/>.</summary>
    public Steps Style(StepsStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private int IndexOf(string name)
    {
        int index = _steps.FindIndex(s => s.Name.PlainText == name);
        return index >= 0 ? index : throw new ArgumentException($"There is no step \"{name}\".", nameof(name));
    }

    private State StateOf(int index)
    {
        if (_failed.Contains(index)) return State.Failed;
        if (_skipped.Contains(index)) return State.Skipped;
        // When a step failed and nothing else is said, the work stopped there.
        int current = _current ?? (_failed.Count > 0 ? _failed.Min() : 0);
        return index < current ? State.Done : index == current ? State.Current : State.Waiting;
    }

    private static UiStyle Color(State state, UiTheme theme) => state switch
    {
        State.Done => theme.SuccessStyle,
        State.Current => theme.AccentStyle,
        State.Failed => theme.ErrorStyle.WithBold(),
        _ => theme.MutedStyle,
    };

    private static UiStyle NameColor(State state, UiTheme theme) => state switch
    {
        State.Done => theme.TextStyle,
        State.Skipped => theme.MutedStyle.Strike(),
        _ => Color(state, theme),
    };

    private string Sign(int index, State state) => state switch
    {
        State.Done => _style.DoneSign,
        State.Failed => _style.FailedSign,
        State.Skipped => _style.SkippedSign,
        _ when _style.Numbers => (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
        State.Current => _style.CurrentSign,
        _ => _style.WaitingSign,
    };

    /// <summary>The line behind a step: thick when the way was gone.</summary>
    private char LineAfter(int index, bool down)
    {
        bool gone = StateOf(index) is State.Done or State.Skipped;
        if (_style.Ascii) return down ? '|' : gone ? '=' : '-';
        return down ? gone ? '┃' : '│' : gone ? '━' : '─';
    }

    private UiStyle LineColor(int index, UiTheme theme) => StateOf(index) is State.Done ? theme.SuccessStyle : theme.BorderStyle;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (_steps.Count == 0) return RowKit.NoData(theme);
        if (width < 6) return Bare(width, theme);
        return _style.Shape switch
        {
            StepsShape.Line => Below(width, theme),
            StepsShape.Inline => Inline(width, theme),
            StepsShape.Arrows => Arrows(width, theme),
            StepsShape.Bar => Bars(width, theme),
            StepsShape.Dots => Dots(width, theme),
            StepsShape.Boxes => Boxes(width, theme),
            _ => null,
        } ?? Vertical(width, theme);
    }

    private Row NameRow(int index, UiTheme theme) => _steps[index].Name.Row(theme, NameColor(StateOf(index), theme));

    private List<Row> NoteRows(int index, int width, UiTheme theme) => _steps[index].Note switch
    {
        null => [],
        StyledLine text => text.Layout(width, theme.MutedStyle),
        { } component => component.RowsFor(width),
    };

    /// <summary>The longest word of all names and notes: a column must not be narrower.</summary>
    private int LongestWord(UiTheme theme)
    {
        int longest = 1;
        for (int i = 0; i < _steps.Count; i++)
        {
            string text = _steps[i].Name.PlainText + (_steps[i].Note is StyledLine note ? " " + note.PlainText : string.Empty);
            longest = Math.Max(longest, text.Split(' ', '\n').Max(CharacterWidth.Width));
            if (_steps[i].Note is not (null or StyledLine)) longest = Math.Max(longest, 12);
        }

        return longest;
    }

    private int WidestText(int width, UiTheme theme) =>
        Enumerable.Range(0, _steps.Count).Max(i => Math.Max(NameRow(i, theme).Columns(), _steps[i].Note is { } note ? note.Measure(width).Width : 0));

    /// <summary>The signs on a line, the names centered below them.</summary>
    private List<Row>? Below(int width, UiTheme theme)
    {
        int count = _steps.Count, cell = Math.Min(Math.Clamp(WidestText(Math.Max(1, width / count - 2), theme) + 2, 12, WidestStep), width / count);
        if (cell < LongestWord(theme) + 1) return null;
        if (cell % 2 == 0) cell--; // so that the sign stands exactly in the middle
        var line = new Row();
        for (int i = 0; i < count; i++)
        {
            State state = StateOf(i);
            if (i == 0) line.Put(RowKit.Space(cell / 2), default);
            line.Put(Sign(i, state), Color(state, theme));
            if (i < count - 1) line.Put(" ", default).Put(RowKit.Repeat(LineAfter(i, down: false), cell - 3), LineColor(i, theme)).Put(" ", default);
        }

        List<Row>[] texts = [.. Enumerable.Range(0, count).Select(i => (List<Row>)[.. TextLayout.Wrap(NameRow(i, theme), cell - 1), .. NoteRows(i, cell - 1, theme)])];
        return [line, .. Cells(texts, cell, 0, TextAlignment.Center)];
    }

    /// <summary>Texts beside each other, every one in a cell of the same width.</summary>
    private static IEnumerable<Row> Cells(List<Row>[] texts, int cell, int gap, TextAlignment alignment)
    {
        for (int y = 0; y < texts.Max(t => t.Count); y++)
        {
            var row = new Row();
            for (int i = 0; i < texts.Length; i++)
            {
                // No gap behind the last one, or the row is wider than the window.
                row.Put((y < texts[i].Count ? texts[i][y] : []).Aligned(cell, alignment)).Put(RowKit.Space(i < texts.Length - 1 ? gap : 0), default);
            }

            yield return row;
        }
    }

    /// <summary>The sign with its edges: "▐2▌" when it is filled, else only the sign.</summary>
    private Row Mark(int index, UiTheme theme)
    {
        State state = StateOf(index);
        string sign = Sign(index, state);
        if (!_style.Numbers) return RowKit.Of(sign, Color(state, theme));
        UiColor back = state is State.Waiting or State.Skipped ? theme.Selection : Color(state, theme).Foreground;
        UiStyle fill = state is State.Waiting or State.Skipped ? theme.TextStyle.On(back) : RowKit.Filled(back).Bold();
        return RowKit.Of("▐", back).Put(sign, fill).Put("▌", back);
    }

    /// <summary>Everything in one row: sign, name, line, sign, name. The notes stand below the names.</summary>
    private List<Row>? Inline(int width, UiTheme theme)
    {
        int count = _steps.Count;
        Row[] marks = [.. Enumerable.Range(0, count).Select(i => Mark(i, theme))];
        List<Row>[] notes = [.. Enumerable.Range(0, count).Select(i => NoteRows(i, 24, theme))];
        int[] widths = [.. Enumerable.Range(0, count).Select(i => marks[i].Columns() + 1 + Math.Max(NameRow(i, theme).Columns(), RowKit.Widest(notes[i])))];
        int between = count == 1 ? 0 : (width - widths.Sum()) / (count - 1);
        if (count > 1 && between < 4) return null;
        between = Math.Min(between, 8);

        var rows = new List<Row>();
        for (int y = 0; y <= notes.Max(n => n.Count); y++)
        {
            var row = new Row();
            int column = 0;
            for (int i = 0; i < count; i++)
            {
                row.Pad(column);
                if (y == 0) row.Put(marks[i]).Put(" ", default).Put(NameRow(i, theme));
                else if (y <= notes[i].Count) row.Put(RowKit.Space(marks[i].Columns() + 1), default).Put(notes[i][y - 1]);
                column += widths[i] + between;
                // The line fills all the space up to the next step, also behind a name that is shorter than its note.
                if (y == 0 && i < count - 1) row.Put(" ", default).Put(RowKit.Repeat(LineAfter(i, down: false), column - 1 - row.Columns()), LineColor(i, theme));
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>A band with arrows. The current step is filled.</summary>
    private List<Row>? Arrows(int width, UiTheme theme)
    {
        int count = _steps.Count;
        var band = new Row();
        var columns = new int[count];
        for (int i = 0; i < count; i++)
        {
            State state = StateOf(i);
            columns[i] = band.Columns() + 1;
            bool filled = state is State.Current or State.Failed;
            UiStyle style = filled ? RowKit.Filled(Color(state, theme).Foreground).Bold() : NameColor(state, theme).On(theme.Surface);
            UiStyle sign = filled ? style : Color(state, theme).On(theme.Surface);
            band.Put(" " + Sign(i, state) + " ", sign).Put(filled ? NameRow(i, theme).OnStyle(style) : NameRow(i, theme).On(theme.Surface)).Put(" ", style);
            int free = _steps[i].Note is { } note ? note.Measure(24).Width - NameRow(i, theme).Columns() : 0;
            if (free > 0) band.Put(RowKit.Space(Math.Min(free, 24)), style);
            if (i < count - 1) band.Put(_style.Arrow.ToString(), theme.MutedStyle.On(theme.Surface));
        }

        if (band.Columns() > width) return null;
        var rows = new List<Row> { band };
        List<Row>[] notes = [.. Enumerable.Range(0, count).Select(i => NoteRows(i, 24, theme))];
        for (int y = 0; y < notes.Max(n => n.Count); y++)
        {
            var row = new Row();
            for (int i = 0; i < count; i++)
            {
                row.Pad(columns[i] + 2);
                if (y < notes[i].Count) row.Put(notes[i][y]);
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>A bar of one part for every step, the names below it.</summary>
    private List<Row>? Bars(int width, UiTheme theme)
    {
        const int Gap = 1;
        int count = _steps.Count, most = (width + Gap) / count - Gap;
        int cell = Math.Min(Math.Clamp(WidestText(Math.Max(1, most - 2), theme) + 4, 14, WidestStep), most);
        if (cell < LongestWord(theme) + 2) return null;
        var bar = new Row();
        for (int i = 0; i < count; i++) bar.Put(RowKit.Repeat(Block(StateOf(i)), cell), Color(StateOf(i), theme).WithBold(false)).Put(RowKit.Space(i < count - 1 ? Gap : 0), default);
        List<Row>[] texts = [.. Enumerable.Range(0, count).Select(i => WithSign(i, cell, theme))];
        return [bar, .. Cells(texts, cell, Gap, TextAlignment.Left)];
    }

    private static char Block(State state) => state switch { State.Done => '█', State.Current => '▓', State.Failed => '▒', _ => '░' };

    /// <summary>The sign, the name behind it, the note below the name.</summary>
    private List<Row> WithSign(int index, int width, UiTheme theme)
    {
        Row mark = Mark(index, theme);
        int left = mark.Columns() + 1;
        List<Row> rows = [.. TextLayout.Wrap(NameRow(index, theme), Math.Max(1, width - left)), .. NoteRows(index, Math.Max(1, width - left), theme)];
        for (int y = 0; y < rows.Count; y++) rows[y] = (y == 0 ? mark.Put(" ", default) : RowKit.Of(RowKit.Space(left), default)).Put(rows[y]);
        return rows;
    }

    /// <summary>A dot for every step and only the name of the current one.</summary>
    private List<Row> Dots(int width, UiTheme theme)
    {
        int count = _steps.Count, now = Enumerable.Range(0, count).Where(i => StateOf(i) is State.Failed or State.Current).DefaultIfEmpty(count - 1).First();
        // The dots become letters that differ when the terminal knows only ASCII.
        string signs = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii ? "*@xo-" : "●◉✗○◌";
        var row = new Row();
        for (int i = 0; i < count; i++)
        {
            State state = StateOf(i);
            int sign = state switch { State.Done => 0, State.Current => 1, State.Failed => 2, State.Waiting => 3, _ => 4 };
            row.Put(signs.Substring(sign, 1), Color(state, theme));
            if (i < count - 1 && width >= count * 2) row.Put(" ", default);
        }

        string place = $"{now + 1}/{count}";
        Row name = NameRow(now, theme);
        if (row.Columns() + 2 + name.Columns() <= width) row.Put("  ", default).Put(name);
        else return [.. TextLayout.Wrap(row, width), .. TextLayout.Wrap(name.Put("  " + place, theme.MutedStyle), width)];
        if (row.Columns() + 2 + place.Length <= width) row.Put("  " + place, theme.MutedStyle);
        List<Row> notes = NoteRows(now, Math.Max(1, width - row.Columns() - 2), theme);
        if (notes.Count == 1 && row.Columns() + 2 + notes[0].Columns() <= width) row.Put("  ", default).Put(notes[0]);
        else if (notes.Count > 0) return [row, .. NoteRows(now, width, theme)];
        return [row];
    }

    /// <summary>A frame around every step, joined by lines. The current step has a thick one.</summary>
    private List<Row>? Boxes(int width, UiTheme theme)
    {
        const int Between = 2;
        int count = _steps.Count;
        int[] widths = [.. Enumerable.Range(0, count).Select(i => RowKit.Widest(WithSign(i, Math.Min(28, width - 4), theme)) + 4)];
        int whole = widths.Sum() + Between * (count - 1);
        if (whole > width) return width < 12 ? null : BoxesBelow(width, theme);
        List<Row>[] texts = [.. Enumerable.Range(0, count).Select(i => WithSign(i, widths[i] - 4, theme))];
        int height = texts.Max(t => t.Count);
        var rows = new List<Row>(height + 2);
        List<Row>[] boxes = [.. Enumerable.Range(0, count).Select(i => Box(i, texts[i], widths[i], height, theme))];
        for (int y = 0; y < height + 2; y++)
        {
            var row = new Row();
            for (int i = 0; i < count; i++)
            {
                Row part = boxes[i][y];
                if (y == 1)
                {
                    LineKind own = Heavy(i) ? LineKind.Heavy : LineKind.Light;
                    LineKind before = i > 0 && LineAfter(i - 1, false) == '━' ? LineKind.Heavy : LineKind.Light, after = LineAfter(i, false) == '━' ? LineKind.Heavy : LineKind.Light;
                    if (i > 0) part[0] = new TextSegment(BoxLines.Joint(own, LineKind.None, own, before).ToString(), part[0].Style);
                    if (i < count - 1) part[^1] = new TextSegment(BoxLines.Joint(own, after, own, LineKind.None).ToString(), part[^1].Style);
                }

                row.Put(part);
                if (i < count - 1) row.Put(y == 1 ? RowKit.Repeat(LineAfter(i, down: false), Between) : RowKit.Space(Between), LineColor(i, theme));
            }

            rows.Add(row);
        }

        return rows;
    }

    private bool Heavy(int index) => StateOf(index) is State.Current or State.Failed;

    private List<Row> Box(int index, List<Row> text, int width, int height, UiTheme theme)
    {
        while (text.Count < height) text.Add([]);
        State state = StateOf(index);
        UiStyle color = state is State.Waiting or State.Skipped ? theme.BorderStyle : Color(state, theme).WithBold(false);
        return RowKit.Frame(text, width, Heavy(index) ? PaneStyles.Heavy : PaneStyles.Rounded, color, theme);
    }

    private List<Row> BoxesBelow(int width, UiTheme theme)
    {
        List<Row>[] texts = [.. Enumerable.Range(0, _steps.Count).Select(i => WithSign(i, width - 4, theme))];
        int whole = texts.Max(RowKit.Widest) + 4;
        return [.. texts.SelectMany((text, i) => Box(i, text, whole, text.Count, theme))];
    }

    /// <summary>The steps below each other, with a line at the left.</summary>
    private List<Row> Vertical(int width, UiTheme theme)
    {
        var rows = new List<Row>();
        bool bars = _style.Shape == StepsShape.Bar, joined = _style.Shape is not (StepsShape.Bar or StepsShape.Arrows);
        for (int i = 0; i < _steps.Count; i++)
        {
            State state = StateOf(i);
            bool last = i == _steps.Count - 1;
            List<Row> text = WithSign(i, width - (bars ? 2 : 0), theme);
            int left = Mark(i, theme).Columns();
            for (int y = 0; y < text.Count; y++)
            {
                if (bars) text[y] = RowKit.Of(Block(state) + " ", Color(state, theme).WithBold(false)).Put(text[y]);
                else if (y > 0 && !last && joined) text[y] = LineDown(i, left).Put(text[y].Take(left, int.MaxValue));
            }

            rows.AddRange(text);
            if (joined && !last) rows.Add(LineDown(i, left));
        }

        return rows;

        Row LineDown(int index, int left) => new Row().Put(RowKit.Space(left / 2), default)
            .Put(LineAfter(index, down: true).ToString(), LineColor(index, theme)).Put(RowKit.Space(left - left / 2 - 1), default);
    }

    /// <summary>Less than six columns: only the names, the color says the rest.</summary>
    private List<Row> Bare(int width, UiTheme theme) =>
        [.. Enumerable.Range(0, _steps.Count).SelectMany(i => width < 3 ? TextLayout.Wrap(NameRow(i, theme), width) : TextLayout.Wrap(RowKit.Of(Sign(i, StateOf(i)), Color(StateOf(i), theme)).Put(" ", default).Put(NameRow(i, theme)), width))];
}

/// <summary>How <see cref="Steps"/> are arranged.</summary>
public enum StepsShape
{
    /// <summary>Signs on a line, the names centered below.</summary>
    Line,

    /// <summary>Signs, names and lines in one row.</summary>
    Inline,

    /// <summary>A band with arrows between the steps.</summary>
    Arrows,

    /// <summary>A bar with one part for every step.</summary>
    Bar,

    /// <summary>One small dot for every step and the name of the current one.</summary>
    Dots,

    /// <summary>A frame around every step.</summary>
    Boxes,

    /// <summary>Always below each other.</summary>
    Vertical,
}

/// <summary>The look of <see cref="Steps"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record StepsStyle
{
    /// <summary>How the steps are arranged.</summary>
    public StepsShape Shape { get; init; }

    /// <summary>Numbers on a filled background instead of signs.</summary>
    public bool Numbers { get; init; }

    /// <summary>The sign of a step that is done.</summary>
    public string DoneSign { get; init; } = "✓";

    /// <summary>The sign of the step that runs now.</summary>
    public string CurrentSign { get; init; } = "●";

    /// <summary>The sign of a step that comes later.</summary>
    public string WaitingSign { get; init; } = "○";

    /// <summary>The sign of a step that went wrong.</summary>
    public string FailedSign { get; init; } = "✗";

    /// <summary>The sign of a step that was left out.</summary>
    public string SkippedSign { get; init; } = "–";

    /// <summary>The sign between two steps of a band.</summary>
    public char Arrow { get; init; } = '❯';

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for <see cref="Steps"/>.</summary>
public static class StepsStyles
{
    /// <summary>Signs on a line, the names below. The default.</summary>
    public static StepsStyle Line { get; } = new();

    /// <summary>A band with arrows, the current step is filled.</summary>
    public static StepsStyle Arrows { get; } = new() { Shape = StepsShape.Arrows };

    /// <summary>Filled numbers in one row.</summary>
    public static StepsStyle Numbers { get; } = new() { Shape = StepsShape.Inline, Numbers = true };

    /// <summary>Always below each other.</summary>
    public static StepsStyle Vertical { get; } = new() { Shape = StepsShape.Vertical };

    /// <summary>A bar with one part for every step.</summary>
    public static StepsStyle Bar { get; } = new() { Shape = StepsShape.Bar };

    /// <summary>Only dots and the name of the current step.</summary>
    public static StepsStyle Dots { get; } = new() { Shape = StepsShape.Dots };

    /// <summary>A frame around every step, joined by lines.</summary>
    public static StepsStyle Boxes { get; } = new() { Shape = StepsShape.Boxes };

    /// <summary>ASCII characters only.</summary>
    public static StepsStyle Ascii { get; } = new()
    {
        Shape = StepsShape.Inline,
        DoneSign = "[x]",
        CurrentSign = "[>]",
        WaitingSign = "[ ]",
        FailedSign = "[!]",
        SkippedSign = "[-]",
        Arrow = '>',
        Ascii = true,
    };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<StepsStyle> All { get; } = [Line, Arrows, Numbers, Vertical, Bar, Dots, Boxes, Ascii];
}
