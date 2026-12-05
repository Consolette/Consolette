using Consolette.Progress;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>Progress bars.</summary>
public static class ProgressExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Progress", Name = "While work runs",
            Description = "The bar moves with every Advance and leaves one line when the work is done.",
            Build = _ => Bar(ProgressBarStyles.Default, "Downloading", 60),
            Steps = _ => [.. new[] { 0, 10, 25, 45, 60, 80, 100 }.Select(p => Bar(ProgressBarStyles.Default, "Downloading", p))],
            Code = """
                UI.Progress("Downloading", 100, task =>
                {
                    for (int i = 0; i < 100; i++)
                    {
                        Thread.Sleep(20); // your work
                        task.Advance();
                    }
                });
                """,
        },
        new()
        {
            Component = "Progress", Name = "Several bars",
            Description = "Bars below each other, each in the color that fits.",
            Build = _ => new Stack(
                Bar(ProgressBarStyles.Success, "Tests   ", 100),
                Bar(ProgressBarStyles.Default, "Package ", 64),
                Bar(ProgressBarStyles.Error, "Upload  ", 12)),
            Code = """
                new ProgressBar { Progress = 100 }.WithLabel("Tests   ").Style(ProgressBarStyles.Success).Print();
                new ProgressBar { Progress = 64 }.WithLabel("Package ").Print();
                new ProgressBar { Progress = 12 }.WithLabel("Upload  ").Style(ProgressBarStyles.Error).Print();
                """,
        },
        .. Presets.Of<ProgressBarStyle>(typeof(ProgressBarStyles)).Select(p => new Example
        {
            Component = "Progress", Name = p.Name,
            Description = $"ProgressBarStyles.{p.Name}",
            Build = _ => Bar(p.Style, "Deploying", 64),
            Code = $$"""
                new ProgressBar { Progress = 64 }.WithLabel("Deploying").Style(ProgressBarStyles.{{p.Name}}).Print();
                """,
        }),
    ];

    private static ProgressBar Bar(ProgressBarStyle style, string label, double percent) =>
        new ProgressBar { Progress = percent }.WithLabel(label).Style(style);
}

/// <summary>Spinners: every preset moves on the website and in the showcase.</summary>
public static class SpinnerExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        .. Presets.Of<SpinnerStyle>(typeof(SpinnerStyles)).Select(p => new Example
        {
            Component = "Spinner", Name = p.Name,
            Description = $"SpinnerStyles.{p.Name}",
            Build = _ => Spinner(p.Style, 0),
            Steps = _ => [.. Enumerable.Range(0, Spinner(p.Style, 0).CurrentFrameCount).Select(i => Spinner(p.Style, i))],
            Code = $$"""
                new Spinner().WithLabel("Loading").Style(SpinnerStyles.{{p.Name}}).Print();
                """,
        }),
    ];

    private static Spinner Spinner(SpinnerStyle style, int frame) => new Spinner().WithLabel("Loading").Style(style).ShowFrame(frame);
}

/// <summary>Status lines.</summary>
public static class StatusExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        .. Presets.Of<StatusStyle>(typeof(StatusStyles)).Select(p => new Example
        {
            Component = "Status", Name = p.Name,
            Description = $"StatusStyles.{p.Name}, at all four levels.",
            Build = _ => new Stack(
                Status(p.Style, "Deployed", StatusLevel.Success),
                Status(p.Style, "Traffic moves to the new version", StatusLevel.Info),
                Status(p.Style, "One server is slow", StatusLevel.Warning),
                Status(p.Style, "worker-2 does not answer", StatusLevel.Error)),
            Code = $$"""
                var status = new StatusIndicator().Style(StatusStyles.{{p.Name}});
                status.WithLevel(StatusLevel.Success).Print("Deployed");
                status.WithLevel(StatusLevel.Info).Print("Traffic moves to the new version");
                status.WithLevel(StatusLevel.Warning).Print("One server is slow");
                status.WithLevel(StatusLevel.Error).Print("worker-2 does not answer");
                """,
        }),
    ];

    private static StatusIndicator Status(StatusStyle style, string message, StatusLevel level) =>
        new StatusIndicator().WithStyle(style).WithMessage(message).WithLevel(level);
}
