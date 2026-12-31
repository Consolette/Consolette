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
    private readonly ShellStop _stop;
    private readonly CaughtConsole _console;

    public ConsoleGuard(LiveStage stage)
    {
        Action<PosixSignalContext> signal = context =>
        {
            StopSignal.Came(context);
            stage.Rescue(); // the program can still say that it goes on
        };
        _end = new LastMoment(() => stage.Rescue(ends: true), signal).On(PosixSignal.SIGINT, signal);
        bool stopped = false;
        _stop = new ShellStop(() =>
        {
            stopped = true;
            stage.Stop();
        }, () =>
        {
            stage.Continue(stopped);
            stopped = false;
        }, isReady: true);
        _console = new CaughtConsole(stage);
        StopSignal.Listen();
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
        _stop.Dispose();
        _console.Dispose();
        StopSignal.Forget();
    }
}
