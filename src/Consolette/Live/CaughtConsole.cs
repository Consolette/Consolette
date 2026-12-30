using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Somebody who needs the terminal for a picture, so text of the program has to wait or to go to another place.</summary>
internal interface ITextCatcher
{
    /// <summary>False: text can be written at once.</summary>
    bool KeepsText { get; }

    /// <summary>False when what this code writes is not for this one, see <see cref="LiveStage.Hears"/>.</summary>
    bool Hears => true;

    /// <summary>Takes text that the program wrote to <paramref name="writer"/>. False when it can be written at once.</summary>
    bool Take(TextWriter writer, string text);

    /// <summary>The program wrote something without a line end. It can be seen with <see cref="CaughtConsole.Rest"/>.</summary>
    void RestGrows()
    {
    }
}

/// <summary>
/// Stands in the place of <see cref="Console.Out"/> and <see cref="Console.Error"/> until it is disposed, and hands over whole lines.
/// A program that writes only one of the two into a file still gets that file as it is.
/// </summary>
internal sealed class CaughtConsole : IDisposable
{
    private readonly CaughtWriter? _out, _error;
    private readonly TextWriter? _ourOut, _ourError;

    public CaughtConsole(ITextCatcher catcher)
        : this(catcher, Console.IsOutputRedirected || ConsoleWriters.IsCaught(error: false) ? null : Console.Out,
            Console.IsErrorRedirected || ConsoleWriters.IsCaught(error: true) ? null : Console.Error)
    {
        if (_out is not null) _ourOut = ConsoleWriters.Put(error: false, _out);
        if (_error is not null) _ourError = ConsoleWriters.Put(error: true, _error);
    }

    /// <summary>Catches what is written to <see cref="Out"/> and <see cref="Error"/>, without the console.</summary>
    internal CaughtConsole(ITextCatcher catcher, TextWriter? output, TextWriter? error)
    {
        var gate = new Lock();
        if (output is not null) _out = new CaughtWriter(catcher, output, gate);
        if (error is not null) _error = new CaughtWriter(catcher, error, gate);
        if (_out is not null && _error is not null) (_out.Other, _error.Other) = (_error, _out);
    }

    internal TextWriter? Out => _out;

    internal TextWriter? Error => _error;

    /// <summary>Hands over the text that did not end with a new line yet, as a line of its own.</summary>
    public void FlushRest()
    {
        _out?.HandOver(Environment.NewLine);
        _error?.HandOver(Environment.NewLine);
    }

    /// <summary>Hands over the text that did not end with a new line yet, because something else is written that goes on in this line.</summary>
    public void HandOverRest()
    {
        _out?.HandOver();
        _error?.HandOver();
    }

    /// <summary>The end of the text that did not end with a new line yet, as much of it as fits into some rows.</summary>
    public string Rest(int width, int rows) => (_out?.Rest(width, rows) ?? string.Empty) + (_error?.Rest(width, rows) ?? string.Empty);

    public void Dispose()
    {
        // The program may have put a writer of its own in the place of ours. Then it stays.
        if (_ourOut is not null && ReferenceEquals(Console.Out, _ourOut)) ConsoleWriters.Put(error: false, _out!.Inner);
        if (_ourError is not null && ReferenceEquals(Console.Error, _ourError)) ConsoleWriters.Put(error: true, _error!.Inner);
    }
}

/// <summary>Collects what is written until a line ends, and hands over whole lines. <paramref name="gate"/> is the one of both writers.</summary>
internal sealed class CaughtWriter(ITextCatcher catcher, TextWriter inner, Lock gate) : TextWriter
{
    private readonly StringBuilder _rest = new();

    public TextWriter Inner => inner;

    /// <summary>The writer for the other stream of the same window.</summary>
    public CaughtWriter? Other { get; set; }

    public override Encoding Encoding => inner.Encoding;

    public override void Write(char value) => Write(new ReadOnlySpan<char>(in value));

    public override void Write(char[] buffer, int index, int count) => Write(buffer.AsSpan(index, count));

    public override void Write(string? value) => Write(value.AsSpan());

    public override void Write(ReadOnlySpan<char> buffer)
    {
        if (buffer.IsEmpty) return;
        if (!catcher.Hears)
        {
            inner.Write(buffer);
            return;
        }

        lock (gate)
        {
            // Only the new text is looked at: a program can write one line in a hundred thousand pieces.
            int end = catcher.KeepsText ? buffer.LastIndexOf('\n') + 1 : buffer.Length;
            if (end > 0)
            {
                Other?.HandOver(); // it stands in the same line of the window
                string lines = _rest.Length == 0 ? buffer[..end].ToString() : _rest.Append(buffer[..end]).ToString();
                _rest.Clear();
                if (!catcher.Take(inner, lines))
                {
                    inner.Write(lines); // nothing moves now, for example because of a pause
                    inner.Write(buffer[end..]);
                    return;
                }

                if (end == buffer.Length) return;
            }

            _rest.Append(buffer[end..]);
            catcher.RestGrows();
        }
    }

    public override void Flush() => inner.Flush();

    /// <summary>Hands over what waits for the end of its line.</summary>
    public void HandOver(string end = "")
    {
        lock (gate)
        {
            if (_rest.Length == 0) return;
            string text = _rest.Append(end).ToString();
            _rest.Clear();
            if (!catcher.Take(inner, text)) inner.Write(text);
        }
    }

    /// <summary>The last rows of the line that has no end yet. It is cut where a row begins, so that the rows do not jump.</summary>
    public string Rest(int width, int rows)
    {
        lock (gate)
        {
            int start = Math.Max(0, _rest.Length / width - rows) * width;
            return _rest.Length == 0 ? string.Empty : _rest.ToString(start, _rest.Length - start);
        }
    }
}
