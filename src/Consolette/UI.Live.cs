using Consolette.Rendering;

namespace Consolette;

// Output that changes while the program works: UI.Live and UI.Progress.
public static partial class UI
{
    /// <summary>
    /// Shows a picture that changes while <paramref name="work"/> runs: call <see cref="LiveArea.Show"/>
    /// as often as you like. The last picture stays on the screen.
    /// </summary>
    public static void Live(Action<LiveArea> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        var area = new LiveArea();
        try
        {
            work(area);
        }
        finally
        {
            area.Finish();
        }
    }

    /// <summary>
    /// Shows a progress bar for work of a known size. Call <see cref="ProgressTask.Advance"/> as it goes on;
    /// at the end one line stays on the screen.
    /// </summary>
    public static ProgressTask Progress(string label, int total = 100) => new(label, total);

    /// <summary>Runs <paramref name="work"/> with a progress bar.</summary>
    public static void Progress(string label, int total, Action<ProgressTask> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using ProgressTask task = Progress(label, total);
        work(task);
    }
}

/// <summary>A progress bar that is drawn again as the work goes on.</summary>
public sealed class ProgressTask : IDisposable
{
    private readonly ProgressBar _bar;
    private readonly int _total;
    private readonly string _label;
    private readonly bool _interactive;
    private readonly PromptRegion _region = new();
    private int _lastPercent = -1;
    private bool _done;

    internal ProgressTask(string label, int total)
    {
        _label = label ?? string.Empty;
        _total = Math.Max(1, total);
        _interactive = UI.Output.IsInteractive && TerminalDetection.IsInputInteractive();
        _bar = new ProgressBar().Label(_label).Max(_total);
        if (_interactive) RenderBar();
    }

    /// <summary>What is done so far.</summary>
    public double Progress => _bar.Progress;

    /// <summary>Adds finished work.</summary>
    public void Advance(double amount = 1)
    {
        _bar.Advance(amount);
        int percent = (int)(_bar.Progress / _total * 100);
        if (!_interactive || percent == _lastPercent) return;
        _lastPercent = percent;
        RenderBar();
    }

    /// <summary>Replaces the bar by one line that says it is done.</summary>
    public void Complete()
    {
        if (_done || !_interactive) return;
        _done = true;
        _region.Erase();
        UI.Output.WriteLine($"{_label}: {_bar.Progress:0}/{_total} done");
    }

    private void RenderBar()
    {
        int width = PromptRegion.WindowWidth();
        var frame = ScreenBuffer.Create(width, 1);
        _bar.Render(frame, 0, 0, width);
        _region.Print(frame);
    }

    /// <summary>Ends the bar.</summary>
    public void Dispose() => Complete();
}
