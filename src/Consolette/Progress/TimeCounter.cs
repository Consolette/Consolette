namespace Consolette;

/// <summary>
/// Shows time: how long something takes, or how much is left. It counts from the moment in which it is made, and in a live picture
/// and in a full screen it moves by itself. <see cref="UI.Time(StyledLine, Action)"/> does it for some work in one line.
/// <code>
/// var time = new TimeCounter("Build");
/// Build();
/// time.Stop().Print();                                              // ✓ Build  3.2 s
/// new TimeCounter("Break").Down(TimeSpan.FromMinutes(5)).Print();   // ▸ Break  5:00 left
/// </code>
/// </summary>
#pragma warning disable CA1001 // The clock rings once, and after that or after Stop() it is given back.
public sealed partial class TimeCounter : UiBlock<TimeCounter>
#pragma warning restore CA1001
{
    /// <summary>More than two thousand years. So no sum can be larger than a <see cref="TimeSpan"/>.</summary>
    private static TimeSpan Most => TimeSpan.FromDays(1_000_000);

    private readonly record struct Round(StyledLine Name, TimeSpan Time);

    private readonly TimeProvider _clock;
    private readonly Lock _lock = new();
    private readonly List<Round> _laps = [];
    private StyledLine _label;
    private WorkState _state = WorkState.Running;
    private TimeSpan _before; // the time until the last Start
    private long _since;
    private TimeSpan? _total;
    private Action? _onEnd;
    private bool _told; // the end of the countdown was said
    private ITimer? _ring;
    private UiScreen? _screen;

    /// <summary>Counts from now on, with a text beside the time.</summary>
    /// <param name="label">What takes the time.</param>
    /// <param name="clock">Another clock, for tests. Without it the one of <see cref="UI.Output"/> counts.</param>
    public TimeCounter(StyledLine? label = null, TimeProvider? clock = null)
    {
        _label = label ?? string.Empty;
        _clock = clock ?? UI.Output.Clock;
        _since = _clock.GetTimestamp();
    }

    // ------------------------------------------------------------------ what it counts

    /// <summary>Counts down from this time to zero: <c>.Down(TimeSpan.FromMinutes(5))</c>.</summary>
    public TimeCounter Down(TimeSpan time) => Change(() => (_total, _told) = (Within(time), false));

    /// <summary>
    /// Calls this once when a countdown is at zero, also when nobody shows it. It runs on another thread, as with every timer:
    /// <c>.OnEnd(() => UI.Toast("The tea is ready"))</c>.
    /// </summary>
    public TimeCounter OnEnd(Action call)
    {
        ArgumentNullException.ThrowIfNull(call);
        return Change(() => _onEnd = call);
    }

    /// <summary>Says how much time has passed already, for a time that you know from somewhere else: <c>.At(took).Stop()</c>.</summary>
    public TimeCounter At(TimeSpan passed) => Change(() => (_before, _since, _told) = (Within(passed), _clock.GetTimestamp(), false));

    // ------------------------------------------------------------------ while it runs

    /// <summary>Goes on after <see cref="Pause"/> or <see cref="Stop"/>.</summary>
    public TimeCounter Start() => Go(WorkState.Running);

    /// <summary>Stands still until <see cref="Start"/>.</summary>
    public TimeCounter Pause() => Go(WorkState.Paused);

    /// <summary>The work is done, and the time stays as it is.</summary>
    public TimeCounter Stop() => Go(WorkState.Done);

    /// <summary>Begins again at the start, without the laps.</summary>
    public TimeCounter Restart() => Change(() =>
    {
        _laps.Clear();
        (_before, _since, _state, _told) = (TimeSpan.Zero, _clock.GetTimestamp(), WorkState.Running, false);
    });

    /// <summary>
    /// Says that a part of the work is done. The time since the last one stands below: <c>time.Lap("Restore")</c>. Without a name it
    /// gets a number.
    /// </summary>
    public TimeCounter Lap(StyledLine? name = null) => Change(() =>
    {
        TimeSpan time = Passed;
        foreach (Round lap in _laps) time -= lap.Time;
        _laps.Add(new Round((name ?? $"{_laps.Count + 1}.").InOneRow(), time < TimeSpan.Zero ? TimeSpan.Zero : time));
    });

    private TimeCounter Go(WorkState state) => Change(() =>
    {
        if (_state == state) return;
        (_before, _since, _state) = (Passed, _clock.GetTimestamp(), state);
    });

    /// <summary>Everything that changes it goes through here, because the picture is drawn by another thread.</summary>
    private TimeCounter Change(Action change)
    {
        lock (_lock)
        {
            change();
            Wind();
        }

        _screen?.Wake();
        return this;
    }

    // ------------------------------------------------------------------ what a program can ask

    /// <summary>The time that has passed, without the pauses. A countdown stops at its end.</summary>
    public TimeSpan Elapsed
    {
        get
        {
            lock (_lock) return Passed;
        }
    }

    /// <summary>The time that is left of a countdown. Null when it counts up.</summary>
    public TimeSpan? Left
    {
        get
        {
            lock (_lock) return _total - Passed;
        }
    }

    /// <summary>True when a countdown is at zero.</summary>
    public bool IsOver => Left == TimeSpan.Zero;

    /// <summary>If it runs, stands still for a while or is done. A countdown at zero is done.</summary>
    public WorkState State
    {
        get
        {
            lock (_lock) return _total == Passed ? WorkState.Done : _state;
        }
    }

    /// <summary>The times that <see cref="Lap"/> has taken, each one since the one before.</summary>
    public IReadOnlyList<(string Name, TimeSpan Time)> Laps
    {
        get
        {
            lock (_lock) return _laps.ConvertAll(lap => (lap.Name.PlainText, lap.Time));
        }
    }

    private TimeSpan Passed
    {
        get
        {
            TimeSpan passed = Within(_state == WorkState.Running ? _before + _clock.GetElapsedTime(_since) : _before);
            return _total is { } total && passed > total ? total : passed;
        }
    }

    private static TimeSpan Within(TimeSpan time) => time < TimeSpan.Zero ? TimeSpan.Zero : time > Most ? Most : time;

    // ------------------------------------------------------------------ the end of a countdown

    /// <summary>Winds the clock that rings at the end. It exists only when somebody wants to know the end.</summary>
    private void Wind()
    {
        if (_onEnd is null) return;
        if (_total is not { } total || _told || _state != WorkState.Running)
        {
            _ring?.Dispose();
            _ring = null;
            return;
        }

        // A clock of .NET rings after 49 days at the latest, and it knows only whole milliseconds.
        double wait = Math.Min(Math.Ceiling((total - Passed).TotalMilliseconds), TimeSpan.FromDays(40).TotalMilliseconds);
        _ring ??= _clock.CreateTimer(_ => Ring(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _ring.Change(TimeSpan.FromMilliseconds(wait), Timeout.InfiniteTimeSpan);
    }

    private void Ring()
    {
        Action? call = null;
        lock (_lock)
        {
            if (_total == Passed && _state == WorkState.Running && !_told) (call, _told) = (_onEnd, true);
            Wind(); // it came too early, or it is not needed any more
        }

        call?.Invoke();
    }

    // ------------------------------------------------------------------ how it looks

    /// <summary>Changes the text beside the time.</summary>
    public TimeCounter Label(StyledLine label) => Change(() => _label = label ?? string.Empty);

    /// <summary>Applies a look from <see cref="TimeCounterStyles"/>.</summary>
    public TimeCounter Style(TimeCounterStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        return Change(() => _style = style);
    }

    /// <summary>Shows tenths of a second. Without this only the first ten seconds of a text have them.</summary>
    public TimeCounter Tenths(bool show = true) => Change(() => _tenths = show);

    /// <summary>The color while it runs. Without it a countdown becomes yellow shortly before its end.</summary>
    public TimeCounter Tone(Tone tone) => Change(() => _tone = tone);
}
