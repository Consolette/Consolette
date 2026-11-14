using System.Text;
using Consolette.Rendering;

namespace Consolette.Live;

/// <summary>
/// Manages a live region on the terminal and allows printing lines above it.
/// </summary>
public sealed class LiveRegion : IDisposable
{
    private readonly ITerminalOutput _output;
    private readonly StringBuilder _aboveLines = new();
    private int _column;
    private int _row;
    private int _width;
    private int _rowOffset;
    private bool _disposed;
    private LiveDisplay? _display;

    /// <summary>
    /// Creates a new live region manager.
    /// </summary>
    /// <param name="output">The terminal output.</param>
    /// <param name="column">The column where the live region starts (0-based).</param>
    /// <param name="row">The row where the live region starts (0-based).</param>
    /// <param name="width">The width of the live region.</param>
    public LiveRegion(ITerminalOutput output, int column = 0, int row = 0, int width = 80)
    {
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _column = column;
        _row = row;
        _width = width;
    }

    /// <summary>
    /// Sets the row offset applied to every frame: the region is drawn relative to
    /// the cursor's starting row instead of at absolute screen coordinates, so
    /// existing text is never overwritten.
    /// </summary>
    public void SetRowOffset(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        _rowOffset = offset;
        _display?.SetRowOffset(offset);
    }

    /// <summary>
    /// Starts the live display with the specified render function.
    /// </summary>
    public void Start(Func<RenderContext, Task> renderAsync, int minHeight = 1)
    {
        _display = new LiveDisplay(_output, renderAsync, _column, _row, _width, minHeight);
        _display.SetRowOffset(_rowOffset);
        _display.Start();
    }

    /// <summary>
    /// Stops the live display.
    /// </summary>
    public async Task StopAsync()
    {
        if (_display != null)
        {
            await _display.StopAsync();
            _display = null;
        }
    }

    /// <summary>
    /// Prints a line above the live region. The line is buffered and will be written
    /// when the next frame is rendered.
    /// </summary>
    /// <param name="text">The text to print.</param>
    public void PrintAbove(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _aboveLines.AppendLine(text);
    }

    /// <summary>
    /// Prints multiple lines above the live region.
    /// </summary>
    /// <param name="lines">The lines to print.</param>
    public void PrintAbove(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        foreach (string line in lines)
        {
            PrintAbove(line);
        }
    }

    /// <summary>
    /// Requests a re-render of the live region.
    /// </summary>
    public void Update()
    {
        _display?.Update();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _display?.Dispose();
    }
}