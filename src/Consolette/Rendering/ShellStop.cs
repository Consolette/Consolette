using System.Runtime.InteropServices;

namespace Consolette.Rendering;

/// <summary>
/// Ctrl+Z stops a program and shows the shell, and "fg" brings it back. Everybody who has changed the terminal says here how to give it back
/// and how to take it again. As soon as somebody listens to the signal, .NET does not stop the program any more, so this does it.
/// </summary>
internal sealed unsafe partial class ShellStop : IDisposable
{
    private const int Echo = 1000; // for so long "fg" is the end of our own stop and not of one from outside
    private const int Look = 50, Looks = 4, Keeps = 0x20;

    private static readonly Lock Gate = new();
    private static readonly List<ShellStop> All = [];
    private static PosixSignalRegistration? _stop, _goOn;
    private static volatile bool _stops, _goesOn;
    private static long _backAt = -Echo;
    private static int _loans; // how often the terminal is given to another program now, one inside the other
    private static int _stopped; // a program that was stopped at the last look
    private static bool _isWatched;
    private static volatile bool _isDeaf, _asks;
    private static volatile int _turn; // the system stops the program meanwhile, so a signal that has waited since an older one comes too late

    private readonly Action _leave, _back;
    private readonly bool _isReady, _isGuest;
    private readonly int _loan;

    /// <param name="leave">Gives the terminal back.</param>
    /// <param name="back">Takes it again.</param>
    /// <param name="isReady">True for somebody who leaves the terminal as the shell needs it while <see cref="IsDeaf"/>. Then the system can stop the program.</param>
    /// <param name="isGuest">True for somebody who only wants to know it when others listen. Without them the system stops the program.</param>
    public ShellStop(Action leave, Action back, bool isReady = false, bool isGuest = false)
    {
        (_leave, _back, _isReady, _isGuest) = (leave, back, isReady, isGuest);
        lock (Gate)
        {
            _loan = _loans;
            All.Add(this);
            Listen();
        }
    }

    public void Dispose()
    {
        lock (Gate)
        {
            if (All.Remove(this)) Listen();
        }
    }

    /// <summary>
    /// Another program has the terminal until <see cref="TakeBack"/>. Who has changed it before has given it back already, so nobody listens any
    /// more, and the system stops both programs. Only who comes after this is asked.
    /// </summary>
    public static void Lend() => Count(1);

    public static void TakeBack() => Count(-1);

    private static void Count(int more)
    {
        lock (Gate)
        {
            _loans += more;
            Listen();
        }
    }

    /// <summary>
    /// True while no signal can come. .NET hands them on in the pool of threads, and a program can have given so much work to it that Ctrl+Z waits for
    /// seconds, or until the end. So the system gets this key back and stops the program at once.
    /// </summary>
    public static bool IsDeaf => _isDeaf;

    /// <summary>True when this one has changed the terminal after it was given to another program for the last time.</summary>
    private bool Matters => _loan >= _loans;

    private static void Listen()
    {
        if (OperatingSystem.IsWindows()) return;
        bool listens = All.Exists(static one => one.Matters && !one._isGuest), stops = All.Exists(static one => one.Matters && !one._isGuest && !(_isDeaf && one._isReady));
        if (stops)
        {
            int turn = _turn;
            _stop ??= PosixSignalRegistration.Create(PosixSignal.SIGTSTP, signal =>
            {
                signal.Cancel = true;
                if (turn == _turn) Stop();
            });
        }
        else
        {
            if (_isDeaf) _turn++;
            _stop?.Dispose();
            _stop = null;
        }

        if (listens)
        {
            _goOn ??= PosixSignalRegistration.Create(PosixSignal.SIGCONT, static _ => Continue());
            if (_isWatched) return;
            _isWatched = true;
            new Thread(Watch, maxStackSize: 256 * 1024) { IsBackground = true, Name = "Consolette signals" }.UnsafeStart();
        }
        else
        {
            _goOn?.Dispose();
            _goOn = null;
        }
    }

    /// <summary>Looks again and again whether signals can come, as long as somebody listens. This is a thread of its own, because a timer waits for the pool too.</summary>
    private static void Watch()
    {
        int late = 0, quick = 0;
        while (true)
        {
            Thread.Sleep(Look);
            if (OperatingSystem.IsMacOS()) FreeSignals();
            (late, quick) = _asks ? (late + 1, 0) : (0, quick + 1);
            lock (Gate)
            {
                if (_goOn is null)
                {
                    _isDeaf = _isWatched = false;
                    return;
                }

                if ((_isDeaf ? quick : late) == Looks)
                {
                    _isDeaf = !_isDeaf;
                    Listen();
                }
            }

            if (_asks || !(_isDeaf || IsPoolFull())) continue;
            _asks = true;
            ThreadPool.UnsafeQueueUserWorkItem(static _ => _asks = false, null);
        }
    }

    /// <summary>True when something new has to wait there. Most programs never use the pool, and for them it is not even started.</summary>
    private static bool IsPoolFull()
    {
        if (ThreadPool.PendingWorkItemCount > 0) return true;
        ThreadPool.GetMinThreads(out int fewest, out _);
        ThreadPool.GetMaxThreads(out int most, out _);
        ThreadPool.GetAvailableThreads(out int free, out _);
        return most - free >= fewest;
    }

    /// <summary>Ctrl+Z came as a key, because the terminal does not make a signal of it. The whole line of the shell stops, as with the signal.</summary>
    public static void StopAll() => _ = kill(0, Number);

    private static int Number => OperatingSystem.IsLinux() ? 20 : 18;

    private static void Stop()
    {
        List<ShellStop> all;
        lock (Gate) all = All.FindAll(static one => one.Matters);
        _stops = true;
        try
        {
            for (int i = all.Count - 1; i >= 0; i--) all[i]._leave();
            _goesOn = false;
            StopNow();
            LetDotNetGoFirst();
            foreach (ShellStop one in all) one._back();
        }
        finally
        {
            Volatile.Write(ref _backAt, Environment.TickCount64);
            _stops = false;
        }
    }

    /// <summary>
    /// Stops the program with the action that the signal normally has, and comes back after "fg". Without a shell that could bring the program
    /// back the system does not stop it, and it goes on at once.
    /// </summary>
    private static void StopNow()
    {
        const int Room = 256; // larger than struct sigaction on every system. All zeros is the normal action
        byte* normal = stackalloc byte[Room], before = stackalloc byte[Room];
        new Span<byte>(normal, Room).Clear();
        if (sigaction(Number, normal, before) != 0) return;
        _ = raise(Number);
        _ = sigaction(Number, before, null);
    }

    /// <summary>
    /// .NET gets the signal too. It sets up the terminal again and writes a code to it, right after <see cref="Continue"/> was called. In the
    /// middle of a picture this would cut a color in two, and the rest of it would stand in the window as text.
    /// </summary>
    private static void LetDotNetGoFirst()
    {
        for (int i = 0; i < 300 && !_goesOn; i++) Thread.Sleep(1);
        Thread.Sleep(10);
    }

    /// <summary>Somebody else has stopped the program with SIGSTOP and lets it go on.</summary>
    private static void Continue()
    {
        _goesOn = true;
        if (_stops || Environment.TickCount64 - Volatile.Read(ref _backAt) < Echo) return;
        List<ShellStop> all;
        lock (Gate) all = All.FindAll(static one => one.Matters);
        foreach (ShellStop one in all) one._back();
    }

    /// <summary>
    /// Ctrl+Z stops the programs too that this one has started, and then .NET does not hand on any signal on macOS: it looks for programs that
    /// have ended, and the system names the ones that are only stopped, again and again. It does so until somebody asks for just these. That is
    /// done here, but only for one that was stopped at the last look too, so everybody else who wants to know it was faster.
    /// </summary>
    private static void FreeSignals()
    {
        byte* about = stackalloc byte[256]; // larger than siginfo_t
        int stopped = NextStopped(about, Keeps);
        if (stopped != 0 && stopped == Interlocked.Exchange(ref _stopped, stopped))
        {
            while (NextStopped(about, 0) != 0)
            {
            }
        }

        Volatile.Write(ref _stopped, stopped);
    }

    /// <summary>A program that this one has started and that is stopped now, or 0. The names are the ones of macOS.</summary>
    private static int NextStopped(byte* about, int keeps)
    {
        const int all = 0, noHang = 1, stopped = 8, process = 12; // the place of si_pid
        new Span<byte>(about, 256).Clear();
        return waitid(all, 0, about, stopped | noHang | keeps) == 0 ? *(int*)(about + process) : 0;
    }

    [LibraryImport("libc")]
    private static partial int waitid(int kind, uint id, byte* about, int options);

    [LibraryImport("libc")]
    private static partial int sigaction(int signal, byte* action, byte* before);

    [LibraryImport("libc")]
    private static partial int raise(int signal);

    [LibraryImport("libc")]
    private static partial int kill(int process, int signal);
}
