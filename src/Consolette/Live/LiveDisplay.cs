using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Draws a buffer about 60 times per second into any <see cref="ITerminalOutput"/>, until it is stopped. This is the
/// low level way, for a program that fills the cells by itself. For everything else use <see cref="UI.Live(Action{LiveArea})"/>.
/// </summary>
public sealed class LiveDisplay : IDisposable
{
    private readonly ITerminalOutput _output;
    private readonly Func<RenderContext, Task> _renderAsync;
    private readonly int _column, _row, _width, _minHeight;
    private readonly CancellationTokenSource _cts = new();
    private readonly FramePainter _painter = new(ColorMode.TrueColor);
    private readonly List<string> _above = [];
    private Task? _renderLoop;
    private bool _disposed;

    /// <summary>Creates a live display. <paramref name="renderAsync"/> is called for every frame.</summary>
    /// <param name="output">The terminal output to write to.</param>
    /// <param name="renderAsync">The render function, called repeatedly until <see cref="StopAsync"/>.</param>
    /// <param name="column">Handed to the render function as it is.</param>
    /// <param name="row">Handed to the render function as it is.</param>
    /// <param name="width">The width of the buffer.</param>
    /// <param name="minHeight">The height of the buffer.</param>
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
        (_column, _row, _width, _minHeight) = (column, row, width, Math.Max(1, minHeight));
    }

    /// <summary>Has no effect: the picture is always drawn at the place of the cursor.</summary>
    public void SetRowOffset(int offset) => ArgumentOutOfRangeException.ThrowIfNegative(offset);

    /// <summary>Starts to draw. Call <see cref="StopAsync"/> to stop it.</summary>
    public void Start() => _renderLoop ??= Task.Run(() => RenderLoopAsync(_cts.Token));

    /// <summary>Draws the last frame and stops.</summary>
    public async Task StopAsync()
    {
        if (_renderLoop is null) return;
        await _cts.CancelAsync();
        await _renderLoop;
        _renderLoop = null;
    }

    /// <summary>Has no effect: every frame is drawn anyway, and only what changed is written.</summary>
    public void Update()
    {
    }

    /// <summary>Writes a line above the picture together with the next frame.</summary>
    internal void Above(string text)
    {
        lock (_above) _above.Add(text);
    }

    private async Task RenderLoopAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            // Read before drawing: after StopAsync one more frame is always drawn, so the last state is on the screen
            // even when Stop comes right after Start or after a change.
            bool lastFrame = cancellationToken.IsCancellationRequested;
            var frame = ScreenBuffer.Create(_width, _minHeight);
            _ = _renderAsync(new RenderContext(frame, _column, _row)); // it should not wait for anything
            lock (_above)
            {
                if (_above.Count > 0) _painter.Erase(_width);
                foreach (string text in _above) _painter.Put(text + "\r\n");
                _above.Clear();
            }

            _painter.Draw(frame);
            if (_painter.Length > 0)
            {
                _output.Write(_painter.Take());
                _output.Flush();
            }

            if (lastFrame) break;
            await Task.Delay(16, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>Stops it.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        _renderLoop?.GetAwaiter().GetResult();
        _cts.Dispose();
    }
}

/// <summary>What the render function of a <see cref="LiveDisplay"/> gets for each frame.</summary>
public readonly struct RenderContext
{
    internal RenderContext(ScreenBuffer buffer, int column, int row)
    {
        Buffer = buffer;
        Column = column;
        Row = row;
    }

    /// <summary>The empty buffer to draw into.</summary>
    public ScreenBuffer Buffer { get; }

    /// <summary>The column that was given to the constructor.</summary>
    public int Column { get; }

    /// <summary>The row that was given to the constructor.</summary>
    public int Row { get; }
}
