namespace Consolette;

/// <summary>
/// A progress for a pipe, a file or a build server: one line when a task begins, one when it ends, and between them one
/// for every tenth, but at most one in a second. The tasks begin in the order in which they were added.
/// </summary>
internal sealed class ProgressLines(Progress progress, UiOutput output)
{
    /// <summary>What was already said about a task.</summary>
    internal sealed class Told
    {
        public bool Known { get; set; }

        public Thread? Thread { get; set; } // the one that added it

        public bool Begin { get; set; }

        public bool Waits { get; set; }

        public WorkState? End { get; set; }

        public int Tenth { get; set; }

        public long At { get; set; }
    }

    private readonly Lock _gate = new();
    private readonly List<ProgressTask> _new = [];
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
            if (!task.Told.Known)
            {
                Wait(task, columns);
                return;
            }

            List<ProgressTask> said = _new.Count == 0 ? _new : SayNew(Ready(task), columns);
            for (ProgressTask? one = task; one is not null; one = one.Parent)
            {
                if (!said.Contains(one)) Look(one, columns);
            }
        }
    }

    /// <summary>
    /// A new task can still say that it begins later or is not necessary, so its line waits for a moment. On a busy computer a thread needs longer
    /// for its next word: while it works, the line waits up to half a second.
    /// </summary>
    private void Wait(ProgressTask task, ProgressColumns columns)
    {
        (task.Told.Known, task.Told.Thread) = (true, Thread.CurrentThread);
        _new.Add(task);
        TimeSpan moment = TimeSpan.FromMilliseconds(100);
        int moments = 5;
        ITimer? timer = null;
        timer = progress.Clock.CreateTimer(_ =>
        {
            try
            {
                lock (_gate)
                {
                    List<ProgressTask> due = _new.GetRange(0, _new.IndexOf(task) + 1); // those behind it still have their moment
                    if (--moments > 0 && due.Exists(one => Works(one.Told.Thread))) return;
                    SayNew(due, columns);
                }
            }
            catch (Exception)
            {
                // Nobody can catch an error of this thread, and it would end the program. The next line has the same one.
            }

            timer?.Dispose();
        }, null, moment, moment);
    }

    /// <summary>False for a thread that waits or has ended: it has said everything about its new tasks.</summary>
    private static bool Works(Thread? thread) =>
        thread is not null && thread != Thread.CurrentThread && (thread.ThreadState & (ThreadState.WaitSleepJoin | ThreadState.Stopped)) == 0;

    /// <summary>
    /// The new tasks that have their line before the news of this one: what the same thread has added, because it is done with that.
    /// One of another thread can still say that it begins later. An end comes after everything that began before it.
    /// </summary>
    private List<ProgressTask> Ready(ProgressTask task)
    {
        bool ends = task.Now().State.IsEnd();
        return _new.FindAll(one => ends || one == task || one.Told.Thread == Thread.CurrentThread);
    }

    /// <summary>One that is new may have ended already, but all of them began before.</summary>
    private List<ProgressTask> SayNew(List<ProgressTask> tasks, ProgressColumns columns)
    {
        _new.RemoveAll(tasks.Contains);
        foreach (ProgressTask task in tasks) Begin(task, task.Now().State);
        foreach (ProgressTask task in tasks)
        {
            if (task.Now().State.IsEnd()) Look(task, columns);
        }

        return tasks;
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
