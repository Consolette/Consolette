using System.Runtime.InteropServices;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Keys that the user presses while something moves must not appear in the picture. They wait for the next question.
/// </summary>
internal static partial class QuietKeys
{
    /// <summary>
    /// Switches off the echo of the terminal. .NET does it as soon as it looks for a key, keeps Ctrl+C and Ctrl+Z working, gives the
    /// settings back at the end and to every other program that is started. Windows shows a key only when somebody reads a line.
    /// </summary>
    public static void Begin()
    {
        if (OperatingSystem.IsWindows() || !TerminalDetection.IsInputInteractive() || !IsInFront()) return;
        LastMoment.KeepTerminal();
        // Another thread may wait for a key or a line right now. Then the echo is off already and this would wait too.
        Task.Run(Look).Wait(100);
    }

    /// <summary>Takes a key that waits. False without a keyboard, and for a program in the background.</summary>
    public static bool TryRead(out ConsoleKeyInfo key)
    {
        key = default;
        try
        {
            if (!TerminalDetection.IsInputInteractive() || !(OperatingSystem.IsWindows() || IsInFront()) || !Console.KeyAvailable) return false;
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
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            // The terminal is gone.
        }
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
}
