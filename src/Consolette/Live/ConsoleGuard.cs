using System.Runtime.InteropServices;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Watches over the real terminal while something moves: it gives the terminal back at Ctrl+C, a crash and the end of
/// the program, and it leads what the program writes to the console above the picture.
/// </summary>
internal sealed class ConsoleGuard : IDisposable
{
    private readonly LastMoment _end;
    private readonly CaughtConsole _console;

    public ConsoleGuard(LiveStage stage)
    {
        _end = new LastMoment(stage.Rescue).On(PosixSignal.SIGINT, stage.Rescue);
        if (!OperatingSystem.IsWindows()) _end.On(PosixSignal.SIGTSTP, stage.Rescue).On(PosixSignal.SIGCONT, stage.Continue);
        _console = new CaughtConsole(stage);
    }

    /// <summary>Hands over the text that did not end with a new line yet.</summary>
    public void FlushRest() => _console.FlushRest();

    public void Dispose()
    {
        _end.Dispose();
        _console.Dispose();
    }
}
