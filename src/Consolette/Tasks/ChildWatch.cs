using System.Runtime.InteropServices;

namespace Consolette;

/// <summary>
/// Work that waits for another program, and Ctrl+C. The key goes to both programs. The other one ends at once and the work is over, while the
/// handlers of this program wait for their turn. The work would look like a success, and the next step would begin. So the handlers come first
/// here. Work that has not started another program never waits.
/// </summary>
internal readonly partial struct ChildWatch
{
    /// <summary>
    /// When .NET says that the other program is over, it has already begun the thread that calls the handlers. So that one mostly comes before a thread
    /// that begins now. In 120 tries on a very busy computer one turn was always enough. All of them take less than a millisecond.
    /// </summary>
    private const int Turns = 3;

    /// <summary>Milliseconds. A loop looks at the other programs only so often.</summary>
    private const int Rest = 50;

    private readonly StopSignal? _before;
    private readonly long _ended, _began;

    private ChildWatch(StopSignal? before, long ended, long began) => (_before, _ended, _began) = (before, ended, began);

    /// <summary>Some work begins.</summary>
    public static ChildWatch Begin() => new(StopSignal.Last, Ended(), Environment.TickCount64);

    /// <summary>
    /// One item of a loop is done and the next one comes. There can be millions of them, and a look at the other programs takes longer than a quick
    /// item. So it comes after some time, or as soon as there was a signal.
    /// </summary>
    public ChildWatch Next()
    {
        if (Environment.TickCount64 - _began < Rest && StopSignal.Last == _before) return this;
        End();
        return Begin();
    }

    /// <summary>The work is over, and nobody has said yet how it went.</summary>
    public void End()
    {
        if (Ended() == _ended) return;
        for (int i = 0; i < Turns && StopSignal.Last == _before; i++) GiveTurn();
        // A handler can work too, for example clean up. That began after the signal and does not wait for itself.
        if (StopSignal.Last is { } signal && signal != _before) signal.Wait();
    }

    /// <summary>Comes back when a new thread has had its turn.</summary>
    private static void GiveTurn()
    {
        var thread = new Thread(static () => { }, maxStackSize: 256 * 1024) { IsBackground = true, Name = "Consolette turn" };
        thread.UnsafeStart();
        thread.Join();
    }

    /// <summary>
    /// A number that is another one after every program that this one has started and that has ended: the sum of all that they have used. Windows does
    /// not tell it.
    /// </summary>
    private static long Ended()
    {
        if (!StopSignal.IsHeard || OperatingSystem.IsWindows() || OperatingSystem.IsBrowser()) return 0;
        Span<long> used = stackalloc long[32]; // more than any system writes there
        _ = getrusage(-1, ref used[0]);
        long sum = 0;
        foreach (long part in used) sum += part;
        return sum;
    }

    [LibraryImport("libc")]
    private static partial int getrusage(int who, ref long usage);
}
