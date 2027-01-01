namespace Consolette.Rendering;

/// <summary>
/// The clock of a terminal in memory. Its time passes when somebody says so, and nobody waits for it. Its timers ring when their time comes, so
/// <c>Task.Delay</c> works with it too.
/// </summary>
internal sealed class HandClock : TimeProvider
{
    private const int MostRings = 1000; // in one Pass, however long it is and however often a timer wants to ring

    private readonly List<Bell> _bells = [];
    private readonly List<Thread> _helpers = []; // each of them rings a timer at this moment, because the computer has waited for it
    private readonly DateTimeOffset _start = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly bool _helps;
    private readonly long? _runs; // since then the time of the computer passes too
    private long _passed;

    /// <summary>It only goes on by hand, and it always begins on the same morning.</summary>
    public HandClock()
    {
    }

    /// <summary>
    /// It begins with the time of the computer and <paramref name="runs"/> with it, or stands still. A program can wait for a timer while nobody moves the
    /// clock, so a timer also rings when the computer has waited for it.
    /// </summary>
    public HandClock(bool runs)
    {
        (_start, _helps) = (System.GetUtcNow(), true);
        if (runs) _runs = System.GetTimestamp();
    }

    /// <summary>A timer that the computer rings can wait itself, for something that the program holds. Nobody waits longer than this for its end.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(5);

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override TimeZoneInfo LocalTimeZone => _helps ? TimeZoneInfo.Local : TimeZoneInfo.Utc;

    public override long GetTimestamp() => Interlocked.Read(ref _passed) + (_runs is { } since ? System.GetElapsedTime(since).Ticks : 0);

    public override DateTimeOffset GetUtcNow() => GetTimestamp() is var passed && passed < (DateTimeOffset.MaxValue - _start).Ticks ? _start.AddTicks(passed) : DateTimeOffset.MaxValue;

    public void Move(long ticks) => Interlocked.Add(ref _passed, ticks);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var bell = new Bell(this, callback, state);
        bell.Change(dueTime, period);
        return bell;
    }

    /// <summary>Calls every timer whose time has come.</summary>
    public void Ring()
    {
        Bell[] due;
        lock (_bells) due = [.. _bells.Where(bell => bell.At <= GetTimestamp()).OrderBy(bell => bell.At)];
        foreach (Bell bell in due) bell.Ring();
    }

    /// <summary>
    /// Lets this time pass at once. Every timer rings at its own time, one after the other. All of them are done when this comes back, also one that the
    /// computer has rung at this moment on another thread.
    /// </summary>
    public void Pass(TimeSpan time)
    {
        long left = time.Ticks;
        for (int i = 0; left > 0; i++)
        {
            lock (_bells)
            {
                Join();
                long next = long.MaxValue;
                if (i < MostRings) foreach (Bell bell in _bells) next = Math.Min(next, bell.At);
                long step = next == long.MaxValue ? left : Math.Clamp(next - GetTimestamp(), 0, left);
                Move(step);
                left -= step;
            }

            Ring();
        }

        if (!_helps) return;
        lock (_bells)
        {
            Join();
            foreach (Bell bell in _bells) bell.Help();
        }
    }

    /// <summary>Waits for the other threads that ring a timer now. Only who has the lock can call it, and meanwhile the others get it.</summary>
    private void Join()
    {
        long end = Environment.TickCount64 + (long)Patience.TotalMilliseconds;
        while (_helpers.Exists(thread => thread != Thread.CurrentThread))
        {
            long rest = end - Environment.TickCount64;
            if (rest > 0) Monitor.Wait(_bells, (int)rest);
            else _helpers.RemoveAll(thread => thread != Thread.CurrentThread); // the next time nobody waits for them either
        }
    }

    /// <summary>The program has ended, and its timers with it.</summary>
    public void Stop()
    {
        lock (_bells)
        {
            while (_bells.Count > 0) _bells[^1].Dispose();
        }
    }

    private sealed class Bell(HandClock clock, TimerCallback callback, object? state) : ITimer
    {
        private readonly ExecutionContext? _context = ExecutionContext.Capture(); // as for every timer: what it does belongs to the one who has wound it
        private TimeSpan _period = Timeout.InfiniteTimeSpan;
        private ITimer? _help; // of the computer
        private long _helpsAt; // the milliseconds of the computer

        public long At { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            lock (clock._bells)
            {
                clock._bells.Remove(this);
                _period = period;
                if (dueTime < TimeSpan.Zero)
                {
                    _help?.Dispose();
                    _help = null;
                    return true;
                }

                At = clock.GetTimestamp() + dueTime.Ticks;
                clock._bells.Add(this);
                if (clock._helps) Help();
            }

            return true;
        }

        /// <summary>The computer waits for the time that is left now.</summary>
        public void Help()
        {
            // Whole milliseconds, rounded up: a timer of .NET knows no others. And it waits 49 days at the longest.
            double rest = Math.Clamp(Math.Ceiling((At - clock.GetTimestamp()) / (double)TimeSpan.TicksPerMillisecond), 0, 4e9);
            _helpsAt = Environment.TickCount64 + (long)rest;
            _help ??= System.CreateTimer(_ => RingNow(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _help.Change(TimeSpan.FromMilliseconds(rest), Timeout.InfiniteTimeSpan);
        }

        /// <summary>Its time has come on this clock.</summary>
        public void Ring()
        {
            lock (clock._bells)
            {
                if (At > clock.GetTimestamp() || !Winds()) return; // the computer was faster
            }

            Call();
        }

        /// <summary>The computer has waited for it.</summary>
        private void RingNow()
        {
            lock (clock._bells)
            {
                if (_helpsAt - Environment.TickCount64 is > 0 and var rest)
                {
                    // It has rung already and has another time now, or the computer is a moment too early.
                    _help?.Change(TimeSpan.FromMilliseconds(rest), Timeout.InfiniteTimeSpan);
                    return;
                }

                if (!Winds()) return;
                clock._helpers.Add(Thread.CurrentThread);
            }

            try
            {
                Call();
            }
            finally
            {
                lock (clock._bells)
                {
                    clock._helpers.Remove(Thread.CurrentThread);
                    Monitor.PulseAll(clock._bells);
                }
            }
        }

        /// <summary>Gets ready for the next time. False when it was stopped at this moment, or has rung.</summary>
        private bool Winds() => clock._bells.Contains(this) && Change(_period > TimeSpan.Zero ? _period : Timeout.InfiniteTimeSpan, _period);

        private void Call()
        {
            if (_context is null) callback(state);
            else ExecutionContext.Run(_context, _ => callback(state), null);
        }

        public void Dispose() => Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
