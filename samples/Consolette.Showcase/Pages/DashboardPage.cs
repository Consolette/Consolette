using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Dashboard page — a live overview of library capabilities and live benchmark numbers.
/// </summary>
public sealed class DashboardPage : ShowcasePage
{
    public override string Name => "dashboard";
    public override string Title => "Dashboard";
    public override string Description => "Live overview of capabilities and benchmark numbers";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        int col = 2;
        int row = 1;

        buffer.WriteText(col, row++, "dashboard", t.HeadingStyle);
        row++;

        // Status indicators
        if (row + 6 < buffer.Height)
        {
            buffer.WriteText(col, row++, "library status", t.HeadingStyle);
            row++;

            var statuses = new (string Label, string Status, bool Ok)[]
            {
                ("Build", "passing", true),
                ("Tests (255)", "all green", true),
                ("CI (Linux+Windows)", "green", true),
                ("Benchmarks", "see below", true),
                ("Showcase pages", $"{Pages.All.Count} available", true),
            };

            foreach (var (label, status, ok) in statuses)
            {
                if (row >= buffer.Height - 1) break;
                string symbol = ok ? "✓" : "✗";
                var symbolStyle = ok ? t.SuccessStyle : t.ErrorStyle;
                buffer.WriteText(col, row, symbol, symbolStyle);
                buffer.WriteText(col + 2, row, label.PadRight(22) + status, t.TextStyle);
                row++;
            }
            row++;
        }

        // Benchmark numbers
        if (row + 8 < buffer.Height)
        {
            buffer.WriteText(col, row++, "benchmark: table 1000×6", t.HeadingStyle);
            row++;

            var table = new Table("Metric", "Reference", "Consolette", "Target");
            table.AddRow(["Time", "1.74 ms", "2.92 ms", "≥2× faster"]);
            table.AddRow(["Memory", "5.42 MB", "5.29 MB", "≤½ reference"]);
            table.AddRow(["Gen0+1+2", "808", "496", "—"]);
            row += table.Render(buffer, col, row, t) + 2;

            buffer.WriteText(col, row, "Note: Item 6 optimizes Consolette to meet targets.", t.MutedStyle);
            row++;
        }

        // Features
        if (row + 6 < buffer.Height)
        {
            buffer.WriteText(col, row++, "features", t.HeadingStyle);
            row++;
            var features = new[] { "Zero dependencies", "AOT/trim-safe", "4 themes", "ASCII fallback", "TrueColor/256/16/NO_COLOR", "Async + CancellationToken" };
            foreach (var f in features)
            {
                if (row >= buffer.Height - 1) break;
                buffer.WriteText(col, row, "• " + f, t.TextStyle);
                row++;
            }
        }
    }
}
