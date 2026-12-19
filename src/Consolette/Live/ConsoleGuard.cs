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
    private readonly LastMoment _end;
    private readonly Writer? _out, _error;
    private readonly TextWriter? _ourOut, _ourError;

    public ConsoleGuard(LiveStage stage)
    {
        _end = new LastMoment(stage.Rescue).On(PosixSignal.SIGINT, stage.Rescue);
        if (!OperatingSystem.IsWindows()) _end.On(PosixSignal.SIGTSTP, stage.Rescue).On(PosixSignal.SIGCONT, stage.Continue);

        // A program that writes only one of the two into a file still gets that file as it is.
        if (!Console.IsOutputRedirected && !ConsoleWriters.IsCaught(error: false))
            _ourOut = ConsoleWriters.Put(error: false, _out = new Writer(stage, Console.Out));
        if (!Console.IsErrorRedirected && !ConsoleWriters.IsCaught(error: true))
            _ourError = ConsoleWriters.Put(error: true, _error = new Writer(stage, Console.Error));
    }

    /// <summary>Hands over the text that did not end with a new line yet.</summary>
    public void FlushRest()
    {
        _out?.FlushRest();
        _error?.FlushRest();
    }

    public void Dispose()
    {
        _end.Dispose();
        // The program may have put a writer of its own in the place of ours. Then it stays.
        if (_out is not null && ReferenceEquals(Console.Out, _ourOut)) ConsoleWriters.Put(error: false, _out.Inner);
        if (_error is not null && ReferenceEquals(Console.Error, _ourError)) ConsoleWriters.Put(error: true, _error.Inner);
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
