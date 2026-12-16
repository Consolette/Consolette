using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// Several tasks below each other, each with its bar. <c>UI.Progress(p => { var copy = p.Add("Copy", 100); … })</c> draws
/// it while the work runs. It is a component too: printed it is a still picture, and it can stand inside a pane.
/// </summary>
/// <param name="clock">Another clock, for tests. Without it the real time counts.</param>
#pragma warning disable CA1001 // Its tasks end with it, there is nothing that must be given back.
public sealed class Progress(TimeProvider? clock = null) : UiBlock<Progress>
#pragma warning restore CA1001
{
    private const int LeastBar = 8;

    private readonly Lock _lock = new();
    private readonly List<ProgressTask> _tasks = [];
    private readonly Dictionary<ProgressColumns.Column, int> _seen = []; // the widest cell so far, so that nothing jumps
    private readonly long _began = (clock ?? TimeProvider.System).GetTimestamp();
    private ProgressColumns _columns = ProgressColumns.Usual();
    private ProgressBarStyle _bar = ProgressBarStyles.Line;
    private SpinnerStyle _spinner = SpinnerStyles.Dots;
    private ProgressTask? _total;
    private int _most = int.MaxValue, _room = int.MaxValue, _seenWidth;
    private bool _hideDone, _leavesNothing, _ended;
    private UiOutput? _output;
    private LiveStage? _stage;
    private Part? _part;
    private ProgressLines? _lines;

    internal TimeProvider Clock { get; } = clock ?? TimeProvider.System;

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

    /// <summary>Chooses the columns: <c>.Columns(c => c.Name().Bar().Bytes().Speed())</c>.</summary>
    public Progress Columns(Action<ProgressColumns> choose)
    {
        ArgumentNullException.ThrowIfNull(choose);
        var columns = new ProgressColumns();
        choose(columns);
        lock (_lock) _columns = columns;
        return this;
    }

    /// <summary>Applies a look from <see cref="ProgressBarStyles"/> to the bars.</summary>
    public Progress Style(ProgressBarStyle style)
    {
        _bar = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Applies a look from <see cref="SpinnerStyles"/> to the tasks that run.</summary>
    public Progress Spinner(SpinnerStyle style)
    {
        _spinner = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Adds a last row with the sum of all tasks.</summary>
    public Progress Total(StyledLine? label = null)
    {
        _total = new ProgressTask(this, label ?? "Total", null);
        return this;
    }

    /// <summary>Takes a task away as soon as it is done. Tasks that failed stay.</summary>
    public Progress HideDone(bool hide = true)
    {
        _hideDone = hide;
        return this;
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
        return this;
    }

    // ------------------------------------------------------------------ while it runs

    /// <summary>Writes a line with tags above the bars. <c>UI.Say</c> and <c>Console.WriteLine</c> go there too.</summary>
    public void Say(MarkupText text) => Say((UiComponent)UI.Markup(text));

    /// <summary>Writes a line with tags above the bars.</summary>
    public void Say(string text) => Say((UiComponent)UI.Markup(text));

    /// <summary>Writes a component above the bars.</summary>
    public void Say(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        (_output ?? UI.Output).Print(component);
    }

    /// <summary>Takes the bars away until the result is disposed, for example to start another program.</summary>
    public IDisposable Pause() => _stage?.Pause() ?? NoPause.Instance;

    /// <summary>Goes through the items and counts them in a task of their own.</summary>
    public IEnumerable<T> Track<T>(IEnumerable<T> items, StyledLine label)
    {
        ArgumentNullException.ThrowIfNull(items);
        return Items(items, () => Add(label, CountOf(items)));
    }

    /// <summary>Goes through the items as they come and counts them in a task of their own.</summary>
    public IAsyncEnumerable<T> Track<T>(IAsyncEnumerable<T> items, StyledLine label, double? total = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        return Items(items, () => Add(label, total));
    }

    /// <summary>A stream that shows in a task of its own how much of it is read. Give the total when the stream does not know it.</summary>
    public Stream TrackRead(Stream stream, StyledLine label, long? total = null) =>
        new TrackedStream(stream, () => Add(label, total ?? TrackedStream.LengthOf(stream)));

    internal static double? CountOf<T>(IEnumerable<T> items) => items.TryGetNonEnumeratedCount(out int count) ? count : null;

    internal static IEnumerable<T> Items<T>(IEnumerable<T> items, Func<ProgressTask> begin)
    {
        using ProgressTask task = begin();
        foreach (T item in items)
        {
            yield return item;
            task.Advance();
        }

        task.Complete();
    }

    internal static async IAsyncEnumerable<T> Items<T>(IAsyncEnumerable<T> items, Func<ProgressTask> begin,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using ProgressTask task = begin();
        await foreach (T item in items.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            yield return item;
            task.Advance();
        }

        task.Complete();
    }

    internal Progress Begin(UiOutput output)
    {
        _output = output;
        _stage = output.Stage;
        if (_stage is null) _lines = new ProgressLines(this, output);
        else _stage.Begin(_part = new Part(this), output);
        return this;
    }

    internal void Changed(ProgressTask task) => _lines?.See(task, _columns);

    /// <summary>Ends the picture. Tasks that nobody ended are done when their end was not known, else stopped.</summary>
    internal void Finish(Exception? error)
    {
        lock (_lock)
        {
            if (_ended) return;
            _ended = true;
        }

        IReadOnlyList<ProgressTask> tasks = Tasks;
        // With one task it is clear what failed. With several the error speaks for itself, later.
        foreach (ProgressTask task in tasks) task.Close(error, only: tasks.Count == 1);
        _room = int.MaxValue;
        if (_part is not null) _stage!.End(_part, width => _leavesNothing ? [] : RowsFor(width));
    }

    private sealed class Part(Progress progress) : LivePart
    {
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
                if (tasks.Exists(t => t.State == WorkState.Failed)) return new TabState(2, percent);
                if (sum.State == WorkState.Paused) return new TabState(4, percent);
                return tasks is [{ Max: null, State: WorkState.Running }] ? new TabState(3, 0) : new TabState(1, percent);
            }
        }
    }

    // ------------------------------------------------------------------ the picture

    private readonly record struct Line(ProgressTask Task, ProgressTask.Moment Now, int Depth);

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
            _total.Forecast.See(elapsed.TotalSeconds, sum.Value, sum.Max);
        }

        if (_hideDone) lines.RemoveAll(l => l.Now.State is WorkState.Done or WorkState.Skipped);
        string more = WorkText.Crowd(ref lines, Math.Min(_most, _room) - (total is null ? 0 : 1), l => l.Now.State, l => l.Now.Ended);

        var all = new List<Line>(lines);
        if (total is { } last) all.Add(new Line(_total!, last, 0));
        List<Row> rows = Table(columns, all, width, theme, time);
        if (more.Length > 0) rows.Insert(lines.Count, RowKit.Of(more, theme.MutedStyle));
        return rows;
    }

    private static void Collect(List<Line> lines, ProgressTask task, int depth)
    {
        ProgressTask.Moment now = task.Now();
        if (now.State == WorkState.Running) task.Forecast.See(now.Elapsed.TotalSeconds, now.Value, now.Max);
        lines.Add(new Line(task, now, depth));
        foreach (ProgressTask part in task.Parts()) Collect(lines, part, depth + 1);
    }

    private List<Row> Table(ProgressColumns columns, List<Line> lines, int width, UiTheme theme, TimeSpan time)
    {
        List<ProgressColumns.Column> shown = [.. columns.All];
        if (shown.Count == 0) shown = ProgressColumns.Usual().All;
        if (!columns.HasNote) shown.Add(ProgressColumns.WarningNote); // what Warn says must never get lost
        if (_seenWidth != width) _seen.Clear();
        _seenWidth = width;
        if (UI.Plain) shown.RemoveAll(column => column.Kind == ProgressColumns.Kind.Bar);

        SpinnerStyle spinner = columns.SpinnerLook ?? _spinner;
        // In ASCII the full and the empty part of most looks would be the same sign.
        ProgressBarStyle look = theme.Glyphs == ThemeGlyphs.Ascii ? ProgressBarStyles.Ascii : columns.BarLook ?? _bar;
        // At the end nothing jumps any more, so the numbers move together and a warning has more room.
        bool over = lines.TrueForAll(l => l.Now.State.IsEnd()) && lines.Exists(l => l.Now.Note.Length > 0 && Reason(l, theme) is null);
        var cells = new Dictionary<ProgressColumns.Column, List<Row>>();
        var widths = new Dictionary<ProgressColumns.Column, int>();
        foreach (ProgressColumns.Column column in shown)
        {
            var own = new List<Row>(lines.Count);
            int widest = 0;
            foreach (Line line in lines)
            {
                var cell = new ProgressColumns.Cell(line.Task, line.Now, theme, time, ReferenceEquals(line.Task, _total));
                Row row = column.Kind switch
                {
                    ProgressColumns.Kind.Sign => Sign(line.Now, spinner, time, theme, cell.IsSum),
                    ProgressColumns.Kind.Name => RowKit.Of(RowKit.Space(line.Depth * 2), default).Put(column.Draw(cell)),
                    _ => column.Draw(cell),
                };
                own.Add(row);
                // The reason of a failed task takes the place of its numbers, so it does not make a column wider.
                bool replaced = Reason(line, theme) is not null && column.Kind is not (ProgressColumns.Kind.Sign or ProgressColumns.Kind.Name);
                if (!replaced) widest = Math.Max(widest, Math.Max(row.Columns(), over ? 0 : column.Least?.Invoke(cell) ?? 0));
            }

            cells[column] = own;
            widths[column] = over ? widest : _seen[column] = Math.Max(widest, _seen.GetValueOrDefault(column));
        }

        Fit(shown, widths, width);

        ProgressColumns.Column? bar = shown.Find(c => c.Kind == ProgressColumns.Kind.Bar);
        int name = shown.FindIndex(c => c.Kind == ProgressColumns.Kind.Name);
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
                    ? new ProgressBar().Style(Look(look, lines[i].Now)).BarRow(widths[column], lines[i].Now.State == WorkState.Waiting ? 0 : lines[i].Now.Part, time, theme)
                    : cells[column][i];
                row.Put(cell.Aligned(widths[column], column.Right ? TextAlignment.Right : TextAlignment.Left));
            }

            rows.Add(row);
        }

        return rows;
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
        while (Used() > width && shown.Count > 1) shown.Remove(shown.Find(c => c != name)!);
        Shorten(1);
        if (bar is not null) widths[bar] = Math.Max(1, width - Used() + LeastBar);
    }

    private static Row Sign(ProgressTask.Moment now, SpinnerStyle spinner, TimeSpan time, UiTheme theme, bool isSum)
    {
        if (isSum) return [];
        return now.State == WorkState.Running && !UI.Plain
            ? spinner.Row(time, theme, now.Warned ? theme.WarningStyle : null)
            : RowKit.Of(now.State.Sign(), now.State.Tone().Style(theme).WithBold(now.State == WorkState.Failed));
    }

    /// <summary>Why a task failed or was skipped. It stands in the place of the bar.</summary>
    private Row? Reason(Line line, UiTheme theme) => line.Now.State switch
    {
        _ when line.Task == _total || line.Now.Note.Length == 0 && line.Task.HasParts => null, // the bar says more
        WorkState.Failed => RowKit.Of(line.Now.Note.Length > 0 ? line.Now.Note : "failed", theme.ErrorStyle),
        WorkState.Skipped => RowKit.Of(UI.Plain ? line.Now.Note : line.Now.Note.Length > 0 ? "skipped: " + line.Now.Note : "skipped", theme.MutedStyle),
        _ => null,
    };

    /// <summary>The color of a bar says how the task is.</summary>
    private static ProgressBarStyle Look(ProgressBarStyle look, ProgressTask.Moment now) => now switch
    {
        { State: WorkState.Done } => look with { Paint = ChartPaint.Accent, Tone = Tone.Success },
        { State: WorkState.Failed } => look with { Paint = ChartPaint.Accent, Tone = Tone.Error },
        { State: WorkState.Warning } or { Warned: true } => look with { Paint = ChartPaint.Accent, Tone = Tone.Warning },
        { State: not WorkState.Running } => look with { Paint = ChartPaint.Accent, Tone = Tone.Muted },
        _ => look,
    };
}
