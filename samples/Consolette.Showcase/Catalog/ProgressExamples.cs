namespace Consolette.Showcase.Catalog;

/// <summary>Progress bars.</summary>
public static class ProgressExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Progress", "While work runs", "The bar moves with every Advance and leaves one line when the work is done.",
            () => new ProgressBar("Downloading", 60),
            code: """
                UI.Progress("Downloading", 100, task =>
                {
                    for (int i = 0; i < 100; i++)
                    {
                        Thread.Sleep(20); // your work
                        task.Advance();
                    }
                });
                """) with { Steps = _ => [.. new[] { 0, 10, 25, 45, 60, 80, 100 }.Select(p => new ProgressBar("Downloading", p))] },
        Example.Of("Progress", "Several bars", "Bars below each other, each in the color that fits.",
            () => new Stack(
                new ProgressBar("Tests   ", 100).Style(ProgressBarStyles.Success),
                new ProgressBar("Package ", 64),
                new ProgressBar("Upload  ", 12).Style(ProgressBarStyles.Error))),
        Example.Of("Progress", "Your own look", "Start from a preset and change what you want.",
            () => new ProgressBar("Upload", 45).Style(ProgressBarStyles.Line with { Tip = "►", Tone = Tone.Info })),
        .. Presets.Examples<ProgressBarStyle>("Progress", typeof(ProgressBarStyles), style => new ProgressBar("Deploying", 64).Style(style)),
    ];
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
            Build = _ => new Spinner("Loading").Style(p.Style),
            Steps = _ => [.. Enumerable.Range(0, p.Style.Frames.Length).Select(i => new Spinner("Loading").Style(p.Style).ShowFrame(i))],
            Code = $"new Spinner(\"Loading\").Style(SpinnerStyles.{p.Name}).Print();",
        }),
    ];
}

/// <summary>Status lines.</summary>
public static class StatusExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        .. Presets.Examples<StatusStyle>("Status", typeof(StatusStyles),
            style => new Stack(
                new StatusIndicator().Style(style).Success("Deployed"),
                new StatusIndicator().Style(style).Info("Traffic moves to the new version"),
                new StatusIndicator().Style(style).Warning("One server is slow"),
                new StatusIndicator().Style(style).Error("worker-2 does not answer"))),
    ];
}
