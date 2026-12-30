using System.Runtime.InteropServices;

namespace Consolette.Rendering;

/// <summary>
/// Ctrl+Z stops a program and shows the shell, and "fg" brings it back. Everybody who has changed the terminal says here how to give it back
/// and how to take it again. As soon as somebody listens to the signal, .NET does not stop the program any more, so this does it.
/// </summary>
internal sealed unsafe partial class ShellStop : IDisposable
{
    private const int Echo = 1000; // for so long "fg" is the end of our own stop and not of one from outside
    private const int Look = 50, Keeps = 0x20;

    private static readonly Lock Gate = new();
    private static readonly List<ShellStop> All = [];
    private static readonly List<PosixSignalRegistration> Signals = [];
    private static volatile bool _stops, _goesOn;
    private static long _backAt = -Echo;
    private static Timer? _looks;
    private static int _stopped; // a program that was stopped at the last look

    private readonly Action _leave, _back;

    public ShellStop(Action leave, Action back)
    {
        (_leave, _back) = (leave, back);
        if (OperatingSystem.IsWindows()) return;
        lock (Gate)
        {
            All.Add(this);
            if (All.Count > 1) return;
            Signals.Add(PosixSignalRegistration.Create(PosixSignal.SIGTSTP, static signal =>
            {
                signal.Cancel = true;
                Stop();
            }));
            Signals.Add(PosixSignalRegistration.Create(PosixSignal.SIGCONT, static _ => Continue()));
            if (OperatingSystem.IsMacOS()) _looks = new Timer(static _ => FreeSignals(), null, Look, Look);
        }
    }

    public void Dispose()
    {
        PosixSignalRegistration[] signals;
        lock (Gate)
        {
            if (!All.Remove(this) || All.Count > 0) return;
            signals = [.. Signals];
            Signals.Clear();
            _looks?.Dispose();
            _looks = null;
        }

        foreach (PosixSignalRegistration signal in signals) signal.Dispose();
    }

    /// <summary>Ctrl+Z came as a key, because the terminal does not make a signal of it. The whole line of the shell stops, as with the signal.</summary>
    public static void StopAll() => _ = kill(0, Number);

    private static int Number => OperatingSystem.IsLinux() ? 20 : 18;

    private static void Stop()
    {
        ShellStop[] all;
        lock (Gate) all = [.. All];
        _stops = true;
        try
        {
            for (int i = all.Length - 1; i >= 0; i--) all[i]._leave();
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
        ShellStop[] all;
        lock (Gate) all = [.. All];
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
