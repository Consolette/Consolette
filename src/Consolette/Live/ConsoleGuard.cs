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
        Action signal = () => stage.Rescue(); // the program can still say that it goes on
        _end = new LastMoment(() => stage.Rescue(ends: true), signal).On(PosixSignal.SIGINT, signal);
        if (!OperatingSystem.IsWindows()) _end.On(PosixSignal.SIGTSTP, signal).On(PosixSignal.SIGCONT, stage.Continue);
        _console = new CaughtConsole(stage);
    }

    /// <summary>Hands over the text that did not end with a new line yet, as a line of its own.</summary>
    public void FlushRest() => _console.FlushRest();

    /// <summary>Hands over the text that did not end with a new line yet. Something else goes on in this line.</summary>
    public void HandOverRest() => _console.HandOverRest();

    /// <summary>The end of the text that did not end with a new line yet.</summary>
    public string Rest(int width, int rows) => _console.Rest(width, rows);

    public void Dispose()
    {
        _end.Dispose();
        _console.Dispose();
    }
}
