using System.Runtime.InteropServices;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Watches over the real terminal while something moves: it gives the terminal back at Ctrl+C, a crash and the end of
/// the program, and it leads what the program writes to the console above the picture.
/// </summary>
internal sealed class ConsoleGuard : IDisposable
{
    private readonly LiveStage _stage;
    private readonly List<PosixSignalRegistration> _signals = [];
    private readonly Writer? _out, _error;
    private readonly TextWriter? _ourOut, _ourError;

    public ConsoleGuard(LiveStage stage)
    {
        _stage = stage;
        On(PosixSignal.SIGINT, stage.Rescue);
        On(PosixSignal.SIGTERM, stage.Rescue);
        On(PosixSignal.SIGHUP, stage.Rescue);
        On(PosixSignal.SIGQUIT, stage.Rescue);
        if (!OperatingSystem.IsWindows())
        {
            On(PosixSignal.SIGTSTP, stage.Rescue);
            On(PosixSignal.SIGCONT, stage.Continue);
        }

        AppDomain.CurrentDomain.UnhandledException += OnCrash;
        AppDomain.CurrentDomain.ProcessExit += OnExit;

        // A program that writes only one of the two into a file still gets that file as it is.
        if (!Console.IsOutputRedirected)
        {
            Console.SetOut(_out = new Writer(stage, Console.Out));
            _ourOut = Console.Out; // the console puts a lock around it
        }

        if (!Console.IsErrorRedirected)
        {
            Console.SetError(_error = new Writer(stage, Console.Error));
            _ourError = Console.Error;
        }
    }

    // Our part is only to clean up. Whether the program ends is decided by the others, as always.
    private void On(PosixSignal signal, Action act)
    {
        try
        {
            _signals.Add(PosixSignalRegistration.Create(signal, _ => act()));
        }
        catch (Exception e) when (e is PlatformNotSupportedException or IOException)
        {
            // This system does not have the signal.
        }
    }

    private void OnCrash(object sender, UnhandledExceptionEventArgs e) => _stage.Rescue();

    private void OnExit(object? sender, EventArgs e) => _stage.Rescue();

    /// <summary>Hands over the text that did not end with a new line yet.</summary>
    public void FlushRest()
    {
        _out?.FlushRest();
        _error?.FlushRest();
    }

    public void Dispose()
    {
        AppDomain.CurrentDomain.UnhandledException -= OnCrash;
        AppDomain.CurrentDomain.ProcessExit -= OnExit;
        foreach (PosixSignalRegistration signal in _signals) signal.Dispose();
        // The program may have put a writer of its own in the place of ours. Then it stays.
        if (_out is not null && ReferenceEquals(Console.Out, _ourOut)) Console.SetOut(_out.Inner);
        if (_error is not null && ReferenceEquals(Console.Error, _ourError)) Console.SetError(_error.Inner);
    }

    /// <summary>Stands in the place of Console.Out. Whole lines go above the picture.</summary>
    private sealed class Writer(LiveStage stage, TextWriter inner) : TextWriter
    {
        private readonly StringBuilder _rest = new();

        public TextWriter Inner => inner;

        public override Encoding Encoding => inner.Encoding;

        public override void Write(char value) => Write(value.ToString());

        public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

        public override void Write(ReadOnlySpan<char> buffer) => Write(buffer.ToString());

        public override void Write(string? value)
        {
            if (string.IsNullOrEmpty(value)) return;
            lock (_rest)
            {
                string text = _rest.Append(value).ToString();
                _rest.Clear();
                int end = stage.KeepsText ? text.LastIndexOf('\n') + 1 : text.Length;
                if (end > 0 && !stage.Take(inner, text[..end]))
                {
                    inner.Write(text); // nothing moves now, for example because of a pause
                    return;
                }

                _rest.Append(text, end, text.Length - end);
            }
        }

        public override void Flush() => inner.Flush();

        public void FlushRest()
        {
            lock (_rest)
            {
                if (_rest.Length == 0) return;
                stage.Take(inner, _rest.Append(Environment.NewLine).ToString());
                _rest.Clear();
            }
        }
    }
}
