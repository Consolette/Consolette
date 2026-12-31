using System.Diagnostics;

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
    private readonly OutputLog _log = new();
    private string _text = string.Empty;
    private bool _warned, _isOwnText; // the text comes from the list and not from the work
    private long? _nextTry;
    private long _began, _ended;
    private readonly TimeSpan? _time; // given by hand, for a still picture
    private readonly bool _still;

    internal TaskStep(TaskList list, StyledLine title, Func<TaskStep, Task>? work, TaskList? parts = null) =>
        (_list, _title, _work, Parts) = (list, title.InOneRow(), work, parts);

    /// <summary>A step that does not run, only shown.</summary>
    internal TaskStep(TaskList list, StyledLine title, WorkState state, double seconds, StyledLine? text, TaskList? parts = null)
        : this(list, title, null, parts) =>
        (_still, _state, _time, _text) = (true, state, seconds > 0 ? TimeSpan.FromSeconds(seconds) : null, text.Plain());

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

    /// <summary>The time between two tries.</summary>
    internal TimeSpan Wait { get; set; }

    /// <summary>Takes back what the step did, when a later step fails.</summary>
    internal Func<Task>? Undo { get; set; }

    /// <summary>Why the step is not necessary, or null.</summary>
    internal string? NotNeeded { get; set; }

    /// <summary>The titles of the groups around it and its own.</summary>
    internal string Path { get; set; } = string.Empty;

    internal readonly record struct Moment(StyledLine Title, WorkState State, TimeSpan? Elapsed, string Text, long Ended, OutputLog Log);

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
            string text = _text;
            if (_state == WorkState.Running && Token.IsCancellationRequested) text = Said("stopping");
            else if (_nextTry is { } next) text = Said($"next try in {Math.Ceiling(Math.Max(0, _list.Clock.GetElapsedTime(_list.Clock.GetTimestamp(), next).TotalSeconds)):0} s: {text}");
            return new(_title, _state, elapsed, text, _ended, _log);
        }
    }

    // ------------------------------------------------------------------ what the work says

    /// <summary>Shows a text beside the title: the last line of the output, or what the step does now.</summary>
    public TaskStep Text(StyledLine text)
    {
        string line = WorkText.LastLine(text.Plain());
        lock (_lock)
        {
            if (_state == WorkState.Running && !_warned) (_text, _isOwnText) = (line, false);
        }

        return Changed();
    }

    /// <summary>
    /// Adds a line of output. The last ones stand below the title while the step runs. They go away when it is done; when it fails
    /// all of them are shown.
    /// </summary>
    public TaskStep Log(StyledLine text)
    {
        _log.Add(text);
        return Changed();
    }

    /// <summary>
    /// Runs another program and shows its last lines: <c>.Add("Build", step => step.Run("dotnet", "build"))</c>. When it does not end
    /// with code 0, the step fails and all of its output is shown.
    /// </summary>
    public ProgramRun Run(string program, params string[] arguments) => Run(new ProcessStartInfo(program, arguments));

    /// <summary>Runs another program with a folder or variables of its own.</summary>
    public ProgramRun Run(ProcessStartInfo program)
    {
        ArgumentNullException.ThrowIfNull(program);
        ProgramRun run = ProgramRun.Do(program, line => Log(line), Token).GetAwaiter().GetResult();
        return run.Ok ? run : throw new InvalidOperationException(run.Problem);
    }

    /// <summary>Says that something needs attention. The step goes on and is shown as a warning at the end.</summary>
    public TaskStep Warn(StyledLine text)
    {
        lock (_lock) (_warned, _text, _isOwnText) = (true, text.Plain(), false);
        return Changed();
    }

    /// <summary>Says that the step is not necessary. The next step begins when the work returns.</summary>
    public TaskStep Skip(StyledLine? reason = null) => End(WorkState.Skipped, reason?.PlainText);

    /// <summary>Says that the step went wrong, without an exception.</summary>
    public TaskStep Fail(StyledLine reason) => End(WorkState.Failed, reason.Plain());

    private TaskStep End(WorkState state, string? text)
    {
        lock (_lock)
        {
            if (_state == WorkState.Waiting) _began = _list.Clock.GetTimestamp();
            _state = state;
            _ended = _list.Clock.GetTimestamp();
            // What the work said last often is the real reason, and the error only says "exit code 1".
            if (state == WorkState.Failed && _log.IsEmpty && !_isOwnText && _text != text) _log.Add(_text);
            if (text is not null) (_text, _isOwnText) = (text, false);
        }

        return Changed();
    }

    /// <summary>What every change returns: the step, and the windows that show its list draw it again.</summary>
    private TaskStep Changed()
    {
        _list.Changed();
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
    internal async Task<bool> Work(TaskLines? lines, CancellationToken token)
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
            Changed();
            Error = null; // the one of the try before it does not count any more
            string? failure = null; // null: the work itself has said how it ended
            if (attempt == 1) lines?.Begin(this);
            try
            {
                token.ThrowIfCancellationRequested(); // while it waited for this try
                bool good = true;
                if (Parts is not null) good = await Parts.RunSteps(lines, token).ConfigureAwait(false);
                // On a thread of the pool, so that steps that run at the same time never wait for each other.
                else if (_work is not null) await OnPool(() => _work(this)).ConfigureAwait(false);
                if (!good) failure = string.Empty;
                else if (State == WorkState.Running) End(_warned ? WorkState.Warning : WorkState.Done, attempt > 1 ? AfterTries(attempt) : null);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                End(WorkState.Stopped, Said("stopped"));
                lines?.End(this);
                throw;
            }
            catch (Exception error)
            {
                (Error, failure) = (error, error.Message);
            }

            bool hasFailed = failure is not null || State == WorkState.Failed;
            if (!hasFailed || attempt >= Tries || token.IsCancellationRequested)
            {
                if (failure is not null) End(WorkState.Failed, failure);
                lines?.End(this);
                return !hasFailed;
            }

            Parts?.Reset();
            string reason;
            Task? rest = null;
            // In one go, because a picture can be drawn at any moment: the step has not failed for good. The time of its wait does not begin before a
            // picture can show it, and no picture shows it before its time has begun.
            lock (_lock)
            {
                if (failure is not null) End(WorkState.Failed, failure);
                reason = _text.Split('\n', 2)[0].TrimEnd('\r');
                if (Wait <= TimeSpan.Zero)
                {
                    TryAgain(attempt + 1, reason);
                }
                else
                {
                    (_state, _text, _isOwnText) = (WorkState.Running, reason.Length > 0 ? reason : Said("failed"), true);
                    _nextTry = _list.Clock.GetTimestamp() + (long)(Wait.TotalSeconds * _list.Clock.TimestampFrequency);
                    rest = Task.Delay(Wait, _list.Clock, token);
                }
            }

            lines?.Failed(this, Try(attempt, reason.Length > 0 ? reason : Said("failed")));
            if (rest is null) continue;
            await rest.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); // when the list is stopped, the next try sees it at once
            lock (_lock) TryAgain(attempt + 1, reason);
        }
    }

    private void TryAgain(int number, string reason)
    {
        _log.Clear();
        (_state, _text, _isOwnText, _nextTry) = (WorkState.Running, Try(number, reason), true, null);
        Changed();
    }

    private string Try(int number, string reason) => Said($"try {number} of {Tries}") + (reason.Length > 0 ? ": " + reason : "");

    /// <summary>A browser has one thread only, there the work runs on it.</summary>
    private static async Task OnPool(Func<Task> work)
    {
        ChildWatch others = ChildWatch.Begin();
        try
        {
            await (OperatingSystem.IsBrowser() ? work() : Task.Run(work, CancellationToken.None)).ConfigureAwait(false);
        }
        finally
        {
            others.End();
        }
    }

    /// <summary>The error of an old try does not count any more, but it is good to know that there was one.</summary>
    private string AfterTries(int tries)
    {
        string number = (tries % 100 is >= 11 and <= 13 ? 0 : tries % 10) switch
        {
            1 => Said($"{tries}st try"),
            2 => Said($"{tries}nd try"),
            3 => Said($"{tries}rd try"),
            _ => Said($"{tries}th try"),
        };
        lock (_lock) return _isOwnText || _text.Length == 0 ? number : $"{_text}, {number}";
    }

    /// <summary>Takes back a finished step, its parts from the last one to the first one.</summary>
    internal async Task TakeBack(TaskLines? lines)
    {
        if (Parts is not null)
        {
            await Parts.TakeBack(lines).ConfigureAwait(false);
            return;
        }

        if (Undo is null || State is not (WorkState.Done or WorkState.Warning)) return;
        Token = CancellationToken.None; // what is taken back does not stop
        _log.Clear(); // what the step has done is not true any more
        lock (_lock) (_state, _text, _isOwnText, _began) = (WorkState.Running, Said("taking back"), true, _list.Clock.GetTimestamp());
        Changed();
        try
        {
            await OnPool(Undo).ConfigureAwait(false);
            End(WorkState.Stopped, Said("taken back"));
        }
        catch (Exception error)
        {
            End(WorkState.Failed, Said($"could not be taken back: {error.Message}"));
        }

        lines?.End(this);
    }

    internal void Reset()
    {
        lock (_lock) (_state, _text, _warned, _isOwnText) = (WorkState.Waiting, string.Empty, false, false);
        _log.Clear();
        Error = null;
        Changed();
        Parts?.Reset();
    }
}

/// <summary>A list of steps for a pipe, a file or a build server: one line at the start and one at the end of every step.</summary>
internal sealed class TaskLines
{
    private readonly UiOutput _output;
    private readonly EndSigns? _signs;

    public TaskLines(UiOutput output, StyledLine? title, EndSigns? signs)
    {
        (_output, _signs) = (output, signs);
        if (title is not null) output.Print(title, wide: true);
    }

    public void Begin(TaskStep step) => _output.Print(UI.Line().Styled(WorkState.Running.Sign(), Tone.Accent).Text(" " + step.Path), wide: true);

    public void Missed(TaskStep step) => _output.Print(UI.Line().Muted($"{WorkState.Stopped.Sign()} {step.Path}: {Said("did not run")}"), wide: true);

    /// <summary>A try that failed, before the next one.</summary>
    public void Failed(TaskStep step, string reason) =>
        _output.Print(UI.Line().Styled(WorkState.Warning.Sign(_signs), Tone.Warning).Text(" " + step.Path).Styled(": " + reason, Tone.Warning), wide: true);

    public void End(TaskStep step)
    {
        TaskStep.Moment now = step.Now();
        StyledLine line = UI.Line().Styled(now.State.Sign(_signs), now.State.Tone()).Text(" " + step.Path);
        string text = now.State == WorkState.Skipped ? now.Text.Length > 0 ? $"{Said("skipped")}, {now.Text}" : Said("skipped") : now.Text;
        if (text.Length > 0) line.Styled(": " + text, now.State is WorkState.Failed or WorkState.Warning ? now.State.Tone() : now.State == WorkState.Done ? Tone.Default : Tone.Muted);
        if (now.State != WorkState.Skipped) line.Muted(" " + Said($"in {WorkText.Took(now.Elapsed ?? default)}"));
        _output.Print(line, wide: true);
        if (now.State == WorkState.Failed && !now.Log.IsEmpty) _output.Print(now.Log.Whole(indent: 2), wide: true);
    }
}
