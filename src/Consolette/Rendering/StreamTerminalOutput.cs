namespace Consolette.Rendering;

/// <summary>An <see cref="ITerminalOutput"/> that writes to a stream (used for stdout).</summary>
public sealed class StreamTerminalOutput : ITerminalOutput
{
    private readonly Stream _stream;
    private long _bytesWritten;

    /// <summary>Writes into a stream.</summary>
    public StreamTerminalOutput(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
    }

    /// <summary>How many bytes were written so far.</summary>
    public long BytesWritten => _bytesWritten;

    /// <summary>
    /// Saves the cursor position (DEC private mode 25, <c>CSI s</c>). The terminal
    /// will not move this point when it scrolls.
    /// </summary>
    public void SaveCursor() => WriteAscii("\x1b[s");

    /// <summary>Restores a position saved with <see cref="SaveCursor"/> (<c>CSI u</c>).</summary>
    public void RestoreCursor() => WriteAscii("\x1b[u");

    /// <inheritdoc/>
    public void Write(ReadOnlySpan<byte> data)
    {
        _stream.Write(data);
        _bytesWritten += data.Length;
    }

    /// <summary>Writes an ASCII escape sequence directly to the stream.</summary>
    public void WriteAscii(string sequence)
    {
        // One write for the whole sequence: byte by byte the terminal can draw a half sequence.
        Write(System.Text.Encoding.ASCII.GetBytes(sequence));
    }

    /// <inheritdoc/>
    public void Flush() => _stream.Flush();

    /// <inheritdoc/>
    public void Dispose()
    {
        // We do not own the stream; flush only.
        Flush();
    }
}
