using System.Text;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Renders the three batch-2 design directions into a 100x30 screen buffer
/// so they can be captured with freeze and compared side by side.
/// Direction is selected with --direction a|b|c.
/// </summary>
public static class DesignPreview
{
    public static int Run(string[] args)
    {
        string direction = Environment.GetEnvironmentVariable("DESIGN_DIRECTION")
            ?? (args.Length > 0 && !args[0].StartsWith('-') ? args[0] : "a");
        int width = 100, height = 30;
        (width, height) = TerminalDetection.GetSize();

        var buffer = ScreenBuffer.Create(width, height);
        switch (direction)
        {
            case "a": DirectionA.Render(buffer, width, height); break;
            case "b": DirectionB.Render(buffer, width, height); break;
            case "c": DirectionC.Render(buffer, width, height); break;
            default:
                Console.Error.WriteLine($"unknown direction '{direction}'");
                return 2;
        }

        var diff = new FrameDiff();
        var blank = ScreenBuffer.Create(width, height);

        if (!TerminalDetection.IsOutputInteractive())
        {
            // Redirected output: plain text, no escape codes, no color.
            var terminal = new TestTerminal(width, height);
            var plainDiff = new FrameDiff();
            plainDiff.Compute(ScreenBuffer.Create(width, height), buffer, ColorMode.None);
            terminal.Write(plainDiff.Bytes);
            foreach (string line in terminal.GetRows())
            {
                string trimmed = line.TrimEnd();
                if (trimmed.Length > 0)
                {
                    Console.Out.WriteLine(trimmed);
                }
            }

            return 0;
        }

        var output = new StreamTerminalOutput(Console.OpenStandardOutput());
        diff.Compute(blank, buffer, TerminalDetection.DetectColorMode(true));
        output.Write(diff.Bytes);
        output.Flush();
        return 0;
    }
}

/// <summary>
/// Direction A — "Airy": no boxes at all. Space, alignment and a single
/// hairline separator. Information density through typography, not lines.
/// </summary>
internal static class DirectionA
{
    public static void Render(ScreenBuffer b, int w, int h)
    {
        UiTheme t = UiThemes.Aurora;
        int col = 2;
        int row = 1;

        b.WriteText(col, row++, "deployments", t.HeadingStyle);
        row++;

        // Header row: muted small caps, aligned columns
        b.WriteText(col, row, "SERVICE", t.MutedStyle);
        b.WriteText(col + 16, row, "STATUS", t.MutedStyle);
        b.WriteText(col + 30, row, "VERSION", t.MutedStyle);
        b.WriteText(col + 46, row, "UPTIME", t.MutedStyle);
        row++;
        b.WriteText(col, row, new string('-', 54), t.MutedStyle);
        row++;

        (string svc, UiColor status, string ver, string up)[] data =
        [
            ("api-gateway", t.Success, "2.14.0", "14d 3h"),
            ("worker-pool", t.Success, "2.14.0", "14d 3h"),
            ("legacy-sync", t.Warning, "1.9.2", "2d 11h"),
            ("metrics-agent", t.Error, "0.4.1", "down"),
        ];

        foreach (var (svc, status, ver, up) in data)
        {
            b.WriteText(col, row, svc, t.TextStyle);
            b.WriteText(col + 16, row, "●", UiStyle.Plain.WithForeground(status));
            b.WriteText(col + 18, row, status.Equals(t.Success) ? "running" : status.Equals(t.Warning) ? "degraded" : "stopped",
                UiStyle.Plain.WithForeground(status));
            b.WriteText(col + 30, row, ver, t.MutedStyle);
            b.WriteText(col + 46, row, up, t.MutedStyle);
            row++;
        }

        row++;
        b.WriteText(col, row++, "progress", t.HeadingStyle);
        row++;
        DrawBar(b, col, row++, w, 0.72, t);
        b.WriteText(col, row, "uploading backup — 72%", t.MutedStyle);
    }

    internal static void DrawBar(ScreenBuffer b, int col, int row, int width, double percent, UiTheme t)
    {
        int barWidth = Math.Min(40, width - col - 20);
        int filled = (int)(barWidth * percent);
        b.WriteText(col, row, new string('█', filled), t.AccentStyle);
        b.WriteText(col + filled, row, new string('░', barWidth - filled), UiStyle.Plain.WithForeground(t.AccentDim).WithDim());
    }
}

/// <summary>
/// Direction B — "Framed": rounded boxes, clear structure, generous padding.
/// Boxes only where grouping matters; everything else floats.
/// </summary>
internal static class DirectionB
{
    public static void Render(ScreenBuffer b, int w, int h)
    {
        UiTheme t = UiThemes.Aurora;
        int col = 2;
        int row = 1;
        int boxWidth = Math.Min(64, w - col - 2);

        b.WriteText(col, row++, " deployments ", t.HeadingStyle);
        row++;

        // Rounded box around the table only
        DrawBoxTop(b, col, row, boxWidth, t);
        row++;
        DrawBoxRow(b, col, row++, boxWidth, "  SERVICE         STATUS      VERSION", t.MutedStyle, t);
        DrawBoxRow(b, col, row++, boxWidth, "  api-gateway     ● running   2.14.0", t.TextStyle, t);
        DrawBoxRow(b, col, row++, boxWidth, "  worker-pool     ● running   2.14.0", t.TextStyle, t);
        DrawBoxRow(b, col, row++, boxWidth, "  legacy-sync     ● degraded  1.9.2", t.TextStyle, t);
        DrawBoxBottom(b, col, row++, boxWidth, t);

        row++;
        b.WriteText(col, row++, " progress ", t.HeadingStyle);
        row++;
        DrawBoxTop(b, col, row, boxWidth, t);
        row++;
        DirectionA.DrawBar(b, col + 2, row++, boxWidth, 0.72, t);
        DrawBoxRow(b, col, row++, boxWidth, "  uploading backup — 72%", t.MutedStyle, t);
        DrawBoxBottom(b, col, row++, boxWidth, t);
    }

    private static void DrawBoxTop(ScreenBuffer b, int col, int row, int width, UiTheme t) =>
        b.WriteText(col, row, t.Glyphs.TopLeft + new string(t.Glyphs.Horizontal[0], width - 2) + t.Glyphs.TopRight, t.MutedStyle);

    private static void DrawBoxBottom(ScreenBuffer b, int col, int row, int width, UiTheme t) =>
        b.WriteText(col, row, t.Glyphs.BottomLeft + new string(t.Glyphs.Horizontal[0], width - 2) + t.Glyphs.BottomRight, t.MutedStyle);

    private static void DrawBoxRow(ScreenBuffer b, int col, int row, int width, string content, UiStyle style, UiTheme t)
    {
        b.WriteText(col, row, t.Glyphs.Vertical, t.MutedStyle);
        b.WriteText(col + 1, row, content.PadRight(width - 2), style);
        b.WriteText(col + width - 1, row, t.Glyphs.Vertical, t.MutedStyle);
    }
}

/// <summary>
/// Direction C — "Bold accent": heavy left accent bars, strong hierarchy,
/// color as structure. No boxes; the accent bar carries the grouping.
/// </summary>
internal static class DirectionC
{
    public static void Render(ScreenBuffer b, int w, int h)
    {
        UiTheme t = UiThemes.Ember;
        int col = 2;
        int row = 1;

        b.WriteText(col, row++, " deployments ", UiStyle.Plain.WithForeground(t.Accent).WithBold().WithBackground(UiColor.Rgb(40, 26, 12)));
        row++;

        (string svc, UiColor status, string ver, string up)[] data =
        [
            ("api-gateway", t.Success, "2.14.0", "14d 3h"),
            ("worker-pool", t.Success, "2.14.0", "14d 3h"),
            ("legacy-sync", t.Warning, "1.9.2", "2d 11h"),
            ("metrics-agent", t.Error, "0.4.1", "down"),
        ];

        foreach (var (svc, status, ver, up) in data)
        {
            // Accent bar on the left of each row group
            b.WriteText(col, row, "▌", UiStyle.Plain.WithForeground(status));
            b.WriteText(col + 2, row, svc, t.TextStyle.WithBold());
            b.WriteText(col + 20, row, ver, t.MutedStyle);
            b.WriteText(col + 32, row, up, t.MutedStyle);
            b.WriteText(col + 46, row, status.Equals(t.Success) ? "running" : status.Equals(t.Warning) ? "degraded" : "stopped",
                UiStyle.Plain.WithForeground(status).WithBold());
            row++;
        }

        row++;
        b.WriteText(col, row++, " progress ", UiStyle.Plain.WithForeground(t.Accent).WithBold().WithBackground(UiColor.Rgb(40, 26, 12)));
        row++;
        b.WriteText(col, row, "▌", UiStyle.Plain.WithForeground(t.Accent));
        DirectionA.DrawBar(b, col + 2, row, w, 0.72, t);
        row++;
        b.WriteText(col + 2, row, "uploading backup — 72%", t.MutedStyle);
    }
}