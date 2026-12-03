using System.Reflection;
using Consolette.Progress;
using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>Progress bars: one example per preset.</summary>
public static class ProgressExamples
{
    public static IReadOnlyList<Example> All
    {
        get
        {
            var all = new List<Example>(BuildStyleExamples());
            all.Add(RecordedRecording());
            return all;
        }
    }

    /// <summary>Records the bar at 0%, 25%, 50%, 75% and 100% — the frames a
    /// UI.Progress bar shows as work advances.</summary>
    private static Example RecordedRecording() => new()
    {
        Component = "Progress",
        Name = "Recording",
        Description = "A UI.Progress bar recorded at 0/25/50/75/100% — press Play.",
        Render = theme => CaptureFrames(theme)[^1],
        Frames = theme => CaptureFrames(theme),
        Code = """
            var bar = new ProgressBar().Style(ProgressBarStyles.Bold).WithLabel("Building").WithMax(100);
            bar.Progress = 64;
            UI.Print(bar);
            """,
    };

    private static IReadOnlyList<ScreenBuffer> CaptureFrames(UiTheme theme)
    {
        var frames = new List<ScreenBuffer>();
        foreach (int percent in new[] { 0, 25, 50, 75, 100 })
        {
            var buffer = ScreenBuffer.Create(56, 2);
            var bar = new ProgressBar().Style(ProgressBarStyles.Bold).WithLabel("Building").WithMax(100);
            bar.Progress = percent;
            bar.Render(buffer, 0, 0, 56);
            frames.Add(buffer);
        }
        return frames;
    }
    private static List<Example> BuildStyleExamples()
    {
        var examples = new List<Example>();
        foreach (PropertyInfo property in typeof(ProgressBarStyles).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (property.PropertyType != typeof(ProgressBarStyle) || property.Name == "All") continue;
            ProgressBarStyle style = (ProgressBarStyle)property.GetValue(null)!;
            string name = property.Name;
            examples.Add(new()
            {
                Component = "Progress",
                Name = name,
                Description = $"ProgressBarStyles.{name}",
                Build = _ =>
                {
                    var bar = new ProgressBar()
                        .Style(style)
                        .WithLabel("Deploying")
                        .WithMax(100);
                    bar.Progress = 64;
                    return bar;
                },
                Code = $$"""
                    var bar = new ProgressBar()
                        .Style(ProgressBarStyles.{{name}})
                        .WithLabel("Deploying")
                        .WithMax(100);
                    bar.Progress = 64;
                    UI.Print(bar);
                    """,
            });
        }
        return examples;
    }

}

/// <summary>Spinners: one example per preset, each showing a different frame.</summary>
public static class SpinnerExamples
{
    public static IReadOnlyList<Example> All
    {
        get
        {
            var all = new List<Example>(BuildStyleExamples());
            all.Add(RecordedSpin());
            return all;
        }
    }

    /// <summary>Records every frame of the DotCycle spinner — press Play to
    /// watch it spin. Spinner.ShowFrame(i) makes the frames deterministic.</summary>
    private static Example RecordedSpin() => new()
    {
        Component = "Spinner",
        Name = "Recording",
        Description = "Every frame of the Dots spinner — press Play.",
        Render = theme => CaptureSpinFrames(theme)[0],
        Frames = theme => CaptureSpinFrames(theme),
        Code = """
            var spinner = new Spinner().Style(SpinnerStyles.Dots).WithLabel("Deploying");
            UI.Print(spinner);
            """,
    };

    private static IReadOnlyList<ScreenBuffer> CaptureSpinFrames(UiTheme theme)
    {
        var frames = new List<ScreenBuffer>();
        var spinner = new Spinner().Style(SpinnerStyles.Dots).WithLabel("Deploying");
        int count = spinner.CurrentFrameCount;
        for (int i = 0; i < count; i++)
        {
            var buffer = ScreenBuffer.Create(40, 2);
            spinner.ShowFrame(i).Render(buffer, 0, 0, 40);
            frames.Add(buffer);
        }
        return frames;
    }
    private static List<Example> BuildStyleExamples()
    {
        var examples = new List<Example>();
        foreach (PropertyInfo property in typeof(SpinnerStyles).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (property.PropertyType != typeof(SpinnerStyle) || property.Name == "All") continue;
            SpinnerStyle style = (SpinnerStyle)property.GetValue(null)!;
            string name = property.Name;
            examples.Add(new()
            {
                Component = "Spinner",
                Name = name,
                Description = $"SpinnerStyles.{name}",
                Build = _ => new Spinner().Style(style).WithLabel("Working"),
                Code = $$"""
                    var spinner = new Spinner().Style(SpinnerStyles.{{name}}).WithLabel("Working");
                    UI.Print(spinner);
                    """,
            });
        }
        return examples;
    }

}

/// <summary>Status indicators: one example per preset, with the success level.</summary>
public static class StatusExamples
{
    public static IReadOnlyList<Example> All { get; } = BuildStyleExamples();

    private static List<Example> BuildStyleExamples()
    {
        var examples = new List<Example>();
        foreach (PropertyInfo property in typeof(StatusStyles).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (property.PropertyType != typeof(StatusStyle) || property.Name == "All") continue;
            StatusStyle style = (StatusStyle)property.GetValue(null)!;
            string name = property.Name;
            examples.Add(new()
            {
                Component = "Status",
                Name = name,
                Description = $"StatusStyles.{name}",
                Build = _ => new StatusIndicator()
                    .WithStyle(style)
                    .WithMessage("Deployment complete")
                    .WithLevel(StatusLevel.Success),
                Code = $$"""
                    UI.Print(new StatusIndicator()
                        .WithStyle(StatusStyles.{{name}})
                        .WithMessage("Deployment complete")
                        .WithLevel(StatusLevel.Success));
                    """,
            });
        }
        return examples;
    }

}