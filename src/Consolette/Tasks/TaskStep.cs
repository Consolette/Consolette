namespace Consolette;

/// <summary>
/// One step of a <see cref="TaskList"/>. The work of the step gets it and can say what happens:
/// <c>.Add("Build", step => { step.Text("12 projects"); … })</c>. Every method can be called from any thread.
/// </summary>
public sealed class TaskStep
{
    private readonly TaskList _list;
    private readonly StyledLine _title;
    private readonly Func<TaskStep, Task>? _work;
    private readonly Lock _lock = new();
    private WorkState _state = WorkState.Waiting;
    private string _text = string.Empty;
    private bool _warned;
    private long _began, _ended;
    private readonly TimeSpan? _time; // given by hand, for a still picture
    private readonly bool _still;

    internal TaskStep(TaskList list, StyledLine title, Func<TaskStep, Task>? work, TaskList? parts = null) =>
        (_list, _title, _work, Parts) = (list, title, work, parts);

    /// <summary>A step that does not run, only shown.</summary>
    internal TaskStep(TaskList list, StyledLine title, WorkState state, double seconds, string text, TaskList? parts = null)
        : this(list, title, null, parts) =>
        (_still, _state, _time, _text) = (true, state, seconds > 0 ? TimeSpan.FromSeconds(seconds) : null, text ?? string.Empty);

    /// <summary>The title without colors.</summary>
    public string Title => _title.PlainText;

    /// <summary>How the step is.</summary>
    public WorkState State
    {
        get
        {
            lock (_lock) return _state;
        }
    }

    /// <summary>The error that ended the step, or null.</summary>
    public Exception? Error { get; private set; }

    /// <summary>Is cancelled when the user or the program stops the whole list. Hand it to everything that can wait.</summary>
    public CancellationToken Token { get; private set; }

    internal TaskList? Parts { get; }

    internal int Tries { get; set; } = 1;

    /// <summary>Why the step is not necessary, or null.</summary>
    internal string? NotNeeded { get; set; }

    /// <summary>The titles of the groups around it and its own.</summary>
    internal string Path { get; set; } = string.Empty;

    internal readonly record struct Moment(StyledLine Title, WorkState State, TimeSpan? Elapsed, string Text, long Ended);

    internal Moment Now()
    {
        lock (_lock)
        {
            TimeSpan? elapsed = _still ? _time : _state switch
            {
                WorkState.Waiting => null,
                WorkState.Running => _list.Clock.GetElapsedTime(_began),
                _ => _list.Clock.GetElapsedTime(_began, _ended),
            };
            return new(_title, _state, elapsed, _text, _ended);
        }
    }

    // ------------------------------------------------------------------ what the work says

    /// <summary>Shows a text beside the title: the last line of the output, or what the step does now.</summary>
    public TaskStep Text(string text)
    {
        // Of several lines the last one that says something is shown. Codes of another program would break the picture.
        string line = (text ?? string.Empty).Split('\n').Select(l => RowKit.Clean(l).Trim()).LastOrDefault(l => l.Length > 0) ?? string.Empty;
        lock (_lock)
        {
            if (_state == WorkState.Running && !_warned) _text = line;
        }

        return this;
    }

    /// <summary>Says that something needs attention. The step goes on and is shown as a warning at the end.</summary>
    public TaskStep Warn(string text)
    {
        lock (_lock) (_warned, _text) = (true, text ?? string.Empty);
        return this;
    }

    /// <summary>Says that the step is not necessary. The next step begins when the work returns.</summary>
    public TaskStep Skip(string reason = "") => End(WorkState.Skipped, reason);

    /// <summary>Says that the step went wrong, without an exception.</summary>
    public TaskStep Fail(string reason) => End(WorkState.Failed, reason);

    private TaskStep End(WorkState state, string? text)
    {
        lock (_lock)
        {
            if (_state == WorkState.Waiting) _began = _list.Clock.GetTimestamp();
            _state = state;
            _ended = _list.Clock.GetTimestamp();
            if (text is not null) _text = text;
        }

        return this;
    }

    // ------------------------------------------------------------------ running

    /// <summary>The list ended before this step had its turn.</summary>
    internal void Miss()
    {
        End(WorkState.Stopped, string.Empty);
        foreach (TaskStep part in Parts?.Steps ?? []) part.Miss();
    }

    /// <summary>Does the work and returns true when the next step can follow.</summary>
    internal async Task<bool> Run(TaskLines? lines, CancellationToken token)
    {
        Token = token;
        if (NotNeeded is not null)
        {
            End(WorkState.Skipped, NotNeeded);
            foreach (TaskStep part in Parts?.Steps ?? []) part.Miss();
            lines?.End(this);
            return true;
        }

        token.ThrowIfCancellationRequested();
        lock (_lock) _began = _list.Clock.GetTimestamp();
        for (int attempt = 1; ; attempt++)
        {
            lock (_lock) (_state, _warned) = (WorkState.Running, false);
            Error = null; // the one of the try before it does not count any more
            if (attempt == 1) lines?.Begin(this);
            try
            {
                bool good = true;
                if (Parts is not null) good = await Parts.RunSteps(lines, token).ConfigureAwait(false);
                // On a thread of the pool, so that steps that run at the same time never wait for each other.
                else if (_work is not null) await Task.Run(() => _work(this), CancellationToken.None).ConfigureAwait(false);
                if (!good) End(WorkState.Failed, string.Empty);
                else if (State == WorkState.Running) End(_warned ? WorkState.Warning : WorkState.Done, null);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                End(WorkState.Stopped, "stopped");
                lines?.End(this);
                throw;
            }
            catch (Exception error)
            {
                Error = error;
                End(WorkState.Failed, error.Message);
            }

            if (State != WorkState.Failed || attempt >= Tries)
            {
                lines?.End(this);
                return State != WorkState.Failed;
            }

            Parts?.Reset();
            string reason = Now().Text.Split('\n', 2)[0];
            lock (_lock) (_state, _text) = (WorkState.Running, $"try {attempt + 1} of {Tries}" + (reason.Length > 0 ? ": " + reason : ""));
        }
    }

    internal void Reset()
    {
        lock (_lock) (_state, _text, _warned) = (WorkState.Waiting, string.Empty, false);
        Error = null;
        Parts?.Reset();
    }
}

/// <summary>A list of steps for a pipe, a file or a build server: one line at the start and one at the end of every step.</summary>
internal sealed class TaskLines(UiOutput output)
{
    public void Begin(TaskStep step) => output.Print(UI.Line().Styled(WorkState.Running.Sign(), Tone.Accent).Text(" " + step.Path), wide: true);

    public void Missed(TaskStep step) => output.Print(UI.Line().Muted($"{WorkState.Stopped.Sign()} {step.Path}: did not run"), wide: true);

    public void End(TaskStep step)
    {
        TaskStep.Moment now = step.Now();
        StyledLine line = UI.Line().Styled(now.State.Sign(), now.State.Tone()).Text(" " + step.Path);
        string text = now.State == WorkState.Skipped ? now.Text.Length > 0 ? "skipped, " + now.Text : "skipped"
            : now.State is WorkState.Failed or WorkState.Warning or WorkState.Stopped ? now.Text : string.Empty;
        if (text.Length > 0) line.Styled(": " + text, now.State is WorkState.Failed or WorkState.Warning ? now.State.Tone() : Tone.Muted);
        if (now.State != WorkState.Skipped) line.Muted(" in " + WorkText.Took(now.Elapsed ?? default));
        output.Print(line, wide: true);
    }
}
