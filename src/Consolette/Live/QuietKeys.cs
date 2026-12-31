using System.Runtime.InteropServices;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Keys that the user presses while something moves must not appear in the picture. They wait for the next question.
/// </summary>
internal static unsafe partial class QuietKeys
{
    /// <summary>Held while somebody changes how the terminal treats keys.</summary>
    public static Lock Gate { get; } = new();

    private static bool _isOurs; // the echo is off because of us, and nobody else gives it back
    private static volatile bool _looked;

    /// <summary>
    /// Switches off the echo of the terminal. .NET does it as soon as it looks for a key, keeps Ctrl+C and Ctrl+Z working, gives the
    /// settings back at the end and to every other program that is started. Windows shows a key only when somebody reads a line.
    /// </summary>
    public static void Begin()
    {
        if (OperatingSystem.IsWindows() || !TerminalDetection.IsInputInteractive() || !IsInFront()) return;
        LastMoment.KeepTerminal();
        // Another thread waits for a key or a line right now. Then the echo is off already, and a look would wait too.
        if (SomebodyReads()) return;
        // It has to be over before a program is started that reads from the terminal: a look that comes late takes the Enter key away from it.
        // So it does not queue behind the work of the thread pool, and a busy computer gets much time. Without a reader it takes no time.
        var look = new Thread(Look, maxStackSize: 256 * 1024) { IsBackground = true };
        look.Start();
        look.Join(TimeSpan.FromSeconds(10));
    }

    /// <summary>
    /// After a stop. When it has begun already, <see cref="Keep"/> does all that is needed: another program can wait for a line now, and a look would take
    /// its Enter key away.
    /// </summary>
    public static void GoOn()
    {
        if (!_looked) Begin();
    }

    /// <summary>True while a thread of the program waits for a key or a line of .NET, which locks this object for so long.</summary>
    public static bool SomebodyReads()
    {
        TextReader keyboard = Console.In;
        if (!Monitor.TryEnter(keyboard)) return true;
        Monitor.Exit(keyboard);
        return false;
    }

    /// <summary>
    /// Switches off the echo where .NET does not do it: when the input is a pipe, and for a program that was started and could read from the
    /// terminal. That one still gets its lines, and who asks for a password changes the echo by itself. Is called again and again, because a
    /// program can start or end at every moment.
    /// </summary>
    /// <returns>True when the echo was on. What the user has typed before this can stand in the picture.</returns>
    public static bool Keep()
    {
        if (TerminalDetection.IsInputInteractive() && !_looked) return false; // .NET would take a terminal without echo for the normal one
        lock (Gate)
        {
            bool wasOn = Echo(false);
            _isOurs |= wasOn;
            return wasOn;
        }
    }

    /// <summary>Gives back what <see cref="Keep"/> has changed.</summary>
    public static void End()
    {
        lock (Gate)
        {
            if (!_isOurs) return;
            _isOurs = false;
            Echo(true);
        }
    }

    /// <summary>Takes a key that waits. False without a keyboard, and for a program in the background.</summary>
    public static bool TryRead(out ConsoleKeyInfo key)
    {
        key = default;
        try
        {
            if (!TerminalDetection.IsInputInteractive()) return false;
            // Who waits for a line gets it whole. A look would wait too, and with it everybody who wants the keys.
            if (!OperatingSystem.IsWindows() && (!IsInFront() || SomebodyReads())) return false;
            if (!Console.KeyAvailable) return false;
            key = Console.ReadKey(intercept: true);
            return true;
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            return false; // the terminal is gone
        }
    }

    private static void Look()
    {
        try
        {
            _ = Console.KeyAvailable;
            _looked = true;
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            // The terminal is gone.
        }
    }

    /// <summary>
    /// Changes the echo of the terminal that shows the picture. True when it was the other way before. A terminal that gives single keys
    /// belongs to somebody else, for example to a question or an editor.
    /// </summary>
    private static bool Echo(bool on)
    {
        bool mac = OperatingSystem.IsMacOS(), linux = OperatingSystem.IsLinux();
        if (!mac && !linux && !OperatingSystem.IsFreeBSD()) return false;
        const uint echo = 0x8;
        uint lines = linux ? 0x2u : 0x100u;
        byte* settings = stackalloc byte[256]; // larger than struct termios on every system
        int file = tcgetattr(1, settings) == 0 ? 1 : tcgetattr(2, settings) == 0 ? 2 : -1;
        if (file < 0 || tcgetpgrp(file) != getpgrp()) return false;
        uint* flags = (uint*)(settings + (mac ? 24 : 12)); // c_lflag
        bool isOn = (*flags & echo) != 0;
        if ((*flags & lines) == 0 || isOn == on) return false;
        *flags ^= echo;
        return tcsetattr(file, 0, settings) == 0;
    }

    /// <summary>A program in the background ("tool &amp;") would be stopped when it changes the terminal.</summary>
    private static bool IsInFront()
    {
        try
        {
            return tcgetpgrp(0) == getpgrp();
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;
        }
    }

    [LibraryImport("libc")]
    private static partial int tcgetpgrp(int file);

    [LibraryImport("libc")]
    private static partial int getpgrp();

    [LibraryImport("libc")]
    private static partial int tcgetattr(int file, byte* settings);

    [LibraryImport("libc")]
    private static partial int tcsetattr(int file, int when, byte* settings);
}
