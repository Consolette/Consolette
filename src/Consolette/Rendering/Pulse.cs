namespace Consolette.Rendering;

/// <summary>
/// Knows whether somebody has stopped the whole program by force: with SIGSTOP, or the system did it because a program in the background wanted keys. Only
/// the end of such a stop is a signal, and zsh sends that one to programs too that never stopped. But nothing runs while a program is stopped, so a long time
/// without a sign of life tells it. On a very busy computer there is none for a long time either: then it is only possible.
/// </summary>
internal sealed class Pulse(TimeProvider clock)
{
    private const int Long = 500; // nobody types "fg" faster
    private const int Moment = 40;

    private long _due = After(clock, Long), _lateUntil = long.MinValue;

    /// <summary>
    /// A sign of life, before every picture. After a long time without one it waits a moment: another thread gets the signal for the end of the stop, and that has
    /// to be first, or the picture would be drawn over the text of the shell.
    /// </summary>
    /// <param name="next">So many milliseconds later comes the next one.</param>
    public void Beat(int next)
    {
        if (IsLate)
        {
            Volatile.Write(ref _lateUntil, After(clock, Long));
            Thread.Sleep(Moment);
        }

        Volatile.Write(ref _due, After(clock, next + Long));
    }

    /// <summary>True when there was no sign of life for a long time until now.</summary>
    public bool MayHaveStopped => IsLate || clock.GetTimestamp() < Volatile.Read(ref _lateUntil);

    private bool IsLate => clock.GetTimestamp() > Volatile.Read(ref _due);

    private static long After(TimeProvider clock, int milliseconds) => clock.GetTimestamp() + clock.TimestampFrequency * milliseconds / 1000;
}
