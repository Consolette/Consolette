using Consolette.Rendering;
using Consolette.Style;

namespace Consolette.Live;

/// <summary>
/// Drives a live, auto-refreshing view rendered into a dedicated region of the screen.
/// Thread-safe: <see cref="Update"/> can be called from any thread.
/// </summary>
public sealed class LiveDisplay : IDisposable
{
    private readonly ITerminalOutput _output;
    private readonly Func<RenderContext, Task> _renderAsync;
    private readonly int _minHeight;
    private readonly CancellationTokenSource _cts = new();
    private Task? _renderLoop;
    private ScreenBuffer? _previousFrame;
    private ScreenBuffer? _currentFrame;
    private readonly object _lock = new();
    private bool _disposed;
    private int _column;
    private int _row;
    private int _width;

    /// <summary>
    /// Creates a new live display that will render into the specified region.
    /// </summary>
    /// <param name="output">The terminal output to write to.</param>
    /// <param name="renderAsync">The render function, called repeatedly until cancellation.</param>
    /// <param name="column">The column where the live region starts (0-based).</param>
    /// <param name="row">The row where the live region starts (0-based).</param>
    /// <param name="width">The width of the live region.</param>
    /// <param name="minHeight">The minimum height of the live region (it will grow if the render function needs more).</param>
    public LiveDisplay(
        ITerminalOutput output,
        Func<RenderContext, Task> renderAsync,
        int column = 0,
        int row = 0,
        int width = 80,
        int minHeight = 1)
    {
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _renderAsync = renderAsync ?? throw new ArgumentNullException(nameof(renderAsync));
        _column = column;
        _row = row;
        _width = width;
        _minHeight = Math.Max(1, minHeight);
    }

    /// <summary>
    /// Sets the row offset applied to every frame. The live region is drawn relative
    /// to the cursor's starting position, so existing text is never overwritten; the
    /// engine emits only relative moves and never needs an offset, so this is kept
    /// for API compatibility and has no effect.
    /// </summary>
    public void SetRowOffset(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
    }

    /// <summary>
    /// Starts the live display. Call <see cref="StopAsync"/> to stop it.
    /// </summary>
    public void Start()
    {
        if (_renderLoop != null)
            return;

        _renderLoop = Task.Run(() => RenderLoopAsync(_cts.Token));
    }

    /// <summary>
    /// Signals the render loop to stop and waits for it to finish.
    /// </summary>
    public async Task StopAsync()
    {
        if (_renderLoop == null)
            return;

        await _cts.CancelAsync();
        try
        {
            await _renderLoop;
        }
        catch (OperationCanceledException)
        {
            // Expected
        }
        _renderLoop = null;
    }

    /// <summary>
    /// Requests a re-render on the next frame.
    /// </summary>
    public void Update()
    {
        // The render loop checks for updates on each iteration.
        // This method exists for API symmetry; future versions can add signaling.
    }

    private async Task RenderLoopAsync(CancellationToken cancellationToken)
    {
        var diff = new FrameDiff();

        // Purely relative output: the first frame is written at the current
        // cursor position and reserves its lines; every later frame moves the
        // cursor back up N lines (N = reserved height) and rewrites the region.
        // No absolute positions and no cursor save/restore are ever emitted.
        try
        {
        while (true)
        {
            // Read before drawing: after StopAsync one more frame is always drawn, so the last
            // state is on the screen even when Stop comes right after Start or after a change.
            bool lastFrame = cancellationToken.IsCancellationRequested;
            lock (_lock)
            {
                _currentFrame ??= ScreenBuffer.Create(_width, _minHeight);
                var context = new RenderContext(_currentFrame, _column, _row);
                _ = _renderAsync(context); // Fire and forget; the render function should be synchronous or very fast.
            }

            // Diff and write
            if (_previousFrame != null)
            {
                diff.Reset();
                diff.Compute(_previousFrame, _currentFrame!, ColorMode.TrueColor);
                _output.Write(diff.Bytes);
                _output.Flush();
            }
            else
            {
                // First frame: diff against an empty buffer and reserve the region
                // by leaving the cursor on a fresh line below it (endWithNewline).
                var emptyBuffer = ScreenBuffer.Create(_width, _minHeight);
                diff.Reset();
                diff.SetEndWithNewline(true);
                diff.Compute(emptyBuffer, _currentFrame!, ColorMode.TrueColor);
                _output.Write(diff.Bytes);
                _output.Flush();
            }

            // Move back to the top of the region so the next frame rewrites in
            // place: up exactly CursorRow rows (the diff's last written row) and
            // back to column 1. Nothing is emitted when the diff was empty.
            if (diff.Length > 0 && _output is StreamTerminalOutput liveStream)
            {
                if (diff.CursorRow > 0)
                {
                    liveStream.WriteAscii($"\x1b[{diff.CursorRow}A");
                }

                liveStream.WriteAscii("\r");
                liveStream.Flush();
            }

            (_previousFrame, _currentFrame) = (_currentFrame, null);

            if (lastFrame) break;

            // Yield to avoid busy-waiting, about 60 frames per second.
            try
            {
                await Task.Delay(16, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Stopped: draw the last frame.
            }
        }
        }
        finally
        {
            // Leave the cursor on the fresh line below the region, so the next text does not overwrite it.
            if (_previousFrame is not null && _output is StreamTerminalOutput stream)
            {
                stream.WriteAscii($"\x1b[{_previousFrame.Height}B\r");
                stream.Flush();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _cts.Cancel();
        try
        {
            _renderLoop?.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            // Expected when disposing while the render loop is running
        }
        finally
        {
            _cts.Dispose();
        }
    }
}

/// <summary>
/// Context passed to the render function on each frame.
/// </summary>
public readonly struct RenderContext
{
    internal RenderContext(ScreenBuffer buffer, int column, int row)
    {
        Buffer = buffer;
        Column = column;
        Row = row;
    }

    /// <summary>
    /// The buffer to render into. Clear it first, then draw your UI.
    /// </summary>
    public ScreenBuffer Buffer { get; }

    /// <summary>The column where this live region starts on the terminal.</summary>
    public int Column { get; }

    /// <summary>The row where this live region starts on the terminal.</summary>
    public int Row { get; }
}