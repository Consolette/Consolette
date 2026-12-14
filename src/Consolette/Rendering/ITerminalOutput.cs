namespace Consolette.Rendering;

/// <summary>
/// A sink for rendered terminal bytes. The library writes escape codes and text here;
/// the real implementation writes to the console, the test implementation collects
/// everything in memory.
/// </summary>
public interface ITerminalOutput : IDisposable
{
    /// <summary>Writes raw bytes to the terminal.</summary>
    void Write(ReadOnlySpan<byte> data);

    /// <summary>Flushes any buffered output.</summary>
    void Flush();

    /// <summary>Total number of bytes written so far.</summary>
    long BytesWritten { get; }
}
