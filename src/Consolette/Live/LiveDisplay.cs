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
    private int _rowOffset;
    private int _savedRegionHeight;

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
    /// Sets the row offset applied to every frame: the live region is drawn relative
    /// to the cursor's starting row (1 = one line below the prompt) instead of at
    /// absolute screen coordinates, so existing text is never overwritten.
    /// </summary>
    public void SetRowOffset(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        _rowOffset = offset;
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
        diff.SetTargetRowOffset(_rowOffset);

        // Anchor below the user's prompt and keep the terminal from scrolling:
        // save the cursor now, and make the saved point follow the region as it
        // grows so the restore always lands on the prompt's line.
        if (_output is StreamTerminalOutput stream)
        {
            _savedRegionHeight = _minHeight;
            stream.WriteAscii($"\x1b[{Math.Max(1, _savedRegionHeight) - 1 - _rowOffset}T\x1b[s");
        }
        
        while (!cancellationToken.IsCancellationRequested)
        {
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
                diff.SetTargetRowOffset(_rowOffset);
                diff.Compute(_previousFrame, _currentFrame!, ColorMode.TrueColor);
                _output.Write(diff.Bytes);
                _output.Flush();
            }
            else
            {
                // First frame: write everything (TODO: implement full write)
                // For now, just compute a diff against an empty buffer
                var emptyBuffer = ScreenBuffer.Create(_width, _minHeight);
                diff.Reset();
                diff.SetTargetRowOffset(_rowOffset);
                diff.Compute(emptyBuffer, _currentFrame!, ColorMode.TrueColor);
                _output.Write(diff.Bytes);
                _output.Flush();
            }

            // If the region grew, move the saved cursor point down with it so a
            // later restore still lands on the line the prompt was on.
            if (_output is StreamTerminalOutput liveStream &&
                _currentFrame != null && _currentFrame.Height > _savedRegionHeight)
            {
                liveStream.WriteAscii($"\x1b[{_currentFrame.Height - _savedRegionHeight}T");
                _savedRegionHeight = _currentFrame.Height;
            }

            (_previousFrame, _currentFrame) = (_currentFrame, null);

            // Yield to avoid busy-waiting
            await Task.Delay(16, cancellationToken); // ~60 FPS
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _cts.Cancel();
        _cts.Dispose();
        try
        {
            _renderLoop?.GetAwaiter().GetResult();
        }
        catch (OperationCanceledException)
        {
            // Expected when disposing while the render loop is running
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