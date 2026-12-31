using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Steps that follow each other, like a build or an installation:
/// <c>new TaskList().Add("Restore", Restore).Add("Build", Build).Run()</c>. Every step shows if it waits, runs, is done
/// or failed, and how long it took. After a step that failed the others do not run.
/// </summary>
/// <param name="clock">Another clock, for tests. Without it the real time counts.</param>
public sealed class TaskList(TimeProvider? clock = null) : UiBlock<TaskList>
{
    private readonly List<TaskStep> _steps = [];
    private TaskListStyle _style { get => UI.Plain ? PlainLooks.Tasks : field; set; } = TaskListStyles.Marks;
    private SpinnerStyle? _spinner; // null: the one of the look
    private EndSigns? _signs;
    private int _together = 1, _room = int.MaxValue, _signRoom;
    private bool _keepsGoing, _live;
    private long _began;
    private TaskList? _around; // the list in which this one is a group

    internal TimeProvider Clock { get; private set; } = clock ?? TimeProvider.System;

    /// <summary>The steps in their order.</summary>
    public IReadOnlyList<TaskStep> Steps => _steps;

    /// <summary>The first error of a step, also of one inside a group. Null when there was none.</summary>
    public Exception? Error => _steps.Select(s => s.Error ?? s.Parts?.Error).FirstOrDefault(e => e is not null);

    // ------------------------------------------------------------------ the steps

    /// <summary>Adds a step. The work gets the step, so it can show a text or say that it is not necessary.</summary>
    public TaskList Add(StyledLine title, Func<TaskStep, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Add(new TaskStep(this, title, work));
    }

    /// <summary>Adds a step. The work gets the step, so it can show a text or say that it is not necessary.</summary>
    public TaskList Add(StyledLine title, Action<TaskStep> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Add(title, step =>
        {
            work(step);
            return Task.CompletedTask;
        });
    }

    /// <summary>Adds a step.</summary>
    public TaskList Add(StyledLine title, Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Add(title, _ => work());
    }

    /// <summary>Adds a step.</summary>
    public TaskList Add(StyledLine title, Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Add(title, _ => work());
    }

    /// <summary>Adds a step that does not run here, for a list that only shows how something went.</summary>
    public TaskList Add(StyledLine title, WorkState state, double seconds = 0, StyledLine? text = null) =>
        Add(new TaskStep(this, title, state, seconds, text));

    /// <summary>
    /// Adds a step that is made of steps: <c>.Group("Test", g => g.Together().Add("Unit", …).Add("Browser", …))</c>.
    /// </summary>
    public TaskList Group(StyledLine title, Action<TaskList> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var parts = new TaskList(Clock) { _around = this };
        steps(parts);
        return Add(new TaskStep(this, title, null, parts));
    }

    /// <summary>Adds a group that does not run here, for a list that only shows how something went.</summary>
    public TaskList Group(StyledLine title, WorkState state, double seconds, Action<TaskList> steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var parts = new TaskList(Clock) { _around = this };
        steps(parts);
        return Add(new TaskStep(this, title, state, seconds, string.Empty, parts));
    }

    private TaskList Add(TaskStep step)
    {
        _steps.Add(step);
        return Redrawn();
    }

    /// <summary>A step looks different now. A window shows the outermost list, so that one has to hear of it.</summary>
    internal void Changed()
    {
        Wake();
        _around?.Changed();
    }

    /// <summary>Lets the steps of this list run at the same time, at most <paramref name="most"/> of them.</summary>
    public TaskList Together(int most = int.MaxValue)
    {
        _together = Math.Max(1, most);
        return this;
    }

    /// <summary>Runs the other steps too when one failed.</summary>
    public TaskList KeepGoing(bool keep = true)
    {
        _keepsGoing = keep;
        return this;
    }

    /// <summary>
    /// Tries the step that was added last again when it fails, this many times. <paramref name="wait"/> is the time before every new
    /// try: <c>.Add("Upload", Upload).Retry(3, wait: TimeSpan.FromSeconds(2))</c>.
    /// </summary>
    public TaskList Retry(int times, TimeSpan wait = default)
    {
        if (_steps.Count > 0) (_steps[^1].Tries, _steps[^1].Wait) = (1 + Math.Max(0, times), wait);
        return this;
    }

    /// <summary>
    /// Says how to take back the step that was added last: <c>.Add("Migrate", Migrate).Undo(Restore)</c>. When a later step fails or the
    /// list is cancelled, all finished steps are taken back, from the last one to the first one. Ctrl+C does it too: the step that runs
    /// is asked to stop, see <see cref="TaskStep.Token"/>, the finished ones are taken back, and the program ends with exit code 130. A
    /// second Ctrl+C ends it at once. With <see cref="KeepGoing"/> nothing is taken back.
    /// </summary>
    public TaskList Undo(Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (_steps.Count > 0) _steps[^1].Undo = work;
        return this;
    }

    /// <summary>Says how to take back the step that was added last.</summary>
    public TaskList Undo(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Undo(() =>
        {
            work();
            return Task.CompletedTask;
        });
    }

    /// <summary>Leaves out the step that was added last when it is not necessary.</summary>
    public TaskList SkipIf(bool notNeeded, StyledLine? reason = null)
    {
        if (_steps.Count > 0 && notNeeded) _steps[^1].NotNeeded = reason.Plain();
        return this;
    }

    /// <summary>Applies a look from <see cref="TaskListStyles"/>.</summary>
    public TaskList Style(TaskListStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="SpinnerStyles"/> to the steps that run.</summary>
    public TaskList Spinner(SpinnerStyle style)
    {
        _spinner = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>
    /// Shows your own icons one after the other at the steps that run: <c>.Spinner("◐", "◓", "◑", "◒")</c>. They can be signs, emoji or
    /// words. For another speed or color there is <see cref="SpinnerStyle.From"/>.
    /// </summary>
    public TaskList Spinner(params string[] icons) => Spinner(SpinnerStyle.From(icons));

    /// <summary>
    /// Sets your own icons for steps that have ended: <c>.Signs("🎉", "🚧", "💥")</c>. Leave out what should stay as it is:
    /// <c>.Signs(error: "💥")</c>.
    /// </summary>
    public TaskList Signs(string? ok = null, string? warn = null, string? error = null)
    {
        _signs = new EndSigns(ok, warn, error);
        return Redrawn();
    }

    // ------------------------------------------------------------------ running

    /// <summary>
    /// Runs the steps and shows them. Returns true when all of them went well, see <see cref="Error"/>. Ctrl+C ends the program; when a
    /// step has an <see cref="Undo(Action)"/>, the finished steps are taken back before.
    /// </summary>
    public bool Run(CancellationToken cancellationToken = default) => RunAsync(cancellationToken).GetAwaiter().GetResult();

    /// <summary>
    /// Runs the steps and shows them. Returns true when all of them went well. When it is cancelled it throws, like
    /// everything else that takes a token.
    /// </summary>
    public async Task<bool> RunAsync(CancellationToken cancellationToken = default)
    {
        if (_keepsGoing || !HasUndo || OperatingSystem.IsBrowser()) return await RunAll(cancellationToken).ConfigureAwait(false);
        try
        {
            using var key = new CtrlCWatch(cancellationToken);
            return await RunAll(key.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken); // the program looks for its own token
        }
        catch (OperationCanceledException) when (RemoteTerminal.Now is not null)
        {
            throw PromptLoop.Quietly(string.Empty); // Ctrl+C at the other end of a connection ends the program of that person alone
        }
    }

    /// <summary>The first step that went wrong, also in a group.</summary>
    private TaskStep? Failed => _steps.Find(step => step.State == WorkState.Failed) is { } step ? step.Parts?.Failed ?? step : null;

    private bool HasUndo => _steps.Exists(step => step.Undo is not null || step.Parts is { HasUndo: true });

    private async Task<bool> RunAll(CancellationToken cancellationToken)
    {
        UiOutput output = UI.Output;
        LiveStage? stage = output.Stage;
        SetUp(clock ?? output.Clock, string.Empty);
        foreach (TaskStep step in _steps) step.Reset();
        var part = new Part(this);
        stage?.Begin(part, output);
        TaskLines? lines = stage is null ? new TaskLines(output, TitleLine, _signs) : null;
        try
        {
            bool good = await RunSteps(lines, cancellationToken).ConfigureAwait(false);
            if (!good && !_keepsGoing) await TakeBack(lines).ConfigureAwait(false);
            return good;
        }
        catch (OperationCanceledException) when (!_keepsGoing)
        {
            await TakeBack(lines).ConfigureAwait(false);
            throw;
        }
        finally
        {
            if (stage is null) _live = false;
            stage?.End(part, width =>
            {
                (_room, _live) = (int.MaxValue, false); // here, because the last picture that moves has its own
                return RowsFor(width);
            });
        }
    }

    private void SetUp(TimeProvider time, string path)
    {
        Clock = time;
        _live = true;
        _began = time.GetTimestamp();
        foreach (TaskStep step in _steps)
        {
            step.Path = path + step.Title;
            step.Parts?.SetUp(time, step.Path + " / ");
        }
    }

    internal void Reset() => _steps.ForEach(s => s.Reset());

    internal async Task TakeBack(TaskLines? lines)
    {
        for (int i = _steps.Count - 1; i >= 0; i--) await _steps[i].TakeBack(lines).ConfigureAwait(false);
    }

    internal async Task<bool> RunSteps(TaskLines? lines, CancellationToken token)
    {
        bool good = true;
        using var room = new SemaphoreSlim(_together);
        async Task One(TaskStep step)
        {
            await room.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                if (token.IsCancellationRequested || !Volatile.Read(ref good) && !_keepsGoing)
                {
                    step.Miss();
                    lines?.Missed(step);
                }
                else if (!await step.Work(lines, token).ConfigureAwait(false)) Volatile.Write(ref good, false);
            }
            finally
            {
                room.Release();
            }
        }

        // One after the other or all together: the semaphore lets them in, in their order.
        if (_together == 1)
        {
            foreach (TaskStep step in _steps)
            {
                try
                {
                    await One(step).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    // The steps after it are marked too, then it is thrown below.
                }
            }
        }
        else
        {
            await Task.WhenAll(_steps.Select(One)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }

        token.ThrowIfCancellationRequested();
        return good;
    }

    private sealed class Part(TaskList list) : LivePart
    {
        internal override List<Row> Rows(int width, int height)
        {
            list._room = height;
            return list.RowsFor(width);
        }

        internal override TabState Tab
        {
            get
            {
                List<WorkState> states = [.. list._steps.Select(s => s.State)];
                int percent = states.Count == 0 ? 0 : states.Count(s => s.IsEnd()) * 100 / states.Count;
                return new TabState(states.Contains(WorkState.Failed) ? TabState.Failed : 1, percent);
            }
        }

        internal override string? Doing => list._steps.Find(s => s.State == WorkState.Running)?.Title;

        internal override string? Failure => list.Failed is { } step ? Because(step.Title, step.Now().Text) : Doing;
    }

    // ------------------------------------------------------------------ the picture

    /// <summary>One step in the picture. Branch: the lines of a tree in front of it.</summary>
    private readonly record struct Line(TaskStep.Moment Now, int Depth, string Branch, string Below, int Number, int Of);

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (_steps.Count == 0) return RowKit.NoData(theme);
        int room = Math.Max(1, _room - (TitleText.Length > 0 ? 1 : 0));

        List<Line> lines = Collect(this, 0, string.Empty, foldsDone: false);
        bool runs = lines.Exists(l => l.Now.State == WorkState.Running);
        TimeSpan? moment = runs ? Motion.Time((_spinner ?? _style.Spinner).Interval) : LiveStage.Moment; // a window is drawn again as long as a step runs
        TimeSpan time = _live ? Clock.GetElapsedTime(_began) : moment ?? default;
        _signRoom = SignRoom(theme, _live || runs);
        if (_style.Shape == TaskListShape.Chain) return Chain(lines, width, time, theme);
        List<Row> rows = Picture(lines, width, time, theme, int.MaxValue);
        if (rows.Count <= room) return rows;

        // Not enough room: first the groups that are done show only their title, then the important steps stay.
        lines = Collect(this, 0, string.Empty, foldsDone: true);
        for (int most = Math.Min(lines.Count, room); ; most--)
        {
            List<Line> some = lines;
            string more = WorkText.Crowd(ref some, most, l => l.Now.State, l => l.Now.Ended);
            rows = Picture(some, width, time, theme, 2);
            if (more.Length > 0) rows.Add(RowKit.Of(more, theme.MutedStyle));
            if (rows.Count <= room || most <= 1) return rows;
        }
    }

    private List<Line> Collect(TaskList list, int depth, string branch, bool foldsDone)
    {
        var lines = new List<Line>();
        for (int i = 0; i < list._steps.Count; i++)
        {
            TaskStep step = list._steps[i];
            TaskStep.Moment now = step.Now();
            bool last = i == list._steps.Count - 1, tree = _style.Shape == TaskListShape.Tree;
            string below = tree ? branch + (last ? "   " : "│  ") : RowKit.Space(depth * 2);
            lines.Add(new Line(now, depth, tree ? branch + (last ? "└─ " : "├─ ") : below, below, i + 1, list._steps.Count));
            if (step.Parts is { } parts && !(foldsDone && now.State is WorkState.Done or WorkState.Skipped or WorkState.Waiting))
                lines.AddRange(Collect(parts, depth + 1, below, foldsDone));
        }

        return lines;
    }

    /// <summary>The look of the signs. In ASCII the ones of some looks would become the same one.</summary>
    private TaskListStyle SignLook(UiTheme theme) =>
        theme.Glyphs == ThemeGlyphs.Ascii && !UI.Plain && _style is { Ascii: false, Filled: false } ? TaskListStyles.Marks : _style;

    /// <summary>The sign of a state. Empty: a spinner.</summary>
    private string SignOf(WorkState state, UiTheme theme) =>
        state is WorkState.Running or WorkState.Paused && _spinner is not null && !UI.Plain ? string.Empty : _signs?.Of(state) ?? SignLook(theme).SignOf(state);

    /// <summary>
    /// All signs of a list get the same width, so that the titles stand below each other and stay where they are when a step ends. When
    /// nothing runs any more, only an emoji keeps its room: a word or a long bar that moved leaves no gap behind.
    /// </summary>
    private int SignRoom(UiTheme theme, bool moves)
    {
        if (UI.Plain) return 0;
        int room = 0;
        for (WorkState state = WorkState.Waiting; state <= WorkState.Stopped; state++) room = Math.Max(room, CharacterWidth.Width(SignOf(state, theme)));
        if (SignOf(WorkState.Running, theme).Length > 0) return room;
        SpinnerStyle spinner = _spinner ?? _style.Spinner;
        int own = spinner.IsLostIn(theme) ? 1 : spinner.Room;
        return moves || own <= 2 ? Math.Max(room, own) : room;
    }

    private Row Sign(WorkState state, TimeSpan time, UiTheme theme)
    {
        string sign = SignOf(state, theme);
        UiStyle color = !_style.Filled ? state.Tone().Style(theme).Bold(false)
            : state is WorkState.Waiting or WorkState.Skipped or WorkState.Stopped ? theme.MutedStyle.On(theme.Surface)
            : RowKit.Filled(state.Tone().Color(theme)).Bold();
        Row mark = (sign.Length == 0 ? (_spinner ?? _style.Spinner).Row(time, theme, _style.Filled ? color : null) : RowKit.Of(sign, color))
            .Pad(_signRoom, _style.Filled ? color : default);
        if (_style.Around.Open.Length == 0) return mark;
        return RowKit.Of(_style.Around.Open, theme.MutedStyle).Put(mark).Put(_style.Around.Close, theme.MutedStyle);
    }

    private static UiStyle TitleStyle(WorkState state, UiTheme theme) => state switch
    {
        WorkState.Running => theme.TextStyle.Bold(),
        WorkState.Failed => theme.ErrorStyle,
        WorkState.Done or WorkState.Warning => theme.TextStyle,
        _ => theme.MutedStyle,
    };

    private static string TimeOf(TaskStep.Moment now) => now.State switch
    {
        WorkState.Running when now.Elapsed is { TotalSeconds: >= 1 } time => WorkText.Runs(time),
        WorkState.Done or WorkState.Warning or WorkState.Failed when now.Elapsed is { } time => WorkText.Took(time),
        _ => string.Empty,
    };

    /// <summary>The text beside the title. An error has its own rows below it.</summary>
    private static Row TextOf(TaskStep.Moment now, UiTheme theme) => now.State switch
    {
        WorkState.Failed => [],
        WorkState.Skipped => RowKit.Of(UI.Plain ? now.Text : now.Text.Length > 0 ? Said($"skipped: {now.Text}") : Said("skipped"), theme.MutedStyle),
        _ => RowKit.Of(now.Text, now.State == WorkState.Warning ? theme.WarningStyle : theme.MutedStyle),
    };

    private List<Row> Picture(List<Line> lines, int width, TimeSpan time, UiTheme theme, int errorRows)
    {
        if (_style.Shape == TaskListShape.Timeline) return Timeline(lines, width, time, theme, errorRows);
        List<Row> heads = [.. lines.Select(line =>
        {
            Row head = RowKit.Of(line.Branch, theme.BorderStyle);
            if (_style.Numbered && line.Depth == 0) head.Put($"{line.Number.ToString().PadLeft(line.Of.ToString().Length)}/{line.Of} ", theme.MutedStyle);
            else if (_style.Numbered) head.Put(RowKit.Space(2 * line.Of.ToString().Length), default);
            Row title = line.Now.Title.Row(theme, TitleStyle(line.Now.State, theme));
            return head.Put(Sign(line.Now.State, time, theme)).Put(" ", default).Put(title);
        })];
        // An error stands below its title.
        List<int> indents = [.. lines.Select((line, i) => heads[i].Columns() - line.Now.Title.Row(theme, default).Columns())];
        List<string> times = [.. lines.Select(l => TimeOf(l.Now))];
        // Three columns are kept free at the start, so that the texts do not jump when the first step is done.
        int timeWidth = Math.Max(_live ? 5 : 0, times.Max(t => t.Length));
        int headWidth = Math.Min(RowKit.Widest(heads), _style.Leader is null ? Math.Max(width - timeWidth - 2, width / 2) : width);
        // The titles are more important than the times.
        bool showsTimes = _style.Leader is not null ? width >= 24
            : headWidth + 2 + timeWidth <= width && headWidth >= Math.Min(RowKit.Widest(heads), 12);

        var rows = new List<Row>();
        for (int i = 0; i < lines.Count; i++)
        {
            Row row = heads[i], text = TextOf(lines[i].Now, theme);
            if (_style.Leader is { } leader && showsTimes)
            {
                // Text and time go to the right side, the dots lead there.
                Row last = times[i].Length > 0 ? RowKit.Of("  " + times[i].PadLeft(timeWidth), theme.MutedStyle) : [];
                int least = Math.Min(row.Columns(), width / 2);
                Row right = text.Cut(Math.Max(0, width - least - 4 - last.Columns())).Put(last);
                if (text.Count == 0 && last.Count > 0) right = RowKit.Of(times[i], theme.MutedStyle);
                row = row.Cut(Math.Max(least, width - right.Columns() - 4));
                int dots = width - row.Columns() - right.Columns() - 2;
                if (right.Count > 0 && dots > 0) row.Put(" " + RowKit.Repeat(leader, dots) + " ", theme.BorderStyle).Put(right);
            }
            else if (_style.Leader is null)
            {
                row = row.Cut(showsTimes ? headWidth : width);
                if (showsTimes && (times[i].Length > 0 || text.Count > 0))
                    row = row.Pad(headWidth + (timeWidth > 0 ? 2 : 0)).Put(times[i].PadLeft(timeWidth), theme.MutedStyle);
                int left = width - row.Columns() - 2;
                if (text.Count > 0 && left >= 6) row.Put("  ", default).Put(text.Cut(left));
            }

            rows.Add(row);
            rows.AddRange(Under(lines[i], RowKit.Of(lines[i].Below, theme.BorderStyle).Pad(indents[i]), width, theme, errorRows));
        }

        return rows;
    }

    /// <summary>What stands below the title: the last lines of a step that runs, or why it failed and all of its lines.</summary>
    private List<Row> Under(Line line, Row indent, int width, UiTheme theme, int most)
    {
        if (line.Now.State is not (WorkState.Failed or WorkState.Running)) return [];
        if (width - indent.Columns() < 10) indent = [];
        int room = width - indent.Columns();
        List<Row> rows = [];
        if (line.Now.State == WorkState.Failed && line.Now.Text.Length > 0) rows = [.. RowKit.Wrap(RowKit.Clean(line.Now.Text).TrimEnd(), theme.ErrorStyle, room).Take(most)];
        if (!_live && line.Now.State == WorkState.Failed) rows.AddRange(line.Now.Log.All(room));
        else if (_live) rows.AddRange(line.Now.Log.Tail(Math.Min(OutputLog.Few, most - rows.Count), room, theme));
        return indent.Count == 0 ? rows : rows.ConvertAll(row => new Row(indent).Put(row));
    }

    private List<Row> Timeline(List<Line> lines, int width, TimeSpan time, UiTheme theme, int errorRows)
    {
        var rows = new List<Row>();
        for (int i = 0; i < lines.Count; i++)
        {
            Line line = lines[i];
            // The line has the color of the step above it, so one sees how far the work is.
            UiStyle way = line.Now.State.IsEnd() && line.Now.State is not (WorkState.Stopped or WorkState.Skipped)
                ? line.Now.State.Tone().Style(theme).Bold(false) : theme.BorderStyle;
            Row side = RowKit.Of(line.Below, default).Put(i == lines.Count - 1 ? " " : "│", way);
            side.Pad(side.Columns() + Math.Max(1, _signRoom)); // the details stand below the title
            rows.Add(RowKit.Of(line.Below, default).Put(Sign(line.Now.State, time, theme)).Put(" ", default)
                .Put(line.Now.Title.Row(theme, TitleStyle(line.Now.State, theme))));
            Row details = RowKit.Of(TimeOf(line.Now), theme.MutedStyle);
            Row text = TextOf(line.Now, theme);
            if (details.Count > 0 && text.Count > 0) details.Put("  ", default);
            details.Put(text);
            if (details.Count > 0) rows.Add(new Row(side).Put(details));
            rows.AddRange(Under(line, side, width, theme, errorRows));
            if (details.Count == 0 && i < lines.Count - 1 && errorRows > 2) rows.Add(side);
        }

        return rows;
    }

    /// <summary>All steps beside each other. Parts of a group are not shown, the text of the step that runs stands below.</summary>
    private List<Row> Chain(List<Line> lines, int width, TimeSpan time, UiTheme theme)
    {
        var rows = new List<Row>();
        var row = new Row();
        var below = new List<Row>();
        foreach (Line line in lines)
        {
            if (line.Now.State is WorkState.Running or WorkState.Warning && line.Now.Text.Length > 0)
                below.AddRange(RowKit.Wrap(RowKit.Clean(line.Now.Text).TrimEnd(), line.Now.State == WorkState.Running ? theme.MutedStyle : theme.WarningStyle, width));
            below.AddRange(Under(line, [], width, theme, int.MaxValue));
            if (line.Depth > 0) continue;
            Row step = Sign(line.Now.State, time, theme).Put(" ", default).Put(line.Now.Title.Row(theme, TitleStyle(line.Now.State, theme)));
            string took = TimeOf(line.Now);
            if (took.Length > 0) step.Put(" " + took, theme.MutedStyle);
            if (row.Count > 0 && row.Columns() + 3 + step.Columns() > width)
            {
                rows.Add(row);
                row = [];
            }

            if (row.Count > 0) row.Put(" ─ ", theme.BorderStyle);
            row.Put(step);
        }

        rows.Add(row);
        return [.. rows, .. below];
    }
}
