using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// An <see cref="ITerminalOutput"/> that records everything written in memory.
/// Used by <see cref="TestTerminal"/> and available to applications for their own tests.
/// </summary>
public sealed class RecordingTerminalOutput : ITerminalOutput
{
    private readonly MemoryStream _stream = new();
    private bool _disposed;

    /// <summary>How many bytes were written so far.</summary>
    public long BytesWritten => _stream.Length;

    /// <summary>All bytes written so far.</summary>
    public ReadOnlyMemory<byte> RecordedBytes => _stream.GetBuffer().AsMemory(0, (int)_stream.Length);

    /// <summary>All bytes written so far, decoded as UTF-8 (escape codes included).</summary>
    public string RecordedText => Encoding.UTF8.GetString(_stream.GetBuffer(), 0, (int)_stream.Length);

    /// <inheritdoc/>
    public void Write(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _stream.Write(data);
    }

    /// <inheritdoc/>
    public void Flush() => _stream.Flush();

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed = true;
        _stream.Dispose();
    }
}
