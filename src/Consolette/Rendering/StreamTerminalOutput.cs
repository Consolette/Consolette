namespace Consolette.Rendering;

/// <summary>An <see cref="ITerminalOutput"/> that writes to a stream (used for stdout).</summary>
public sealed class StreamTerminalOutput : ITerminalOutput
{
    private readonly Stream _stream;
    private long _bytesWritten;

    public StreamTerminalOutput(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
    }

    public long BytesWritten => _bytesWritten;

    public void Write(ReadOnlySpan<byte> data)
    {
        _stream.Write(data);
        _bytesWritten += data.Length;
    }

    public void Flush() => _stream.Flush();

    public void Dispose()
    {
        // We do not own the stream; flush only.
        Flush();
    }
}