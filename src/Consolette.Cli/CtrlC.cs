using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Consolette.Cli;

/// <summary>
/// Ctrl+C while a command runs behind a spinner. The signal goes to the command and to this program, and it ends both. Before that the
/// spinner says so, or it would stay on the screen as if it still moved. The same for "kill" and for a shell that ends first.
/// </summary>
internal sealed class CtrlC : IDisposable
{
    private readonly ManualResetEventSlim _came = new();
    private readonly PosixSignalRegistration[] _signals;
    private readonly Lock _gate = new();
    private bool _ended;
    private int _command;
    private long _began;

    /// <param name="say">Says that the work was cancelled.</param>
    /// <summary>Gives Ctrl+C to a program.</summary>
    internal Action<int> GiveTo { get; init; } = process => _ = Send(process, 2); // SIGINT

    public CtrlC(Action say) => _signals = [.. new[] { PosixSignal.SIGINT, PosixSignal.SIGTERM, PosixSignal.SIGHUP }.Select(one => PosixSignalRegistration.Create(one, _ => Came(one, say)))];

    internal void Came(PosixSignal signal, Action say)
    {
        long when = Environment.TickCount64; // on a busy computer it can take long until it is its turn
        _came.Set();
        if (!_gate.TryEnter(2000)) return; // the start of the command hangs, and this program ends all the same
        try
        {
            if (signal == PosixSignal.SIGINT) PassOn(when);
            Once(say);
        }
        finally
        {
            _gate.Exit();
        }
    }

    /// <summary>
    /// The terminal sends Ctrl+C to the programs that are there. A command that began only a moment ago may have missed it, and then it would go
    /// on alone.
    /// </summary>
    private void PassOn(long when)
    {
        if (_command != 0 && when - _began < 500 && !OperatingSystem.IsWindows()) GiveTo(_command);
    }

    /// <summary>
    /// Begins what a person sees. Ctrl+C can come in the same moment: it waits until the spinner is there, or nobody would end its line.
    /// </summary>
    public T Begin<T>(Func<T> begin)
    {
        lock (_gate)
        {
            if (_ended) Thread.Sleep(1000); // the signal came before and ends this program, so nothing begins any more
            return begin();
        }
    }

    /// <summary>
    /// Begins a command. Ctrl+C waits here too: until the command is there, what this program writes goes into the pipe of the command, and nobody
    /// would see the last line of the spinner.
    /// </summary>
    public T Begin<T>(Func<T> begin, Func<T, Process> command) => Begin(() =>
    {
        T begun = begin();
        (_command, _began) = (command(begun).Id, Environment.TickCount64);
        return begun;
    });

    /// <summary>Says how the work ended, when Ctrl+C has not said it before.</summary>
    public void Once(Action say)
    {
        lock (_gate) // a second signal waits until the first one has said it
        {
            if (_ended) return;
            _ended = true;
            say();
        }
    }

    /// <summary>
    /// The command looks as if Ctrl+C had ended it. It can be faster than the signal for this program, and that one has to end it: a script
    /// goes on after a normal end, whatever the exit code is. Without a signal nobody has pressed Ctrl+C, and this comes back.
    /// </summary>
    public void WaitForSignal()
    {
        if (_came.Wait(200)) Thread.Sleep(1000);
    }

    public void Dispose()
    {
        foreach (PosixSignalRegistration signal in _signals) signal.Dispose();
        _came.Dispose();
    }

    [DllImport("libc", EntryPoint = "kill")]
    private static extern int Send(int process, int signal);
}
