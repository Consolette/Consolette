using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Dashboard page — a live view of what the program itself can measure:
/// uptime, memory, frame time and a live chart. IsAnimated so the app
/// redraws it while it is open.
/// </summary>
public sealed class DashboardPage : ShowcasePage
{
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private readonly List<int> _frameTimes = [];
    private readonly List<int> _memoryMb = [];
    private long _lastTicks;
    private int _frame;
    private double _ms;

    public override string Name => "dashboard";
    public override string Title => "Dashboard";
    public override string Description => "Live page: uptime, memory, frame time, chart";

    public override bool IsAnimated => true;

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        // --- what the program can actually measure, on this machine, right now ---
        double nowMs = _clock.Elapsed.TotalMilliseconds;
        _ms = _frame == 0 ? 0 : nowMs - _lastTicks;
        long proc = Environment.WorkingSet;
        double mb = proc / 1024.0 / 1024.0;
        _frameTimes.Add(_ms > 0 ? (int)_ms : 0);
        _memoryMb.Add((int)mb);
        if (_frameTimes.Count > 60) _frameTimes.RemoveAt(0);
        if (_memoryMb.Count > 60) _memoryMb.RemoveAt(0);
        _lastTicks = (long)nowMs;

        UiTheme t = ThemeManager.Current;
        int col = 2;
        int row = 1;

        buffer.WriteText(col, row++, "dashboard", t.HeadingStyle);
        row++;

        buffer.WriteText(col, row, $"open for {_clock.Elapsed:hh\\:mm\\:ss}", t.AccentStyle);
        row += 2;

        if (row + 2 < buffer.Height)
        {
            buffer.WriteText(col, row++, $"memory: {mb:0} MB   (working set, this process)", t.TextStyle);
            row++;
        }

        if (row + 2 < buffer.Height)
        {
            buffer.WriteText(col, row++, $"last frame: {_ms:0.0} ms   (redraw interval while this page is open)", t.TextStyle);
            row++;
        }

        // Live chart — one value per frame, newest on the right. Only a few
        // bars so both charts fit on screen at every terminal size.
        const int Take = 5;
        if (row + 5 < buffer.Height && _frameTimes.Count > 1)
        {
            buffer.WriteText(col, row++, "frame time, last frames", t.HeadingStyle);
            var chart = new BarChart();
            int take = Math.Min(Take, _frameTimes.Count);
            for (int i = _frameTimes.Count - take; i < _frameTimes.Count; i++)
                chart.Add($"f{_frameTimes.Count - i}", _frameTimes[i]);
            row += chart.Render(buffer, col, row, t) + 1;
        }

        // Live memory chart — same data, different shape.
        if (row + 5 < buffer.Height && _memoryMb.Count > 1)
        {
            buffer.WriteText(col, row++, "memory, last frames", t.HeadingStyle);
            var chart = new BarChart();
            int take = Math.Min(Take, _memoryMb.Count);
            for (int i = _memoryMb.Count - take; i < _memoryMb.Count; i++)
                chart.Add($"m{_memoryMb.Count - i}", _memoryMb[i]);
            row += chart.Render(buffer, col, row, t) + 1;
        }

        _frame++;
        WriteHints(buffer, "q quit  Esc back");
    }
}
