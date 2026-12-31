using System.Runtime.InteropServices;

namespace Consolette.Rendering;

/// <summary>
/// Calls something in the last moment of the program, so that the terminal is given back: after "kill", a closed window,
/// Ctrl+\, an error that nobody catches, and at the normal end. It never decides whether the program ends.
/// </summary>
internal sealed class LastMoment : IDisposable
{
    private static readonly Lock Gate = new();
    private static LastMoment? _forever;

    private readonly Action _act;
    private readonly List<PosixSignalRegistration> _signals = [];

    /// <param name="act">Is called when the program ends.</param>
    /// <param name="signal">Is called for a signal instead, because the program can go on after it. .NET does not say if it does.</param>
    public LastMoment(Action act, Action<PosixSignalContext>? signal = null)
    {
        _act = act;
        signal ??= _ => act();
        On(PosixSignal.SIGTERM, signal);
        On(PosixSignal.SIGHUP, signal);
        On(PosixSignal.SIGQUIT, signal);
        AppDomain.CurrentDomain.UnhandledException += OnCrash;
        AppDomain.CurrentDomain.ProcessExit += OnExit;
    }

    /// <summary>
    /// The first key that .NET reads switches off the echo of the terminal, for the rest of the program. .NET switches it on
    /// again at the end, but after a signal only when somebody listens to it. So somebody does from now on.
    /// </summary>
    public static void KeepTerminal()
    {
        if (_forever is not null) return;
        lock (Gate) _forever ??= new LastMoment(() => { });
    }

    /// <summary>Calls something at another signal too.</summary>
    public LastMoment On(PosixSignal signal, Action<PosixSignalContext> act)
    {
        try
        {
            _signals.Add(PosixSignalRegistration.Create(signal, act));
        }
        catch (Exception e) when (e is PlatformNotSupportedException or IOException)
        {
            // This system does not have the signal.
        }

        return this;
    }

    private void OnCrash(object sender, UnhandledExceptionEventArgs e) => _act();

    private void OnExit(object? sender, EventArgs e) => _act();

    public void Dispose()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnCrash;
        AppDomain.CurrentDomain.ProcessExit -= OnExit;
        foreach (PosixSignalRegistration signal in _signals) signal.Dispose();
    }
}
