using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Somebody who needs the terminal for a picture, so text of the program has to wait or to go to another place.</summary>
internal interface ITextCatcher
{
    /// <summary>False: text can be written at once.</summary>
    bool KeepsText { get; }

    /// <summary>Takes text that the program wrote to <paramref name="writer"/>. False when it can be written at once.</summary>
    bool Take(TextWriter writer, string text);
}

/// <summary>
/// Stands in the place of <see cref="Console.Out"/> and <see cref="Console.Error"/> until it is disposed, and hands over whole lines.
/// A program that writes only one of the two into a file still gets that file as it is.
/// </summary>
internal sealed class CaughtConsole : IDisposable
{
    private readonly Writer? _out, _error;
    private readonly TextWriter? _ourOut, _ourError;

    public CaughtConsole(ITextCatcher catcher)
    {
        if (!Console.IsOutputRedirected && !ConsoleWriters.IsCaught(error: false))
            _ourOut = ConsoleWriters.Put(error: false, _out = new Writer(catcher, Console.Out));
        if (!Console.IsErrorRedirected && !ConsoleWriters.IsCaught(error: true))
            _ourError = ConsoleWriters.Put(error: true, _error = new Writer(catcher, Console.Error));
    }

    /// <summary>Hands over the text that did not end with a new line yet.</summary>
    public void FlushRest()
    {
        _out?.FlushRest();
        _error?.FlushRest();
    }

    public void Dispose()
    {
        // The program may have put a writer of its own in the place of ours. Then it stays.
        if (_out is not null && ReferenceEquals(Console.Out, _ourOut)) ConsoleWriters.Put(error: false, _out.Inner);
        if (_error is not null && ReferenceEquals(Console.Error, _ourError)) ConsoleWriters.Put(error: true, _error.Inner);
    }

    private sealed class Writer(ITextCatcher catcher, TextWriter inner) : TextWriter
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
                int end = catcher.KeepsText ? text.LastIndexOf('\n') + 1 : text.Length;
                if (end > 0 && !catcher.Take(inner, text[..end]))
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
                catcher.Take(inner, _rest.Append(Environment.NewLine).ToString());
                _rest.Clear();
            }
        }
    }
}
