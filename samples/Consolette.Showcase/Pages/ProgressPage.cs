using Consolette.Rendering;
using Consolette.Style;
using Consolette.Progress;
using Consolette.Theming;
using Consolette.Text;

namespace Consolette.Showcase;

public sealed class ProgressPage : ShowcasePage
{
    public override string Name => "progress";
    public override string Title => "Progress & Status";
    public override string Description => "Progress bars, spinners, and status indicators";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        int y = 1;
        
        WriteHeading(buffer, 2, y, "Progress Bars");
        y += 2;

        var progress1 = new ProgressBar()
            .WithLabel("Downloading file")
            .WithMax(100)
            .WithShowPercentage(true);
        progress1.Progress = 67;
        progress1.Render(buffer, 2, y, 60);
        y += 2;

        var progress2 = new ProgressBar()
            .WithLabel("Installing packages")
            .WithMax(50)
            .WithShowPercentage(true);
        progress2.Progress = 23;
        progress2.Render(buffer, 2, y, 60);
        y += 3;

        WriteHeading(buffer, 2, y, "Spinners");
        y += 2;

        var spinner1 = new Spinner()
            .WithLabel("Processing data...");
        spinner1.Render(buffer, 2, y, 40);
        y += 2;

        var spinner2 = new Spinner()
            .WithLabel("Waiting for response...");
        spinner2.Render(buffer, 2, y, 40);
        y += 3;

        WriteHeading(buffer, 2, y, "Status Indicators");
        y += 2;

        var status1 = new StatusIndicator()
            .WithMessage("Build completed successfully")
            .WithLevel(StatusLevel.Success);
        status1.Render(buffer, 2, y, 60);
        y += 2;

        var status2 = new StatusIndicator()
            .WithMessage("Tests still running...")
            .WithLevel(StatusLevel.Info);
        status2.Render(buffer, 2, y, 60);
        y += 2;

        var status3 = new StatusIndicator()
            .WithMessage("High memory usage detected")
            .WithLevel(StatusLevel.Warning);
        status3.Render(buffer, 2, y, 60);
        y += 2;

        var status4 = new StatusIndicator()
            .WithMessage("Connection failed")
            .WithLevel(StatusLevel.Error);
        status4.Render(buffer, 2, y, 60);
    }

    private static void WriteHeading(ScreenBuffer buffer, int x, int y, string text)
    {
        buffer.WriteText(x, y, text, UiStyle.Plain.WithForeground(ThemeManager.Current.Accent).WithBold(true));
    }
}