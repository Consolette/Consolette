using System.Runtime.InteropServices;

namespace Consolette;

/// <summary>
/// Ctrl+C while a part of a text is marked. It copies then, and nothing may end by it. A terminal makes a signal of it, which goes to every program of a
/// pipe and to every handler of this one. So as long as somebody waits for a key, it comes as a key here.
/// </summary>
internal static unsafe partial class CopyKey
{
    private const int Moment = 500; // a signal needs a little time until it is here

    private static readonly Lock Gate = new();
    private static object? _owner; // who looks for keys of the console and shows a marked text
    private static ConsoleCancelEventArgs? _taken; // the signal that was for the text
    private static bool _isAsked; // the owner has to copy
    private static volatile bool _isOurs; // the console gives Ctrl+C as a key because of us
    private static long _since; // when that began

    /// <summary>
    /// Is said before every look for a key, because a program that was started gives the console back with other settings. At the other end of a
    /// connection Ctrl+C is always a key.
    /// </summary>
    /// <param name="keys">Where the keys come from.</param>
    /// <param name="owner">Who reads them.</param>
    /// <param name="marked">A part of its text is marked.</param>
    public static void Keep(IInputReader? keys, object owner, bool marked)
    {
        if (keys is StreamKeys connection) connection.IsForText = marked;
        if (keys is not ConsoleInputReader || (!marked && Volatile.Read(ref _owner) is null)) return;
        lock (Gate)
        {
            if (!marked) _isAsked = false;
            _owner = marked ? owner : null; // only one looks for keys, so a mark of somebody else does not count now
            Switch(asKey: marked);
        }
    }

    /// <summary>Code of the program runs now. Ctrl+C has to reach it, so it is a signal again. The first one is still for the text.</summary>
    public static void Release(object owner)
    {
        if (!_isOurs) return;
        lock (Gate)
        {
            if (_owner == owner) Switch(asKey: false);
        }
    }

    /// <summary>Nothing is marked any more, or something else has the terminal.</summary>
    public static void Forget(IInputReader? keys, object owner)
    {
        if (keys is StreamKeys connection) connection.IsForText = false;
        if (Volatile.Read(ref _owner) != owner) return;
        lock (Gate)
        {
            if (_owner != owner) return;
            (_owner, _isAsked) = (null, false);
            Switch(asKey: false);
        }
    }

    /// <summary>
    /// True when this signal is for the marked text, so nobody ends by it. The next one is not, when nobody has looked for a key in between. One that comes
    /// while Ctrl+C is a key is not from the user but from another program that wants this one to end.
    /// </summary>
    public static bool Takes(ConsoleCancelEventArgs signal)
    {
        lock (Gate)
        {
            if (_taken == signal) return true; // another handler has asked already
            if (_owner is null || _isAsked || signal.SpecialKey != ConsoleSpecialKey.ControlC) return false;
            if (_isOurs && Environment.TickCount64 - _since > Moment) return false;
            (_taken, _isAsked) = (signal, true);
            return signal.Cancel = true;
        }
    }

    /// <summary>True when a signal came for the marked text of this one. It is told once.</summary>
    public static bool IsAsked(object owner)
    {
        if (!Volatile.Read(ref _isAsked)) return false;
        lock (Gate)
        {
            if (_owner != owner || !_isAsked) return false;
            _isAsked = false;
            return true;
        }
    }

    /// <summary>
    /// True when Ctrl+C that comes as a key ends something, as the signal does. False for a program that wants the key for itself:
    /// <see cref="Console.TreatControlCAsInput"/>.
    /// </summary>
    public static bool Ends(IInputReader? keys) => keys is StreamKeys || (keys is ConsoleInputReader && (_isOurs || !Console.TreatControlCAsInput));

    private static void Switch(bool asKey)
    {
        if (!asKey && !_isOurs) return;
        try
        {
            if (OperatingSystem.IsWindows()) SwitchConsole(asKey);
            else SwitchTerminal(asKey);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException)
        {
            _isOurs = false; // the terminal is gone
        }
    }

    private static void SwitchConsole(bool asKey)
    {
        if (asKey && Console.TreatControlCAsInput) return; // since the last look, or because the program wants it for itself
        Console.TreatControlCAsInput = asKey;
        IsKey(asKey);
    }

    /// <summary>
    /// Changes only which sign makes the signal, and only while .NET reads single keys. Without signals at all, as .NET does it, Ctrl+Z would be a key
    /// too.
    /// </summary>
    private static void SwitchTerminal(bool asKey)
    {
        const byte control = 3;
        bool mac = OperatingSystem.IsMacOS(), linux = OperatingSystem.IsLinux();
        if (!mac && !linux && !OperatingSystem.IsFreeBSD()) return;
        uint lines = linux ? 0x2u : 0x100u; // ICANON
        byte nothing = linux ? (byte)0 : (byte)0xff;
        byte* settings = stackalloc byte[256]; // larger than struct termios on every system
        lock (QuietKeys.Gate)
        {
            if (!asKey) _isOurs = false;
            if (tcgetpgrp(0) != getpgrp() || tcgetattr(0, settings) != 0) return;
            if (asKey && (*(uint*)(settings + (mac ? 24 : 12)) & lines) != 0) // c_lflag: another program has the terminal
            {
                _isOurs = false;
                return;
            }

            byte* sign = settings + (mac ? 32 + 8 : linux ? 17 : 16 + 8); // VINTR of c_cc
            if (*sign != (asKey ? control : nothing)) return;
            *sign = asKey ? nothing : control;
            if (tcsetattr(0, 0, settings) == 0) IsKey(asKey);
        }
    }

    private static void IsKey(bool asKey) => (_since, _isOurs) = (Environment.TickCount64, asKey);

    [LibraryImport("libc")]
    private static partial int tcgetpgrp(int file);

    [LibraryImport("libc")]
    private static partial int getpgrp();

    [LibraryImport("libc")]
    private static partial int tcgetattr(int file, byte* settings);

    [LibraryImport("libc")]
    private static partial int tcsetattr(int file, int when, byte* settings);
}
