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

    /// <summary>Held by the part of this library that has the reader of .NET. So no other part takes it for a thread of the program that waits for a key.</summary>
    private static readonly Lock Ours = new();

    private static bool _isOurs; // the echo is off because of us, and nobody else gives it back
    private static volatile bool _looked;
    private static volatile bool _reads; // a full window takes all keys of the terminal

    /// <summary>
    /// Switches off the echo of the terminal. .NET does it as soon as it looks for a key, keeps Ctrl+C and Ctrl+Z working, gives the
    /// settings back at the end and to every other program that is started. Windows shows a key only when somebody reads a line.
    /// </summary>
    /// <param name="reads">True: the keys are for this program, also in a terminal where nobody knows which program is in front.</param>
    public static void Begin(bool reads = false)
    {
        if (reads) _reads = true;
        if (OperatingSystem.IsWindows() || !TerminalDetection.IsInputInteractive() || !IsInFront()) return;
        LastMoment.KeepTerminal();
        // When another thread waits for a key or a line right now, the echo is off already, and a look would wait too.
        if (TakeReader() is not { } reader) return;
        try
        {
            // It is over before a program is started that reads from the terminal: a look that comes late would take the Enter key away from it.
            _ = Console.KeyAvailable;
            _looked = true;
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            // The terminal is gone.
        }
        finally
        {
            GiveReader(reader);
        }
    }

    /// <summary>
    /// After a stop. When it has begun already, <see cref="Keep"/> does all that is needed: another program can wait for a line now, and a look would take
    /// its Enter key away.
    /// </summary>
    public static void GoOn()
    {
        if (!_looked) Begin();
    }

    /// <summary>
    /// Takes the reader of .NET until <see cref="GiveReader"/>, so nobody else can begin to wait for a key: that thread would get what is not meant for it, and
    /// both would change how the terminal treats keys. Null: a thread of the program waits for a key or a line already, and .NET locks the reader for so long.
    /// </summary>
    /// <param name="waits">True: somebody who has it only for a moment gets the time for that.</param>
    public static TextReader? TakeReader(bool waits = true)
    {
        TextReader reader = Console.In;
        if (waits) Ours.Enter();
        else if (!Ours.TryEnter()) return null;
        if (Monitor.TryEnter(reader, waits ? 5 : 0)) return reader;
        Ours.Exit();
        return null;
    }

    /// <summary>Gives back what <see cref="TakeReader"/> has taken.</summary>
    public static void GiveReader(TextReader reader)
    {
        Monitor.Exit(reader);
        Ours.Exit();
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
        if (!TerminalDetection.IsInputInteractive()) return false;
        TextReader? reader = null;
        // Who waits for a line gets it whole. A look would wait too, and with it everybody who wants the keys.
        if (!OperatingSystem.IsWindows() && (!IsInFront() || (reader = TakeReader(waits: false)) is null)) return false;
        try
        {
            if (!Console.KeyAvailable) return false;
            key = Console.ReadKey(intercept: true);
            return true;
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            return false; // the terminal is gone
        }
        finally
        {
            if (reader is not null) GiveReader(reader);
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
        if (file < 0 || !IsInFront(file)) return false;
        uint* flags = (uint*)(settings + (mac ? 24 : 12)); // c_lflag
        bool isOn = (*flags & echo) != 0;
        if ((*flags & lines) == 0 || isOn == on) return false;
        *flags ^= echo;
        return tcsetattr(file, 0, settings) == 0;
    }

    /// <summary>
    /// A program in the background ("tool &amp;") would be stopped when it changes the terminal. After "su -c" or "setsid" the terminal belongs to no
    /// shell: it names no program (-1) and stops none. Then only a full window takes it, because a tool that just writes can have a shell beside it.
    /// </summary>
    private static bool IsInFront(int file = 0)
    {
        try
        {
            int front = tcgetpgrp(file);
            return front == getpgrp() || (front < 0 && _reads);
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
