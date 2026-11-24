using Consolette.Progress;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// A small dashboard rendered with a given theme: heading, status lines, a
/// table, a progress bar and a bar chart. Used on the Themes page to show what
/// each theme actually looks like, with real components instead of swatches.
/// </summary>
public static class ThemeDashboard
{
    // <example:RenderDashboard>
    public static ScreenBuffer Render(UiTheme theme)
    {
        var buffer = ScreenBuffer.Create(64, 16);
        int row = 0;

        UiTheme previous = ThemeManager.Current;
        ThemeManager.Current = theme;
        try
        {
            // Heading + status lines.
            buffer.WriteText(0, row++, " Acme services", theme.HeadingStyle);

            buffer.WriteText(0, row, "  ", UiStyle.Plain);
            buffer.WriteText(0, row, " ✓ Deploy", theme.SuccessStyle);
            buffer.WriteText(11, row, " finished", theme.MutedStyle);
            row++;

            buffer.WriteText(0, row, "  ! Build", theme.WarningStyle);
            buffer.WriteText(9, row, " running", theme.MutedStyle);
            row++;

            buffer.WriteText(0, row, "  ✗ Payments", theme.ErrorStyle);
            buffer.WriteText(13, row, " failed", theme.MutedStyle);
            row++;
            row++; // blank

            // A small table.
            var table = new Table(["Service", "CPU", "State"])
                .AddRows([
                    ["api-1", "41.5", "ok"],
                    ["worker-1", "87.2", "warn"],
                ]);
            table.Render(buffer, 0, row, theme);
            row += 5;

            // A progress bar.
            var bar = new ProgressBar().Style(ProgressBarStyles.Bold).WithLabel("Deploying").WithMax(100);
            bar.Progress = 78;
            bar.Render(buffer, 0, row, 40);
            row++;

            // A bar chart.
            var chart = new BarChart().WithStyle(BarChartStyles.Default);
            chart.Add("eu", 12);
            chart.Add("us", 25);
            chart.Add("ap", 8);
            chart.Render(buffer, 0, row, theme);
        }
        finally
        {
            ThemeManager.Current = previous;
        }
        return buffer;
    }
    // </example:RenderDashboard>
}