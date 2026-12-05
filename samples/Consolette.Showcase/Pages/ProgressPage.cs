using System.Diagnostics;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Progress;
using Consolette.Theming;
using Consolette.Text;

namespace Consolette.Showcase;

/// <summary>
/// Live progress and status page. The bars fill, the spinners spin and the
/// status indicators cycle while the page is open — the app redraws it without
/// a key press (IsAnimated). Space pauses and resumes the animation.
/// </summary>
public sealed class ProgressPage : ShowcasePage
{
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly ProgressBar[] _bars;
    private readonly Spinner[] _spinners;
    private readonly StatusIndicator[] _statuses;
    private bool _paused;

    public ProgressPage()
    {
        _bars =
        [
            new ProgressBar().WithLabel("Downloading file").WithMax(100).WithShowPercentage(true),
            new ProgressBar().WithLabel("Installing packages").WithMax(50).WithShowPercentage(true),
            new ProgressBar().WithLabel("Building project").WithMax(100).WithShowPercentage(true),
        ];
        _spinners =
        [
            new Spinner().WithLabel("Processing data..."),
            new Spinner().WithLabel("Waiting for response..."),
        ];
        _statuses =
        [
            new StatusIndicator().WithMessage("Build completed successfully").WithLevel(StatusLevel.Success),
            new StatusIndicator().WithMessage("Tests still running...").WithLevel(StatusLevel.Info),
            new StatusIndicator().WithMessage("High memory usage detected").WithLevel(StatusLevel.Warning),
            new StatusIndicator().WithMessage("Connection failed").WithLevel(StatusLevel.Error),
        ];
    }

    public override string Name => "progress-live";
    public override string Title => "Progress, moving";
    public override string Description => "Moving progress bars, spinners, and status indicators";

    public override bool IsAnimated => !_paused;

    public override void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Spacebar)
        {
            _paused = !_paused;
            foreach (Spinner spinner in _spinners)
            {
                if (_paused) spinner.Stop(); else spinner.Start();
            }
        }
    }

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme theme = ThemeManager.Current;
        int y = 1;

        // Advance the animation. Bars loop; spinners are driven by a timer.
        if (!_paused)
        {
            double seconds = _clock.Elapsed.TotalSeconds;
            _bars[0].Progress = (seconds * 20) % 120;      // loops past max
            _bars[1].Progress = (seconds * 8) % 60;
            _bars[2].Progress = (seconds * 13) % 120;
        }
        foreach (Spinner spinner in _spinners)
        {
            if (!spinner.IsRunning) spinner.Start(120);
        }

        WriteHeading(buffer, 2, y, "Progress Bars");
        y += 2;
        foreach (ProgressBar bar in _bars)
        {
            if (y >= buffer.Height - 2) break;
            bar.Render(buffer, 2, y, Math.Min(60, buffer.Width - 4));
            y += 2;
        }
        y++;

        WriteHeading(buffer, 2, y, "Spinners");
        y += 2;
        foreach (Spinner spinner in _spinners)
        {
            if (y >= buffer.Height - 2) break;
            spinner.Render(buffer, 2, y, Math.Min(40, buffer.Width - 4));
            y += 2;
        }
        y++;

        WriteHeading(buffer, 2, y, "Status Indicators");
        y += 2;
        foreach (StatusIndicator status in _statuses)
        {
            if (y >= buffer.Height - 2) break;
            status.Render(buffer, 2, y, Math.Min(60, buffer.Width - 4));
            y += 2;
        }

        if (_paused)
        {
            buffer.WriteText(2, buffer.Height - 2, "(paused)", theme.WarningStyle);
        }

        WriteHints(buffer, "Space pause  q quit  Esc back");
    }

    private static void WriteHeading(ScreenBuffer buffer, int x, int y, string text)
    {
        buffer.WriteText(x, y, text, UiStyle.Plain.WithForeground(ThemeManager.Current.Accent).WithBold(true));
    }
}