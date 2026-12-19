namespace Consolette;

/// <summary>
/// One task of a <see cref="Progress"/>. Every method can be called from any thread and never waits for the terminal.
/// A task with a known end is done when it reaches it; one without needs <see cref="Done"/>.
/// It is an <see cref="IProgress{T}"/> too, so other code can report to it without knowing this library.
/// </summary>
public sealed class ProgressTask : IDisposable, IProgress<double>
{
    private readonly Progress _progress;
    private readonly Lock _lock = new();
    private readonly List<ProgressTask> _parts = [];
    private readonly bool _alone; // made by UI.Progress("Copy", 100): the picture ends with this task
    private StyledLine _label;
    private string _note = string.Empty;
    private double _value, _from; // _from: what was done before this task began, for example by a run that was stopped
    private double _failed, _skipped; // parts of _value
    private bool _moved, _grows;
    private readonly List<ProgressTask> _guests = [];
    private readonly OutputLog _log = new();
    private double? _max;
    private WorkState _state = WorkState.Running;
    private bool _warned;
    private long _began, _changed; // time stamps: the start without the pauses, and the end or the start of a pause

    internal ProgressTask(Progress progress, StyledLine label, double? max, bool alone = false, ProgressTask? parent = null)
    {
        (_progress, _label, _alone, Parent) = (progress, label.InOneRow(), alone, parent);
        _max = max is { } end ? Math.Max(0, end) : null;
        _began = progress.Clock.GetTimestamp();
        CheckFull();
    }

    internal ProgressTask? Parent { get; }

    internal Progress Owner => _progress;

    /// <summary>What the lines for a pipe said about it already.</summary>
    internal ProgressLines.Told Told { get; } = new();

    internal Forecast Forecast { get; } = new();

    internal Glide Glide { get; } = new();

    internal OutputLog Lines => _log;

    /// <summary>It stands below <see cref="Parent"/> only while it runs, and does not count for its sum.</summary>
    internal bool IsGuest { get; private init; }

    private int _place; // the place of a guest between the others

    // ------------------------------------------------------------------ what it knows

    /// <summary>The name without colors.</summary>
    public string Name => _label.PlainText;

    /// <summary>What is done so far. With parts it is the sum of the parts.</summary>
    public double Progress => Now().Value;

    /// <summary>What there is to do. Null: nobody knows. With parts it is the sum of the parts.</summary>
    public double? Total => Now().Max;

    /// <summary>How the task is.</summary>
    public WorkState State => Now().State;

    /// <summary>The time it worked, without pauses.</summary>
    public TimeSpan Elapsed => Now().Elapsed;

    /// <summary>The text of <see cref="Note"/>, or why it failed or was skipped.</summary>
    public string NoteText => Now().Note;

    /// <summary>All values of one moment.</summary>
    internal readonly record struct Moment(double Value, double? Max, WorkState State, bool Warned, TimeSpan Elapsed, string Note, long Ended, double From = 0,
        double Failed = 0, double Skipped = 0)
    {
        public bool HasPieces => Failed > 0 || Skipped > 0;

        /// <summary>
        /// How the pieces went: "3 failed, 1 skipped". At the end the good ones come first, if no column shows them: "96 of 100, 3 failed".
        /// </summary>
        public string Tally(bool withGood, bool onlyWorst = false)
        {
            if (!HasPieces) return string.Empty;
            string text = withGood && State.IsEnd() ? $"{WorkText.Count(Value - Failed - Skipped)} of {WorkText.Count(Max ?? Value)}" : string.Empty;
            if (Failed > 0) text += (text.Length > 0 ? ", " : "") + WorkText.Count(Failed) + " failed";
            if (Skipped > 0 && !(onlyWorst && Failed > 0)) text += (text.Length > 0 ? ", " : "") + WorkText.Count(Skipped) + " skipped";
            return text;
        }

        /// <summary>More was done than there was to do, so one of the two numbers is wrong. Small differences come from decimals.</summary>
        public bool IsTooMuch => Value > Max * (1 + 1e-9);

        /// <summary>The finished part from 0 to 1, or null when nobody knows.</summary>
        public double? Part => Max switch
        {
            null => State is WorkState.Done or WorkState.Warning ? 1 : null,
            0 => 1,
            { } max => Math.Clamp(Value / max, 0, 1),
        };
    }

    internal Moment Now()
    {
        lock (_lock)
        {
            TimeProvider clock = _progress.Clock;
            if (_parts.Count > 0)
            {
                Moment sum = Sum(_parts.ConvertAll(p => p.Now()));
                bool own = _state.IsEnd() || _state == WorkState.Paused; // somebody said how it is
                if (own) sum = sum with { State = _state, Ended = _changed };
                bool stands = sum.State.IsEnd() || sum.State == WorkState.Paused;
                return sum with
                {
                    Warned = _warned || sum.Warned,
                    Note = _note,
                    Elapsed = stands ? clock.GetElapsedTime(_began, Math.Max(_began, sum.Ended)) : clock.GetElapsedTime(_began),
                };
            }

            TimeSpan elapsed = _state switch
            {
                WorkState.Waiting => TimeSpan.Zero,
                WorkState.Running => clock.GetElapsedTime(_began),
                _ => clock.GetElapsedTime(_began, _changed),
            };
            return new(_value, _max, _state, _warned, elapsed, _note, _changed, _from, _failed, _skipped);
        }
    }

    /// <summary>
    /// Several tasks as one: the sum of what they have to do. When that makes no sense, because one end is not known or
    /// because they count different things, every task counts the same.
    /// </summary>
    internal static Moment Sum(List<Moment> parts, bool different = false)
    {
        bool known = !different && parts.All(p => p.Max is not null);
        static double Part(Moment part) => part.State == WorkState.Skipped ? 1 : part.Part ?? 0;
        int ended = parts.Count(p => p.State.IsEnd());
        WorkState state = ended < parts.Count
            ? parts.Any(p => p.State == WorkState.Running) || ended > 0 ? WorkState.Running
                : parts.Any(p => p.State == WorkState.Paused) ? WorkState.Paused : WorkState.Waiting
            : parts.Any(p => p.State == WorkState.Failed) ? WorkState.Failed
            : parts.Any(p => p.State == WorkState.Stopped) ? WorkState.Stopped
            : parts.Any(p => p.State == WorkState.Warning) ? WorkState.Warning
            : parts.Count > 0 && parts.All(p => p.State == WorkState.Skipped) ? WorkState.Skipped : WorkState.Done;
        return new(
            known ? parts.Sum(p => p.State == WorkState.Skipped ? p.Max!.Value : p.Value) : parts.Sum(Part),
            known ? parts.Sum(p => p.Max!.Value) : parts.Count,
            state,
            parts.Any(p => p.Warned),
            TimeSpan.Zero,
            string.Empty,
            parts.Count == 0 ? 0 : parts.Max(p => p.Ended),
            known ? parts.Sum(p => p.From) : 0,
            known ? parts.Sum(p => p.Failed) : 0,
            known ? parts.Sum(p => p.Skipped) : 0);
    }

    internal StyledLine LabelLine => _label;

    internal bool HasParts
    {
        get
        {
            lock (_lock) return _parts.Count > 0;
        }
    }

    internal List<ProgressTask> Parts()
    {
        lock (_lock) return [.. _parts];
    }

    /// <summary>What runs inside of it now, for example a loop in a loop, and what failed there.</summary>
    internal List<ProgressTask> Guests()
    {
        lock (_lock) return _guests.Count == 0 ? [] : [.. _guests];
    }

    /// <summary>Adds a guest. Guests stand in the order of <paramref name="place"/>, also when they come in another one.</summary>
    internal ProgressTask Visit(StyledLine label, double? max, int place = int.MaxValue)
    {
        var guest = new ProgressTask(_progress, label, max, parent: this) { IsGuest = true, _place = place };
        lock (_lock) _guests.Insert(_guests.FindLastIndex(other => other._place <= place) + 1, guest);
        return guest;
    }

    // ------------------------------------------------------------------ what the work says

    /// <summary>Adds finished work.</summary>
    public ProgressTask Advance(double amount = 1)
    {
        // Without a closure: this is called for every file, every row or every block of a download.
        lock (_lock)
        {
            _moved = true;
            Move(_value + amount);
        }

        _progress.Changed(this);
        return this;
    }

    /// <summary>
    /// Adds work that did not go well: <c>task.Advance(1, Tone.Error)</c> has failed and <c>task.Advance(1, Tone.Muted)</c> was skipped.
    /// These pieces have their own color in the bar and are counted at the end: "97 of 100, 3 failed".
    /// </summary>
    public ProgressTask Advance(double amount, Tone how)
    {
        lock (_lock)
        {
            if (how == Tone.Error) _failed = Math.Max(0, _failed + amount);
            else if (how is Tone.Muted or Tone.Warning) _skipped = Math.Max(0, _skipped + amount);
            _moved = true;
            Move(_value + amount);
        }

        _progress.Changed(this);
        return this;
    }

    /// <summary>
    /// Adds a line of output. The last ones stand below the task in a quiet color while it runs. They go away when it is done; when it
    /// failed all of them are shown at the end.
    /// </summary>
    public ProgressTask Log(string text)
    {
        _log.Add(text);
        return this;
    }

    /// <summary>
    /// Sets what is done so far. Work that was stopped goes on with it: the first value of a new task was done before, so it does not
    /// count for the speed.
    /// </summary>
    public ProgressTask Value(double value)
    {
        lock (_lock)
        {
            if (!_moved && double.IsFinite(value) && _progress.Clock.GetElapsedTime(_began) < AtOnce) _from = Math.Max(0, value);
            _moved = true;
            Move(value);
        }

        _progress.Changed(this);
        return this;
    }

    void IProgress<double>.Report(double value) => Value(value);

    /// <summary>Sets what there is to do. Null: nobody knows, and the bar moves from side to side.</summary>
    public ProgressTask Max(double? total) => Change(() => NewMax(total));

    /// <summary>
    /// Raises what there is to do, for example when a folder has more files. Nothing gets lost with several threads. After that nobody
    /// knows if even more comes, so the task is done with <see cref="Done"/> or at the end of the work.
    /// </summary>
    public ProgressTask AddMax(double amount) => Change(() =>
    {
        _grows = true;
        NewMax((_max ?? 0) + amount);
    });

    /// <summary>Changes the name.</summary>
    public ProgressTask Label(StyledLine label) => Change(() => _label = label.InOneRow());

    /// <summary>Shows a short text beside the task, for example the file it works on. Of several lines the last one is shown.</summary>
    public ProgressTask Note(string text)
    {
        string line = WorkText.LastLine(text);
        return Change(() => _note = line);
    }

    /// <summary>Adds a part of this task. The task shows the sum of its parts.</summary>
    public ProgressTask Add(StyledLine label, double? max = null)
    {
        var part = new ProgressTask(_progress, label, max, parent: this);
        lock (_lock) _parts.Add(part);
        _progress.Changed(part);
        return part;
    }

    /// <summary>Says that it did not begin yet. It begins with <see cref="Start"/> or with the first <see cref="Advance"/>.</summary>
    public ProgressTask Later() => Change(() =>
    {
        if (_state == WorkState.Running) _state = WorkState.Waiting;
    });

    /// <summary>Begins a task that waits, or goes on after a pause.</summary>
    public ProgressTask Start() => Change(Go);

    /// <summary>Stops the time until <see cref="Start"/> or the next <see cref="Advance"/>.</summary>
    public ProgressTask Pause() => Change(() =>
    {
        if (_state != WorkState.Running) return;
        (_state, _changed) = (WorkState.Paused, _progress.Clock.GetTimestamp());
    });

    /// <summary>Says that something needs attention. The task goes on and is shown as a warning at the end.</summary>
    public ProgressTask Warn(string text) => Change(() =>
    {
        (_warned, _note) = (true, text ?? string.Empty);
        if (_state == WorkState.Done) _state = WorkState.Warning;
    });

    /// <summary>Ends it: everything is done.</summary>
    public ProgressTask Done(string? note = null) => End(WorkState.Done, note);

    /// <summary>Ends it: it went wrong. The reason stands beside the name.</summary>
    public ProgressTask Fail(string reason) => End(WorkState.Failed, reason);

    /// <summary>Ends it: it was not necessary.</summary>
    public ProgressTask Skip(string reason = "") => End(WorkState.Skipped, reason);

    /// <summary>Ends it, like <see cref="Done"/>.</summary>
    public void Complete() => Finish(null, completed: true);

    /// <summary>
    /// Ends it. Work that did not reach its end is shown as stopped. When the task was made alone, by
    /// <c>UI.Progress("Copy", 100)</c>, its last picture stays as one line.
    /// </summary>
    public void Dispose() => Finish(null, completed: false);

    private void Finish(Exception? error, bool completed)
    {
        if (completed && !State.IsEnd()) Done();
        else Close(error);
        if (_alone) _progress.Finish(null);
        if (IsGuest && State != WorkState.Failed) Parent!.Leave(this);
    }

    private void Leave(ProgressTask guest)
    {
        lock (_lock) _guests.Remove(guest);
    }

    /// <summary>The work is over, but nobody said how this task went.</summary>
    internal void Close(Exception? error, bool only = false)
    {
        foreach (ProgressTask part in Parts()) part.Close(error, only);
        lock (_lock) _guests.RemoveAll(guest => guest.State != WorkState.Failed);
        Change(() =>
        {
            if (_state.IsEnd()) return;
            if (_parts.Count > 0 && _state == WorkState.Running) return; // the parts say it
            bool finished = _state == WorkState.Running && error is null && (_max is null || (_grows && _value >= _max));
            if (only && error is not null and not OperationCanceledException && _state == WorkState.Running) EndNow(WorkState.Failed, FirstLine(error.Message));
            else EndNow(finished ? WorkState.Done : WorkState.Stopped, null);
        });
    }

    private static string FirstLine(string text) => text.Split('\n', 2)[0].TrimEnd('\r');

    // ------------------------------------------------------------------ inside the lock

    private static readonly TimeSpan AtOnce = TimeSpan.FromMilliseconds(500);

    private ProgressTask Change(Action change)
    {
        lock (_lock) change();
        _progress.Changed(this);
        return this;
    }

    private ProgressTask End(WorkState state, string? note) => Change(() => EndNow(state, note));

    private void EndNow(WorkState state, string? note)
    {
        if (!_state.IsEnd()) StopClock();
        if (state == WorkState.Done && _parts.Count == 0)
        {
            if (_max is { } max && _value < max) _value = max;
        }

        _state = state == WorkState.Done && (_warned || _failed > 0) ? WorkState.Warning : state;
        if (note is not null) _note = note;
    }

    private void StopClock()
    {
        if (_state == WorkState.Waiting) _began = _progress.Clock.GetTimestamp();
        if (_state != WorkState.Paused) _changed = _progress.Clock.GetTimestamp();
    }

    private void Go()
    {
        long now = _progress.Clock.GetTimestamp();
        if (_state == WorkState.Waiting) _began = now;
        if (_state == WorkState.Paused) _began += now - _changed; // the pause does not count
        if (_state is WorkState.Waiting or WorkState.Paused) _state = WorkState.Running;
    }

    private void Move(double value)
    {
        if (_state is WorkState.Failed or WorkState.Skipped or WorkState.Stopped || !double.IsFinite(value)) return;
        Go();
        _value = Math.Max(0, value); // more than there is to do is shown as it is, or nobody would see the mistake
        CheckFull();
    }

    private void NewMax(double? total)
    {
        _max = total is { } end ? Math.Max(0, end) : null;
        // It was full and now there is more to do: it goes on.
        if (_state is WorkState.Done or WorkState.Warning && (_max is null || _value < _max))
        {
            (_state, _changed) = (WorkState.Running, 0);
        }

        CheckFull();
    }

    private void CheckFull()
    {
        if (_state == WorkState.Running && !_grows && _parts.Count == 0 && _max is { } max && _value >= max) EndNow(WorkState.Done, null);
    }
}

/// <summary>
/// Speed and time that is left. Both are smooth: the speed forgets old values slowly, and the time that is left counts
/// down like a clock and only moves gently to a new estimate. Work often comes in pieces, such as one file per second,
/// so the speed is only measured when a piece is done.
/// </summary>
internal sealed class Forecast
{
    private const double Memory = 6; // seconds after which an old speed counts only a third

    private double _seen = double.NaN, _time, _value, _begin, _speed, _pause, _left = double.NaN;

    /// <summary>What gets done in a second. Null in the first half second, when nobody can know it.</summary>
    public double? Speed => Known ? _speed / Late : null;

    /// <summary>The seconds that are left, or null.</summary>
    public double? Left => Known && !double.IsNaN(_left) ? _left : null;

    private bool Known => !double.IsNaN(_seen) && _seen - _begin >= 0.5 && _speed > 0;

    /// <summary>1 while the work comes as usual. More when the next piece is much later than the ones before it.</summary>
    private double Late => Math.Max(1, (_seen - _time) / (_pause * 3 + 1));

    public void See(in ProgressTask.Moment now) => See(now.Elapsed.TotalSeconds, now.Value, now.Max, now.From);

    /// <summary>Tells it how far the work is after so many seconds. <paramref name="from"/> was done before the first one.</summary>
    public void See(double time, double value, double? max, double from = 0)
    {
        if (double.IsNaN(_seen) || time < _seen || value < _value)
        {
            (_seen, _time, _begin, _value, _speed, _pause, _left) = (time, time, time, value, 0, 0, double.NaN);
            // The first look usually comes when a part is already done.
            if (time <= 0 || value <= from) return;
            (_begin, _speed) = (0, (value - from) / time);
        }

        double passed = time - _seen, step = time - _time;
        _seen = time;
        if (!double.IsNaN(_left)) _left = Math.Max(0, _left - passed);
        if (value > _value && step >= 0.05)
        {
            double now = (value - _value) / step;
            // At the beginning this is the plain average, later the last seconds count most.
            double weight = Math.Max(1 - Math.Exp(-step / Memory), step / Math.Max(step, time - _begin));
            _speed += (now - _speed) * weight;
            _pause += (step - _pause) * weight;
            (_time, _value) = (time, value);
        }

        if (max is not { } end || _speed <= 0)
        {
            _left = double.NaN;
            return;
        }

        // The piece that is worked on now is a part done already, only nobody said it.
        double estimate = Math.Max(0, (end - value) / _speed * Late - Math.Min(time - _time, _pause));
        if (double.IsNaN(_left) || !Known) _left = estimate;
        else _left += (estimate - _left) * (1 - Math.Exp(-passed / 3));
    }
}
