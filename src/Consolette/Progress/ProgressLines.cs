namespace Consolette;

/// <summary>
/// A progress for a pipe, a file or a build server: one line when a task begins, one when it ends, and between them one
/// for every tenth, but at most one in a second. The tasks begin in the order in which they were added. The first line of
/// a new one waits for a moment, because it can still say that it begins later or is not necessary.
/// </summary>
internal sealed class ProgressLines(Progress progress, UiOutput output)
{
    /// <summary>What was already said about a task.</summary>
    internal sealed class Told
    {
        /// <summary>The number of the task, in the order in which they were added. 0 before it was seen here.</summary>
        public long Number { get; set; }

        /// <summary>Its first line can still come, or it turns out that there is none.</summary>
        public bool IsNew { get; set; }

        /// <summary>The one that added it.</summary>
        public Thread? Thread { get; set; }

        public bool Begin { get; set; }

        public bool Waits { get; set; }

        public WorkState? End { get; set; }

        public int Tenth { get; set; }

        /// <summary>The time of the last line. Before the first one it is the time when the task was added.</summary>
        public long At { get; set; }
    }

    private static readonly TimeSpan FirstMoment = TimeSpan.FromMilliseconds(100), LongestMoment = TimeSpan.FromMilliseconds(500);
    private static readonly AsyncLocal<long> LastKnown = new(); // the last number that this part of the program knows, also after an await
    private static long _count;

    private readonly Lock _gate = new();
    private readonly List<ProgressTask> _new = []; // in the order in which they were added
    private bool _begun; // the title stands before the first line

    public void See(ProgressTask task, ProgressColumns columns)
    {
        // What runs inside of a task has no lines of its own, only an error is worth one.
        for (ProgressTask? one = task; one is not null; one = one.Parent)
        {
            if (one.IsGuest && one.State != WorkState.Failed) return;
        }

        lock (_gate)
        {
            if (task.Told.Number == 0 && !task.IsGuest)
            {
                Meet(task, columns);
                return;
            }

            ProgressTask[] said = [];
            if (_new.Count > 0)
            {
                ProgressTask.Moment now = task.Now();
                if (now.State == WorkState.Waiting) task.Told.Waits = true;
                said = SayNew(IsTurn(now, task.Told) ? Math.Max(Over(), Before(task)) : Over(), columns);
            }

            for (ProgressTask? one = task; one is not null; one = one.Parent)
            {
                if (!one.Told.IsNew && !said.Contains(one)) Look(one, columns);
            }
        }
    }

    /// <summary>The work is over, so nobody can say any more that a new task begins later.</summary>
    public void SayAll(ProgressColumns columns)
    {
        lock (_gate) SayNew(_new.Count, columns);
    }

    /// <summary>
    /// Every new task has a moment of its own. When it is over, those that were added before have had theirs too. On a busy computer a thread needs
    /// longer for its next word: while it works, the moment goes on, up to half a second.
    /// </summary>
    private void Meet(ProgressTask task, ProgressColumns columns)
    {
        LastKnown.Value = Interlocked.Increment(ref _count);
        (task.Told.Number, task.Told.IsNew, task.Told.At, task.Told.Thread) = (LastKnown.Value, true, progress.Clock.GetTimestamp(), Thread.CurrentThread);
        _new.Add(task);
        int moments = (int)(LongestMoment / FirstMoment);
        ITimer? timer = null;
        timer = progress.Clock.CreateTimer(_ =>
        {
            try
            {
                lock (_gate)
                {
                    int all = _new.IndexOf(task) + 1;
                    if (--moments > 0 && _new.GetRange(0, all).Exists(one => Works(one.Told.Thread))) return;
                    SayNew(Math.Max(Over(), all), columns);
                }
            }
            catch (Exception)
            {
                // Nobody can catch an error of this thread, and it would end the program. The next line has the same one.
            }

            timer?.Dispose();
        }, null, FirstMoment, FirstMoment);
    }

    /// <summary>False for a thread that waits or has ended: it has said everything about its new tasks.</summary>
    private static bool Works(Thread? thread) =>
        thread is not null && thread != Thread.CurrentThread && (thread.ThreadState & (ThreadState.WaitSleepJoin | ThreadState.Stopped)) == 0;

    /// <summary>
    /// True when work begins or ends now: what began before comes first. A text, another end or more of the same work says nothing about
    /// the new tasks.
    /// </summary>
    private static bool IsTurn(in ProgressTask.Moment now, Told told) => now.State switch
    {
        WorkState.Waiting or WorkState.Skipped => false,
        WorkState.Running or WorkState.Paused => !told.Begin && (told.Waits || now.Value > 0),
        _ => told.End != now.State,
    };

    /// <summary>
    /// How many of the new tasks come before the work of this one: all that this part of the program has added or knows from its start,
    /// because it goes on now. What another thread has just added can still say that it begins later, so it keeps its moment.
    /// </summary>
    private int Before(ProgressTask task)
    {
        long known = LastKnown.Value;
        return _new.FindLastIndex(one => one == task || one.Told.Number <= known) + 1;
    }

    /// <summary>How many of the new tasks have had their moment. On a busy computer their timers can be late.</summary>
    private int Over()
    {
        int next = _new.FindIndex(task => progress.Clock.GetElapsedTime(task.Told.At) is var time && (time < FirstMoment || (time < LongestMoment && Works(task.Told.Thread))));
        return next < 0 ? _new.Count : next;
    }

    /// <summary>The first lines of so many new tasks. One may have ended already, but all of them began before.</summary>
    private ProgressTask[] SayNew(int count, ProgressColumns columns)
    {
        if (count == 0) return [];
        ProgressTask[] tasks = [.. _new.GetRange(0, count)];
        _new.RemoveRange(0, count);
        foreach (ProgressTask task in tasks) (task.Told.IsNew, task.Told.Thread) = (false, null);
        foreach (ProgressTask task in tasks)
        {
            WorkState state = task.Now().State;
            if (state == WorkState.Skipped) Look(task, columns); // it never begins, so this is its only line
            else Begin(task, state);
        }

        foreach (ProgressTask task in tasks) LookAtEnd(task, columns);
        return tasks;
    }

    /// <summary>The line for the end, if there is one: first for the parts, then for the whole.</summary>
    private void LookAtEnd(ProgressTask task, ProgressColumns columns)
    {
        foreach (ProgressTask part in task.Parts()) LookAtEnd(part, columns);
        if (task.Now().State.IsEnd()) Look(task, columns);
    }

    /// <summary>Says that a task begins, once. One that was not necessary or never had its turn did not begin.</summary>
    private void Begin(ProgressTask task, WorkState state)
    {
        Told told = task.Told;
        if (state == WorkState.Waiting) told.Waits = true;
        if (told.Begin || task.IsGuest || state is WorkState.Waiting or WorkState.Skipped || state == WorkState.Stopped && told.Waits) return;
        if (task.Parent is { } parent) Begin(parent, parent.Now().State);
        (told.Begin, told.At) = (true, progress.Clock.GetTimestamp());
        Write(UI.Line().Styled(WorkState.Running.Sign(), Tone.Accent).Text(" " + task.Name));
    }

    private void Look(ProgressTask task, ProgressColumns columns)
    {
        ProgressTask.Moment now = task.Now();
        Told told = task.Told;
        bool known = told.Begin;
        Begin(task, now.State);
        if (now.State == WorkState.Waiting) return;
        if (now.State.IsEnd())
        {
            if (told.End == now.State) return;
            (told.Begin, told.End) = (true, now.State);
            WriteEnd(task, now, columns);
            return;
        }

        told.End = null;
        if (!known || now.Part is not { } part) return;
        task.Forecast.See(now);
        int tenth = (int)(part * 10 + 1e-9);
        if (tenth <= told.Tenth || progress.Clock.GetElapsedTime(told.At) < TimeSpan.FromSeconds(1)) return;
        (told.Tenth, told.At) = (tenth, progress.Clock.GetTimestamp());
        StyledLine line = UI.Line().Styled(WorkState.Running.Sign(), Tone.Accent).Text($" {task.Name}: {Math.Floor(part * 100 + 1e-9):0}%");
        if (!task.HasParts && columns.AmountText(now) is { } amount) line.Text(", " + amount);
        if (task.Forecast.Left is { } left) line.Muted(", " + Said($"{WorkText.Left(left)} left"));
        Write(line);
    }

    private void WriteEnd(ProgressTask task, ProgressTask.Moment now, ProgressColumns columns)
    {
        StyledLine line = UI.Line().Styled(progress.SignOf(now.State), now.State.Tone()).Text(" " + task.Name);
        string? amount = now.State is WorkState.Done or WorkState.Warning && !task.HasParts ? columns.AmountText(now) : null;
        if (now.State == WorkState.Stopped)
        {
            line.Muted(now.Part is { } part ? ": " + Said($"stopped at {Math.Floor(part * 100):0}%") : ": " + Said("stopped"));
        }
        else
        {
            string note = now.State == WorkState.Skipped ? Said("skipped") + (now.Note.Length > 0 ? ", " + now.Note : "")
                : now.State == WorkState.Failed && now.Note.Length == 0 ? Said("failed") : now.Note;
            line.Styled(string.Join(", ", new[] { note, amount, now.Tally(withGood: amount is null) }.Where(t => !string.IsNullOrEmpty(t))) is { Length: > 0 } text ? ": " + text : "",
                now.State is WorkState.Failed or WorkState.Warning ? now.State.Tone() : Tone.Default);
        }

        if (now.State is not WorkState.Skipped) line.Muted(" " + Said($"in {WorkText.Took(now.Elapsed)}"));
        Write(line);
        if (now.State == WorkState.Failed && !task.Lines.IsEmpty) output.Print(task.Lines.Whole(indent: 2), wide: true);
    }

    private void Write(StyledLine line)
    {
        if (!_begun && progress.TitleLine is { } title) output.Print(title, wide: true);
        _begun = true;
        output.Print(line, wide: true);
    }
}
