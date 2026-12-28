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

    /// <param name="say">Says that the work was cancelled.</param>
    public CtrlC(Action say) => _signals = [.. new[] { PosixSignal.SIGINT, PosixSignal.SIGTERM, PosixSignal.SIGHUP }.Select(one => PosixSignalRegistration.Create(one, _ =>
    {
        _came.Set();
        Once(say);
    }))];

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
}
