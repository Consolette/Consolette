namespace Consolette;

/// <summary>
/// Several tasks below each other, each with its bar. <c>UI.Progress(p => { var copy = p.Add("Copy", 100); … })</c> draws
/// it while the work runs. It is a component too: printed it is a still picture, and in a window it follows its tasks, also inside a pane.
/// </summary>
/// <param name="clock">Another clock, for tests. Without it the real time counts.</param>
#pragma warning disable CA1001 // Its tasks end with it, there is nothing that must be given back.
public sealed partial class Progress(TimeProvider? clock = null) : UiBlock<Progress>
#pragma warning restore CA1001
{
    private const int LeastBar = 8;

    private readonly Lock _lock = new();
    private readonly List<ProgressTask> _tasks = [];
    private readonly Dictionary<ProgressColumns.Column, int> _seen = []; // the widest cell so far, so that nothing jumps
    private readonly long _began = (clock ?? UI.Output.Clock).GetTimestamp();
    private ProgressColumns _columns = ProgressColumns.Usual();
    private ProgressBarStyle _bar = ProgressBarStyles.Line;
    private SpinnerStyle _spinner = SpinnerStyles.Dots;
    private EndSigns? _signs;
    private ProgressTask? _total;
    private int _most = int.MaxValue, _room = int.MaxValue, _seenWidth;
    private bool _hideDone, _leavesNothing, _ended;
    private UiOutput? _output;
    private LiveStage? _stage;
    private Part? _part;
    private ProgressLines? _lines;
    private ChildWatch _others;

    internal TimeProvider Clock { get; } = clock ?? UI.Output.Clock;

    // ------------------------------------------------------------------ what is shown

    /// <summary>
    /// Adds a task. <paramref name="max"/> is what there is to do; without it nobody knows the end and the bar moves
    /// from side to side. Can be called from any thread, also while the others run.
    /// </summary>
    public ProgressTask Add(StyledLine label, double? max = null) => Add(label, max, alone: false);

    internal ProgressTask Add(StyledLine label, double? max, bool alone)
    {
        var task = new ProgressTask(this, label, max, alone);
        lock (_lock) _tasks.Add(task);
        Changed(task);
        return task;
    }

    /// <summary>The tasks, without their parts.</summary>
    public IReadOnlyList<ProgressTask> Tasks
    {
        get
        {
            lock (_lock) return [.. _tasks];
        }
    }

    /// <summary>
    /// Chooses the columns: <c>.Columns(c => c.Name().Bar().Bytes().Speed())</c>. A task that has ended gets its sign in front, when no
    /// <see cref="ProgressColumns.Spinner"/> draws it.
    /// </summary>
    public Progress Columns(Action<ProgressColumns> choose)
    {
        ArgumentNullException.ThrowIfNull(choose);
        var columns = new ProgressColumns();
        choose(columns);
        lock (_lock) _columns = columns;
        return Redrawn();
    }

    /// <summary>
    /// For downloads and files: the numbers are sizes in bytes, and size, speed and time left stand beside the bar:
    /// <c>UI.Progress(p => { var image = p.Bytes().Add("app image", 48_200_000); … })</c>.
    /// </summary>
    public Progress Bytes()
    {
        lock (_lock) _columns = ProgressColumns.Sizes();
        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="ProgressBarStyles"/> to the bars.</summary>
    public Progress Style(ProgressBarStyle style)
    {
        _bar = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="SpinnerStyles"/> to the tasks that run.</summary>
    public Progress Spinner(SpinnerStyle style)
    {
        _spinner = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>
    /// Shows your own icons one after the other at the tasks that run: <c>p.Spinner("◐", "◓", "◑", "◒")</c>. They can be signs, emoji or
    /// words. For another speed or color there is <see cref="SpinnerStyle.From"/>.
    /// </summary>
    public Progress Spinner(params string[] icons) => Spinner(SpinnerStyle.From(icons));

    /// <summary>
    /// Sets your own icons for tasks that have ended: <c>p.Signs("🎉", "🚧", "💥")</c>. Leave out what should stay as it is:
    /// <c>p.Signs(error: "💥")</c>.
    /// </summary>
    public Progress Signs(string? ok = null, string? warn = null, string? error = null)
    {
        _signs = new EndSigns(ok, warn, error);
        return Redrawn();
    }

    internal string SignOf(WorkState state) => state.Sign(_signs);

    /// <summary>Adds a last row with the sum of all tasks.</summary>
    public Progress Total(StyledLine? label = null)
    {
        _total = new ProgressTask(this, label ?? Said("Total"), null);
        return Redrawn();
    }

    /// <summary>Takes a task away as soon as it is done. Tasks that failed stay.</summary>
    public Progress HideDone(bool hide = true)
    {
        _hideDone = hide;
        return Redrawn();
    }

    /// <summary>Removes everything at the end. Without this the last picture stays.</summary>
    public Progress LeaveNothing(bool nothing = true)
    {
        _leavesNothing = nothing;
        return this;
    }

    /// <summary>
    /// Shows at most this many rows: the important tasks and "… 12 more". While it moves it never needs more rows than
    /// the window has, also without this.
    /// </summary>
    public Progress MaxRows(int rows)
    {
        _most = Math.Max(1, rows);
        return Redrawn();
    }

    // ------------------------------------------------------------------ while it runs

    /// <summary>Writes a text or a component above the bars. <c>UI.Say</c> and <c>Console.WriteLine</c> go there too.</summary>
    public void Say(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        (_output ?? UI.Output).Print(component);
    }

    /// <summary>Takes the bars away until the result is disposed, for example to start another program.</summary>
    public IDisposable Pause() => _stage is null ? NoPause.Instance : Loan.Begin(_output ?? UI.Output);

    /// <summary>Goes through the items and counts them in a task of their own.</summary>
    public IEnumerable<T> Track<T>(StyledLine label, IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return Items(items, () => Inner(label, CountOf(items), this) ?? Add(label, CountOf(items)));
    }

    /// <summary>Goes through the items as they come and counts them in a task of their own.</summary>
    public IAsyncEnumerable<T> Track<T>(StyledLine label, IAsyncEnumerable<T> items, double? total = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        return Items(items, () => Inner(label, total, this) ?? Add(label, total));
    }

    /// <summary>A stream that shows in a task of its own how much of it is read. Give the total when the stream does not know it.</summary>
    public Stream TrackRead(Stream stream, StyledLine label, long? total = null) =>
        new TrackedStream(stream, () => Add(label, total ?? TrackedStream.LengthOf(stream)));

    internal Progress Begin(UiOutput output)
    {
        _output = output;
        _stage = output.Stage;
        if (_stage is null) _lines = new ProgressLines(this, output);
        else _stage.Begin(_part = new Part(this), output);
        _others = ChildWatch.Begin();
        return this;
    }

    /// <summary>
    /// True for <c>UI.Progress("Copy", 100)</c>: when its task is over, the picture becomes one line as soon as something else is
    /// written, also when nobody disposes the task.
    /// </summary>
    internal bool EndsWithTask { get; init; }

    internal void Changed(ProgressTask task)
    {
        Wake();
        _lines?.See(task, _columns);
        if (EndsWithTask && _part is { IsOver: true } part) _stage!.Over(part);
    }

    /// <summary>The work is over that had this picture, see <see cref="Finish"/>.</summary>
    internal void Close(Exception? error)
    {
        _others.End();
        Finish(error);
    }

    /// <summary>Ends the picture. Tasks that nobody ended are done when their end was not known, else stopped.</summary>
    internal void Finish(Exception? error)
    {
        lock (_lock)
        {
            if (_ended) return;
            _ended = true;
        }

        _lines?.SayAll(_columns);
        IReadOnlyList<ProgressTask> tasks = Tasks;
        // With one task it is clear what failed. With several the error speaks for itself, later.
        foreach (ProgressTask task in tasks) task.Close(error, only: tasks.Count == 1);
        StopKeys();
        if (_part is null) return;
        _stage!.End(_part, width =>
        {
            _room = int.MaxValue; // here, because the last picture that moves has its own
            return _leavesNothing ? [] : RowsFor(width);
        });
    }

    private sealed class Part(Progress progress) : LivePart
    {
        internal override bool TakesKeys => progress.TakesKeys;

        internal override void Press(ConsoleKeyInfo key) => progress.Press(key);

        internal override bool IsOver => progress.EndsWithTask && progress.Tasks is { Count: > 0 } tasks && tasks.All(task => task.State.IsEnd());

        internal override void Close() => progress.Finish(null);

        internal override List<Row> Rows(int width, int height)
        {
            progress._room = height;
            return progress.RowsFor(width);
        }

        internal override TabState Tab
        {
            get
            {
                List<ProgressTask.Moment> tasks = [.. progress.Tasks.Select(t => t.Now())];
                if (tasks.Count == 0) return default;
                ProgressTask.Moment sum = ProgressTask.Sum(tasks, different: !progress._columns.HasAmount);
                int percent = (int)((sum.Part ?? 0) * 100);
                if (tasks.Exists(t => t.State == WorkState.Failed)) return new TabState(TabState.Failed, percent);
                if (sum.State == WorkState.Paused) return new TabState(TabState.Paused, percent);
                return tasks is [{ Max: null, State: WorkState.Running }] ? new TabState(TabState.Moving, 0) : new TabState(1, percent);
            }
        }

        internal override string? Doing => progress.Tasks is [{ } only] ? only.Name : progress.Tasks.FirstOrDefault(t => t.State == WorkState.Running)?.Name;

        internal override string? Failure => progress.Tasks.FirstOrDefault(t => t.State == WorkState.Failed) is { } failed ? Because(failed.Name, failed.NoteText) : Doing;
    }

    // ------------------------------------------------------------------ the picture

    /// <summary>One task in the picture. Below: the reason why it failed has no room beside the name.</summary>
    private readonly record struct Line(ProgressTask Task, ProgressTask.Moment Now, int Depth, bool Below = false);

    /// <summary>A picture that moves shows the last lines of the work, the last one shows all lines of a task that failed.</summary>
    private bool IsStill => _ended || _part is null;

    private protected override bool IsAscii => (_columns.BarLook ?? _bar).Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        ProgressColumns columns = _columns;
        TimeSpan time = Clock.GetElapsedTime(_began);
        var lines = new List<Line>();
        foreach (ProgressTask task in Tasks) Collect(lines, task, 0);
        ProgressTask.Moment? total = null;
        if (_total is not null)
        {
            List<ProgressTask.Moment> tops = [.. lines.Where(l => l.Depth == 0).Select(l => l.Now)];
            ProgressTask.Moment sum = ProgressTask.Sum(tops, different: !columns.HasAmount);
            TimeSpan elapsed = sum.State.IsEnd() ? Clock.GetElapsedTime(_began, Math.Max(_began, sum.Ended)) : time;
            total = sum with { Elapsed = elapsed };
            _total.Forecast.See(total.Value);
        }

        if (_hideDone) lines.RemoveAll(l => l.Now.State is WorkState.Done or WorkState.Skipped);
        Row keys = _room < 3 ? [] : KeysRow(width);
        string more = WorkText.Crowd(ref lines, Math.Min(_most, _room - (keys.Count > 0 ? 1 : 0)) - (total is null ? 0 : 1), l => l.Now.State, l => l.Now.Ended);

        var all = new List<Line>(lines);
        if (total is { } last) all.Add(new Line(_total!, last, 0));
        List<Row> rows = Table(columns, all, width, theme, time);
        if (more.Length > 0) rows.Insert(lines.Count, RowKit.Of(more, theme.MutedStyle));
        if (keys.Count > 0) rows.Add(keys);
        PutBelow(rows, all, width, theme);
        return rows;
    }

    /// <summary>Puts long reasons and the output of the work below the tasks, as much as the window has room for.</summary>
    private void PutBelow(List<Row> rows, List<Line> lines, int width, UiTheme theme)
    {
        int left = _room - rows.Count;
        for (int i = lines.Count - 1; i >= 0; i--) // from below, so the places above stay right
        {
            Line line = lines[i];
            if (line.Now.State is not (WorkState.Running or WorkState.Failed) || line.Task.Lines.IsEmpty && !line.Below || left <= 0) continue;
            int indent = line.Depth * 2 + 2;
            if (width - indent < 10) indent = 0;
            List<Row> log = IsStill && line.Now.State == WorkState.Failed ? line.Task.Lines.All(width - indent)
                : line.Task.Lines.Tail(Math.Min(OutputLog.Few, left), width - indent, theme);
            if (line.Below) log.InsertRange(0, RowKit.Wrap(RowKit.Clean(line.Now.Note).TrimEnd(), theme.ErrorStyle, width - indent));
            left -= log.Count;
            rows.InsertRange(i + 1, log.Indented(indent));
        }
    }

    private static void Collect(List<Line> lines, ProgressTask task, int depth)
    {
        ProgressTask.Moment now = task.Now();
        if (now.State == WorkState.Running) task.Forecast.See(now);
        lines.Add(new Line(task, now, depth));
        foreach (ProgressTask part in task.Parts()) Collect(lines, part, depth + 1);
        foreach (ProgressTask guest in task.Guests()) Collect(lines, guest, depth + 1);
    }

    /// <summary>The rows of the tasks. It marks the lines whose reason has to stand below them.</summary>
    private List<Row> Table(ProgressColumns columns, List<Line> lines, int width, UiTheme theme, TimeSpan time)
    {
        List<ProgressColumns.Column> shown = [.. columns.All];
        if (shown.Count == 0) shown = ProgressColumns.Usual().All;
        if (!columns.HasNote) shown.Add(ProgressColumns.WarningNote); // what Warn says must never get lost
        if (lines.Exists(line => line.Now.HasPieces)) shown.Insert(shown.FindLastIndex(column => column.Rank != 1) + 1, columns.Tally);
        if (UI.Plain) shown.RemoveAll(column => column.Kind == ProgressColumns.Kind.Bar);
        bool signsEnd = !shown.Exists(column => column.Kind == ProgressColumns.Kind.Sign);
        if (signsEnd && lines.Exists(line => line.Now.State.IsEnd() && line.Task != _total)) shown.Insert(0, ProgressColumns.EndSign);

        // As long as something runs a window is drawn again. There the signs turn with its clock, and in a still picture they do not turn.
        if (LiveStage.Moment is null) time = lines.Exists(l => l.Now.State == WorkState.Running) ? Motion.Time() ?? default : default;
        SpinnerStyle spinner = columns.SpinnerLook ?? _spinner;
        // In ASCII the full and the empty part of most looks would be the same sign.
        ProgressBarStyle look = theme.Glyphs == ThemeGlyphs.Ascii ? ProgressBarStyles.Ascii : columns.BarLook ?? _bar;
        // At the end nothing jumps any more, so the numbers move together and a warning has more room.
        bool over = lines.TrueForAll(l => l.Now.State.IsEnd()) && lines.Exists(l => (l.Now.Note.Length > 0 || l.Now.HasPieces) && Reason(l, theme) is null);
        var cells = new Dictionary<ProgressColumns.Column, List<Row>>();
        var widths = new Dictionary<ProgressColumns.Column, int>();
        foreach (ProgressColumns.Column column in shown)
        {
            var own = new List<Row>(lines.Count);
            int widest = 0;
            foreach (Line line in lines)
            {
                ProgressTask.Moment now = line.Below ? line.Now with { Note = string.Empty } : line.Now;
                var cell = new ProgressColumns.Cell(line.Task, now, theme, time, ReferenceEquals(line.Task, _total), width);
                Row row = column.Kind switch
                {
                    ProgressColumns.Kind.Sign => signsEnd && !now.State.IsEnd() ? [] : Sign(now, spinner, time, theme, cell.IsSum),
                    ProgressColumns.Kind.Name => RowKit.Of(RowKit.Space(line.Depth * 2), default).Put(column.Draw(cell)),
                    // Something small that runs inside of a task often counts nothing.
                    ProgressColumns.Kind.Amount when line.Task.IsGuest && line.Now is { Max: null, Value: 0 } => [],
                    _ => column.Draw(cell),
                };
                own.Add(row);
                // The reason of a failed task takes the place of its numbers, so it does not make a column wider.
                bool replaced = Reason(line, theme) is not null && column.Kind is not (ProgressColumns.Kind.Sign or ProgressColumns.Kind.Name);
                if (!replaced) widest = Math.Max(widest, Math.Max(row.Columns(), over ? 0 : column.Least?.Invoke(cell) ?? 0));
            }

            cells[column] = own;
            // The names stay where they are, only a word or a long bar that moved leaves no gap behind.
            int seen = Widest(column, widest, width);
            bool stays = column.Kind != ProgressColumns.Kind.Sign ? !over : seen <= 2 || !IsStill || !lines.TrueForAll(l => l.Now.State.IsEnd());
            widths[column] = stays ? seen : widest;
        }

        Fit(shown, widths, width);

        ProgressColumns.Column? bar = shown.Find(c => c.Kind == ProgressColumns.Kind.Bar);
        int name = shown.FindIndex(c => c.Kind == ProgressColumns.Kind.Name);
        int beside = name < 0 ? 0 : width - shown.Take(name + 1).Sum(c => widths[c] + Gap(c));
        if (IsStill && LiveStage.Moment is null && MovesBelow(lines, beside, theme)) return Table(columns, lines, width, theme, time);
        var rows = new List<Row>(lines.Count);
        for (int i = 0; i < lines.Count; i++)
        {
            var row = new Row();
            for (int c = 0; c < shown.Count; c++)
            {
                ProgressColumns.Column column = shown[c];
                if (widths[column] == 0) continue;
                if (c > 0 && row.Count > 0) row.Put(Gap(shown[c - 1]) == 1 ? " " : "  ", default);
                if (c == name + 1 && name >= 0 && Reason(lines[i], theme) is { } reason)
                {
                    row.Put(reason.Cut(Math.Max(0, width - row.Columns())));
                    break;
                }

                Row cell = column == bar
                    ? BarOf(lines[i], look, widths[column], time, theme)
                    : cells[column][i];
                row.Put(cell.Aligned(widths[column], column.Right ? TextAlignment.Right : TextAlignment.Left));
            }

            rows.Add(row);
        }

        return rows;
    }

    /// <summary>At the end the whole reason is there: one that is wider than this room goes below its task. True when there is a new one.</summary>
    private bool MovesBelow(List<Line> lines, int room, UiTheme theme)
    {
        bool moves = false;
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].Now is not { State: WorkState.Failed, Note.Length: > 0 } || Reason(lines[i], theme) is not { } reason || reason.Columns() <= room) continue;
            lines[i] = lines[i] with { Below = true };
            moves = true;
        }

        return moves;
    }

    /// <summary>The widest cell of this column so far. Another thread may draw the last picture at the same time.</summary>
    private int Widest(ProgressColumns.Column column, int cell, int width)
    {
        lock (_seen)
        {
            if (_seenWidth != width) _seen.Clear();
            _seenWidth = width;
            return _seen[column] = Math.Max(cell, _seen.GetValueOrDefault(column));
        }
    }

    private static Row BarOf(Line line, ProgressBarStyle look, int columns, TimeSpan time, UiTheme theme)
    {
        ProgressTask.Moment now = line.Now;
        // It has a name and maybe a text. A bar that only moves from side to side would say nothing more.
        if (line.Task.IsGuest && now.Max is null) return [];
        double? part = now.State == WorkState.Waiting ? 0 : now.Part;
        if (look.Glides && LiveStage.Moment is not null && now.State == WorkState.Running && part is { } known) part = line.Task.Glide.At(known, time);
        double all = now.Max is > 0 and { } max ? Math.Max(max, now.Value) : Math.Max(1, now.Value);
        return new ProgressBar().Style(Look(look, now)).BarRow(columns, part, time, theme, now.Failed / all, now.Skipped / all);
    }

    private static int Gap(ProgressColumns.Column before) => before.Kind == ProgressColumns.Kind.Sign ? 1 : 2;

    /// <summary>Takes columns away, the least important one first, until the bar has room. Then the names get shorter.</summary>
    private static void Fit(List<ProgressColumns.Column> shown, Dictionary<ProgressColumns.Column, int> widths, int width)
    {
        shown.RemoveAll(c => widths[c] == 0 && c.Kind != ProgressColumns.Kind.Bar);
        ProgressColumns.Column? bar = shown.Find(c => c.Kind == ProgressColumns.Kind.Bar);
        ProgressColumns.Column? name = shown.Find(c => c.Kind == ProgressColumns.Kind.Name);
        if (name is not null && bar is not null) widths[name] = Math.Min(widths[name], Math.Max(12, width * 2 / 5));

        int Used() => shown.Sum(c => c == bar ? LeastBar : widths[c]) + shown.SkipLast(1).Sum(Gap);
        foreach (ProgressColumns.Column column in shown.Where(c => c.Rank > 0).OrderBy(c => c.Rank).ToList())
        {
            if (Used() <= width || column.Rank == 7) break; // the percent number is shorter than any bar
            shown.Remove(column);
        }

        // Still too wide: shorter names, then no bar, then even shorter names, then no sign and no percent number.
        void Shorten(int least)
        {
            if (name is not null && Used() > width) widths[name] = Math.Max(Math.Min(widths[name], least), widths[name] - (Used() - width));
        }

        Shorten(6);
        if (bar is not null && Used() > width && shown.Count > 1)
        {
            shown.Remove(bar);
            bar = null;
        }

        Shorten(4);
        if (Used() > width) shown.RemoveAll(c => c.Kind == ProgressColumns.Kind.Tally); // the sign still says that something failed
        while (Used() > width && shown.Count > 1) shown.Remove(shown.Find(c => c != name)!);
        Shorten(1);
        if (bar is not null) widths[bar] = Math.Max(1, width - Used() + LeastBar);
    }

    private Row Sign(ProgressTask.Moment now, SpinnerStyle spinner, TimeSpan time, UiTheme theme, bool isSum)
    {
        if (isSum) return [];
        Row sign = now.State == WorkState.Running && !UI.Plain
            ? spinner.Row(time, theme, now.Warned ? theme.WarningStyle : null)
            : RowKit.Of(SignOf(now.State), now.State.Tone().Style(theme).Bold(now.State == WorkState.Failed));
        return sign.Pad(_signs?.Room ?? 0); // the room is there before the first task has ended
    }

    /// <summary>Why a task failed or was skipped. It stands in the place of the bar.</summary>
    private Row? Reason(Line line, UiTheme theme) => line.Now.State switch
    {
        _ when line.Below || line.Task == _total || line.Now.Note.Length == 0 && line.Task.HasParts => null, // the bar says more
        WorkState.Failed => RowKit.Of(line.Now.Note.Length > 0 ? line.Now.Note : Said("failed"), theme.ErrorStyle),
        WorkState.Skipped => RowKit.Of(UI.Plain ? line.Now.Note : line.Now.Note.Length > 0 ? Said($"skipped: {line.Now.Note}") : Said("skipped"), theme.MutedStyle),
        _ => null,
    };

    /// <summary>The color of a bar says how the task is.</summary>
    private static ProgressBarStyle Look(ProgressBarStyle look, ProgressTask.Moment now) => now switch
    {
        { State: WorkState.Done } or { State: WorkState.Warning, Warned: false } => look with { Paint = ChartPaint.Accent, Tone = Tone.Success },
        { State: WorkState.Failed } => look with { Paint = ChartPaint.Accent, Tone = Tone.Error },
        { State: WorkState.Warning } or { Warned: true } => look with { Paint = ChartPaint.Accent, Tone = Tone.Warning },
        { State: not WorkState.Running } => look with { Paint = ChartPaint.Accent, Tone = Tone.Muted },
        _ => look,
    };
}
