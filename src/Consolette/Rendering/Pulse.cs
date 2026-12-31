namespace Consolette.Rendering;

/// <summary>
/// Knows whether somebody has stopped the whole program by force: with SIGSTOP, or the system did it because a program in the background wanted keys. Only
/// the end of such a stop is a signal, and zsh sends that one to programs too that never stopped. But nothing runs while a program is stopped, so a long time
/// without a sign of life tells it. On a very busy computer there is none for a long time either: then it is only possible.
/// </summary>
/// <param name="clock">The time of the computer.</param>
/// <param name="work">How long the processors have worked for this program until now.</param>
/// <param name="isDeaf">True when no signal can come, see <see cref="ShellStop.IsDeaf"/>.</param>
internal sealed class Pulse(TimeProvider clock, Func<TimeSpan> work, Func<bool> isDeaf)
{
    private const int Long = 500; // nobody types "fg" faster
    private const int Moment = 40, Step = 10, Measure = 50;

    // The program can be stopped at every place, also in the middle of such a sign. So one sign has one time for everything that it does: after two looks at the
    // clock nobody could tell any more that there was a stop between them.
    private long _last = clock.GetTimestamp(), _due = clock.GetTimestamp() + clock.TimestampFrequency * Long / 1000;
    private long _heard = long.MinValue, _lateUntil = long.MinValue;
    private int _thread;

    // How much the program works at other times. When it has worked much less for a long time, it was stopped.
    private long _from = clock.GetTimestamp();
    private TimeSpan _worked = work();
    private double _share;

    /// <summary>For the terminal of the program. Null on Windows, where nobody stops a program, and for every other place.</summary>
    public static Pulse? OfProgram(bool isConsole = true) => Test is { } own ? own()
        : !isConsole || OperatingSystem.IsWindows() ? null : new(TimeProvider.System, static () => Environment.CpuUsage.TotalTime, static () => ShellStop.IsDeaf);

    /// <summary>A test makes its own, with a clock that it moves.</summary>
    public static Func<Pulse>? Test { get; set; }

    /// <summary>So long it waits for the signal, in milliseconds. It goes through several threads, and on a busy computer each of them comes late.</summary>
    public int Patience { get; init; } = 1000;

    /// <summary>
    /// A sign of life, right before something is drawn. After a long time without one it waits: another thread gets the signal for the end of the stop, and that has
    /// to be first, or the picture would be drawn over the text of the shell.
    /// </summary>
    /// <param name="next">So many milliseconds later comes the next one.</param>
    /// <param name="hurries">Says that there is no time to wait, for example because a key is there.</param>
    /// <returns>True when the program was stopped and nobody else says it.</returns>
    public bool Beat(int next, Func<bool>? hurries = null)
    {
        long now = clock.GetTimestamp();
        bool stopped = false;
        _thread = Environment.CurrentManagedThreadId;
        if (now > _due)
        {
            bool rested = HasRested(now);
            Volatile.Write(ref _lateUntil, long.MaxValue);
            Thread.Sleep(Math.Min(Moment, Patience));
            for (int i = Moment; i < Patience && !WasHeard && !isDeaf() && hurries?.Invoke() != true; i += Step) Thread.Sleep(Step);
            now = clock.GetTimestamp();
            bool heard = WasHeard;
            stopped = rested && !heard && isDeaf();
            Volatile.Write(ref _due, After(now, Long));
            Volatile.Write(ref _lateUntil, heard || stopped ? long.MinValue : After(now, Long));
        }

        Live(now, next);
        return stopped;
    }

    /// <summary>A sign of life after something that may take long without a stop, such as the work of the program.</summary>
    public void GoOn(int next)
    {
        long now = clock.GetTimestamp();
        if (now > _due) Volatile.Write(ref _lateUntil, After(now, Long));
        Live(now, next);
    }

    private void Live(long now, int next)
    {
        Volatile.Write(ref _due, After(now, next + Long));
        _last = now;
        double passed = clock.GetElapsedTime(_from, now).TotalMilliseconds;
        if (passed < Measure) return;
        TimeSpan worked = work();
        _share = (worked - _worked).TotalMilliseconds / passed;
        (_from, _worked) = (now, worked);
    }

    /// <summary>
    /// The signal was there, and everybody knows what to do. Nobody has to wait for it any more. When the thread of <see cref="Beat"/> says it, that was no signal: it
    /// has found the stop by itself, and the next one can come at once.
    /// </summary>
    public void Heard()
    {
        if (Environment.CurrentManagedThreadId != _thread) Volatile.Write(ref _heard, clock.GetTimestamp());
    }

    /// <summary>True when there was no sign of life for a long time until now.</summary>
    public bool MayHaveStopped
    {
        get
        {
            long now = clock.GetTimestamp();
            return now > Volatile.Read(ref _due) || now < Volatile.Read(ref _lateUntil);
        }
    }

    private bool WasHeard => Volatile.Read(ref _heard) > _last;

    private bool HasRested(long now)
    {
        double passed = clock.GetElapsedTime(_from, now).TotalMilliseconds;
        return (work() - _worked).TotalMilliseconds < passed * (_share / 2 + 0.2); // what it has done before and after the stop is in it too
    }

    private long After(long now, int milliseconds) => now + clock.TimestampFrequency * milliseconds / 1000;
}
