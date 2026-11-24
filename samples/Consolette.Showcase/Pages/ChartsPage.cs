using Consolette;
using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase;

public sealed class ChartsPage : ShowcasePage
{
    public override string Name => "charts";
    public override string Title => "Charts";
    public override string Description => "Visualize data with bar charts and share-of-total charts.";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme theme = ThemeManager.Current;
        int row = 1;

        // Bar chart section
        if (row < buffer.Height)
        {
            buffer.WriteText(2, row++, Title, theme.HeadingStyle);
            row++;
            buffer.WriteText(2, row, Description, theme.MutedStyle);
            row++;
        }

        if (row < buffer.Height)
        {
            buffer.WriteText(2, row++, "bar chart", theme.AccentStyle.WithBold());
            buffer.WriteText(2, row++, "Horizontal bars scaled to the maximum value. Use for comparing quantities.", theme.MutedStyle);

            var chart = new BarChart()
                .Add("Chrome", 68.5, theme.Accent)
                .Add("Safari", 18.2, theme.Success)
                .Add("Edge", 5.4, theme.Warning)
                .Add("Firefox", 3.1, theme.AccentDim)
                .Add("Other", 4.8, theme.Muted);

            row += 1;
            row += chart.Render(buffer, column: 2, row: row, theme);
            row += 2;
        }

        // Share chart section
        if (row < buffer.Height)
        {
            buffer.WriteText(2, row++, "share of total", theme.AccentStyle.WithBold());
            buffer.WriteText(2, row++, "Each bar shows its proportion of the total. Use for breakdowns and distributions.", theme.MutedStyle);

            var chart = new ShareChart()
                .Add("Storage", 450, theme.Accent)
                .Add("Compute", 320, theme.Success)
                .Add("Network", 180, theme.Warning)
                .Add("Backup", 50, theme.Muted);

            row += 1;
            row += chart.Render(buffer, column: 2, row: row, theme);
            row += 2;
        }

        // Code section
        if (row < buffer.Height - 2)
        {
            buffer.WriteText(2, row++, "code", theme.AccentStyle.WithBold());
            buffer.WriteText(2, row++, "Create a chart, add data, and render it into a buffer.", theme.MutedStyle);

            string code = """
                var chart = new BarChart()
                    .Add("Chrome", 68.5, theme.Accent)
                    .Add("Safari", 18.2, theme.Success);
                chart.Render(buffer, column: 2, row: 5, theme);
                """;

            int width = Math.Min(60, buffer.Width - 4);
            foreach (string line in code.Split('\n'))
            {
                if (row >= buffer.Height)
                    break;

                string clipped = line.Length > width ? line[..width] + "…" : line;
                buffer.WriteText(2, row++, clipped, theme.TextStyle);
            }
        }

        WriteHints(buffer, "q quit  Esc back");
    }
}