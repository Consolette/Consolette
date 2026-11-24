using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Live demo page — a counter and a progress bar that keep moving while the
/// page is open. Space pauses and resumes. The demo runs until the user
/// presses Esc (or q to quit the whole app).
/// </summary>
public sealed class LiveDemoPage : ShowcasePage
{
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private long _counter;
    private bool _paused;
    private TimeSpan _pausedAt;

    public override string Name => "live-demo";
    public override string Title => "Live demo";
    public override string Description => "A live-updating display that proves frame diffing works.";

    public override bool IsAnimated => !_paused;

    public override void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Spacebar)
        {
            if (_paused)
            {
                _paused = false;
                _clock.Start();
            }
            else
            {
                _paused = true;
                _pausedAt = _clock.Elapsed;
                _clock.Stop();
            }
        }
    }

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        int col = 2;
        int row = 1;

        buffer.WriteText(col, row++, Title, t.HeadingStyle);
        row++;
        buffer.WriteText(col, row++, Description, t.MutedStyle);
        row++;

        if (!_paused && !_clock.IsRunning)
        {
            _clock.Start();
        }

        TimeSpan elapsed = _paused ? _pausedAt : _clock.Elapsed;
        _counter = (long)(elapsed.TotalSeconds * 10);

        if (row < buffer.Height - 1)
        {
            buffer.WriteText(col, row, $"Counter: {_counter}", t.AccentStyle.WithBold(true));
            row += 2;
        }

        // A progress bar that loops, proving frames keep moving.
        if (row < buffer.Height - 1)
        {
            int barWidth = Math.Min(60, Math.Max(10, width - col - 2));
            int progress = (int)((elapsed.TotalSeconds * 15) % (barWidth + 10));
            string bar = new string('█', Math.Min(progress, barWidth)) + new string('░', Math.Max(0, barWidth - Math.Min(progress, barWidth)));
            buffer.WriteText(col, row, bar, t.SuccessStyle);
            row += 2;
        }

        if (row < buffer.Height - 1)
        {
            buffer.WriteText(col, row, _paused ? "(paused — Space resumes)" : "running — Space pauses", t.MutedStyle);
            row++;
        }

        WriteHints(buffer, "Space pause  q quit  Esc back");
    }
}