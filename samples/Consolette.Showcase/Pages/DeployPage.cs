using System.Diagnostics;

namespace Consolette.Showcase;

/// <summary>What a program can show while it works: steps, several bars and a log. Nothing is really sent anywhere.</summary>
public sealed class DeployPage : ShowcasePage
{
    private const double Total = 16;

    // When a part starts and ends, in seconds.
    private static readonly (string Name, int Step, double From, double To)[] Work =
    [
        ("Shop", 0, 0, 3.5), ("Payments", 0, 0.5, 5), ("Search", 0, 0.2, 2.8),
        ("Unit tests", 1, 5, 8), ("Browser tests", 1, 5, 10),
        ("Images", 2, 10, 12.5), ("New version", 3, 12.5, 15),
    ];

    private static readonly string[] StepNames = ["Build", "Test", "Upload", "Switch over"];

    private readonly Stopwatch _clock = new();

    public override string Name => "live-demo";
    public override string Title => "Deployment";
    public override string Description => "Steps, several progress bars and a log, all at the same time.";

    private double Time => _clock.Elapsed.TotalSeconds;

    public override bool IsAnimated => _clock.IsRunning && Time < Total;

    public override void HandleKey(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.R || (key.Key == ConsoleKey.Spacebar && Time >= Total)) _clock.Restart();
        else if (key.Key != ConsoleKey.Spacebar) return;
        else if (_clock.IsRunning) _clock.Stop();
        else _clock.Start();
    }

    public override UiComponent Draw(int width, int height)
    {
        if (_clock.Elapsed == TimeSpan.Zero) _clock.Start();
        double time = Time;
        return new Split("head", "body", "foot").Style(SplitStyles.None)
            .Area("head", head => head.Size(1))
            .Area("foot", foot => foot.Size(1))
            .Show("head", UI.Line().Accent("Deployment of shop 2.4").Muted("  nothing is really sent, this is only a show").Shorten().Pad(1))
            .Show("body", new Place(Body(width - 2, height - 2, time)).Pad(1, 1, 1, 0))
            .Show("foot", Keys(width, ("Esc", "back"), ("Space", time >= Total ? "again" : _clock.IsRunning ? "pause" : "go on"), ("r", "restart"), ("t", "theme"), (":", "go to"), ("q", "quit")))
            .Height(height);
    }

    public override UiComponent Preview(int width, int height) => Body(width, height + 1, 8.6);

    private static Stack Body(int width, int height, double time)
    {
        int now = time >= Total ? StepNames.Length : Work.Where(w => w.From <= time).Max(w => w.Step);
        var steps = new Steps(StepNames).Style(width >= 64 ? StepsStyles.Line : StepsStyles.Dots);
        steps = now == StepNames.Length ? steps.Done() : steps.Current(now);

        int names = Work.Max(w => w.Name.Length);
        var bars = new Stack();
        foreach (var work in Work)
        {
            double done = Math.Clamp((time - work.From) / (work.To - work.From), 0, 1);
            string mark = done >= 1 ? "✓ " : done > 0 ? "● " : "○ ";
            bars.Add(new ProgressBar(mark + work.Name.PadRight(names), done * 100)
                .Style(done >= 1 ? ProgressBarStyles.Success : done > 0 ? ProgressBarStyles.Gradient : ProgressBarStyles.Quiet));
        }

        var page = new Stack(steps, "", bars.InPane("Work").Expand());
        int free = height - 1 - page.Measure(width).Height;
        if (time >= Total) return page.Add(UI.Line().Success("✓ Version 2.4 is online.").Muted("  7 parts in 16 seconds").InPane("Done", PaneStyles.Heavy).Expand());
        return free >= 4 ? page.Add(Log(time, free - 2).InPane("Log").Expand()) : page;
    }

    private static Stack Log(double time, int rows)
    {
        var lines = Work
            .SelectMany(w => new[] { (At: w.From, Text: UI.Line().Muted($"{w.From,5:0.0} s  ").Text(w.Name + " started")),
                                     (At: w.To, Text: UI.Line().Muted($"{w.To,5:0.0} s  ").Success(w.Name + " is ready")) })
            .Where(l => l.At <= time).OrderBy(l => l.At).Select(l => (UiComponent)l.Text.Shorten());
        UiComponent[] shown = [.. lines.TakeLast(rows)];
        return new Stack([.. shown, .. Enumerable.Repeat<UiComponent>("", rows - shown.Length)]);
    }
}
