using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A <see cref="LiveDisplay"/> with lines above it. This is the low level way. For everything else use
/// <see cref="UI.Live(Action{LiveArea})"/>: there <c>UI.Say</c> and <c>Console.WriteLine</c> go above the picture.
/// </summary>
/// <param name="output">The terminal output.</param>
/// <param name="column">Handed to the render function as it is.</param>
/// <param name="row">Handed to the render function as it is.</param>
/// <param name="width">The width of the buffer.</param>
public sealed class LiveRegion(ITerminalOutput output, int column = 0, int row = 0, int width = 80) : IDisposable
{
    private readonly ITerminalOutput _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly List<string> _early = [];
    private LiveDisplay? _display;

    /// <summary>Has no effect: the picture is always drawn at the place of the cursor.</summary>
    public void SetRowOffset(int offset) => ArgumentOutOfRangeException.ThrowIfNegative(offset);

    /// <summary>Starts to draw with this render function.</summary>
    public void Start(Func<RenderContext, Task> renderAsync, int minHeight = 1)
    {
        _display = new LiveDisplay(_output, renderAsync, column, row, width, minHeight);
        foreach (string line in _early) _display.Above(line);
        _early.Clear();
        _display.Start();
    }

    /// <summary>Draws the last frame and stops.</summary>
    public async Task StopAsync()
    {
        if (_display is null) return;
        await _display.StopAsync();
        _display = null;
    }

    /// <summary>Writes a line above the picture together with the next frame.</summary>
    public void PrintAbove(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (_display is null) _early.Add(text);
        else _display.Above(text);
    }

    /// <summary>Writes several lines above the picture.</summary>
    public void PrintAbove(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        foreach (string line in lines) PrintAbove(line);
    }

    /// <summary>Has no effect: every frame is drawn anyway.</summary>
    public void Update()
    {
    }

    /// <summary>Stops it.</summary>
    public void Dispose() => _display?.Dispose();
}
