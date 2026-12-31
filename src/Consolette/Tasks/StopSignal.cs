using System.Runtime.InteropServices;

namespace Consolette;

/// <summary>
/// Ctrl+C, "kill" or a closed window. .NET calls all handlers of the program one after the other, mostly on a thread of their own. When none of
/// them says that the program goes on, it ends a moment after the last one.
/// </summary>
internal sealed class StopSignal
{
    /// <summary>A handler can wait for the work that waits for it here, so this is not for ever.</summary>
    private static readonly TimeSpan MostWait = TimeSpan.FromSeconds(2);

    private static volatile StopSignal? _last;
    private static int _listeners;

    private readonly PosixSignalContext _context; // the same one for all handlers
    private readonly Thread? _handlers; // null: a thread of the pool, which does not end with them

    private StopSignal(PosixSignalContext context) => (_context, _handlers) = (context, Thread.CurrentThread.IsThreadPoolThread ? null : Thread.CurrentThread);

    /// <summary>The last one that came while something moved on the terminal.</summary>
    public static StopSignal? Last => _last;

    /// <summary>True while something moves on the terminal, so that a signal is noticed.</summary>
    public static bool IsHeard => Volatile.Read(ref _listeners) > 0;

    /// <summary>True until it is sure that the program goes on.</summary>
    public bool IsOpen => _handlers is { IsAlive: true } || !_context.Cancel;

    /// <summary>Something begins to move, and its handler calls <see cref="Came"/>.</summary>
    public static void Listen() => Interlocked.Increment(ref _listeners);

    /// <summary>Nothing moves any more.</summary>
    public static void Forget() => Interlocked.Decrement(ref _listeners);

    /// <summary>The first handler has its turn. The ones of the program mostly come after it.</summary>
    public static void Came(PosixSignalContext context)
    {
        if (_last?._context != context) _last = new StopSignal(context);
    }

    /// <summary>Waits for the last handler. This comes back when the program goes on.</summary>
    public void Wait()
    {
        if (_handlers != Thread.CurrentThread) SpinWait.SpinUntil(() => !IsOpen, MostWait);
    }
}
