using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>Base class for how-to pages that show code + output.</summary>
public abstract class HowToPageBase : ShowcasePage
{
    public abstract string Category { get; }

    protected static void WriteHeading(ScreenBuffer buffer, int col, int row, string text)
    {
        var t = ThemeManager.Current;
        buffer.WriteText(col, row, text, t.HeadingStyle);
    }

    protected static void WriteCode(ScreenBuffer buffer, int col, int row, string code)
    {
        var t = ThemeManager.Current;
        // Write code block with muted background
        int maxLen = Math.Min(code.Length, buffer.Width - col - 2);
        buffer.WriteText(col, row, code[..maxLen], t.MutedStyle);
    }

    protected static int WriteCodeBlock(ScreenBuffer buffer, int col, ref int row, string code, int maxHeight)
    {
        var t = ThemeManager.Current;
        int linesWritten = 0;
        foreach (var line in code.Split('\n'))
        {
            if (row >= buffer.Height - 1 || linesWritten >= maxHeight) break;
            WriteCode(buffer, col, row, line.TrimEnd());
            row++;
            linesWritten++;
        }
        return linesWritten;
    }

    /// <summary>Every how-to page ends with the standard key hints.</summary>
    protected static void WriteHints(ScreenBuffer buffer)
    {
        var t = ThemeManager.Current;
        string hints = "q quit  Esc back";
        if (hints.Length > buffer.Width - 2) hints = hints[..(buffer.Width - 2)];
        buffer.WriteText(1, buffer.Height - 1, hints, t.MutedStyle.WithDim());
    }
}

public sealed class HowToTablePage : HowToPageBase
{
    public override string Name => "howto-table";
    public override string Title => "How to: Tables";
    public override string Description => "Create tables with headers, rows and styling";
    public override string Category => "tables";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        var t = ThemeManager.Current;
        int col = 2, row = 1;
        WriteHeading(buffer, col, row++, Title);
        row++;

        WriteHeading(buffer, col, row++, "code");
        row = WriteCodeBlock(buffer, col, ref row, """
            var table = new Table("Name", "Status");
            table.AddRow(["api-gateway", "running"]);
            table.AddRow(["worker", "stopped"]);
            table.Render(buffer, 2, y, theme);
            """, 8) + row;

        row++;
        WriteHeading(buffer, col, row++, "output");
        row++;
        var demo = new Table("Name", "Status");
        demo.AddRow(["api-gateway", "running"]);
        demo.AddRow(["worker", "stopped"]);
        row += demo.Render(buffer, col, row, t);

        WriteHints(buffer);    }
}

public sealed class HowToPromptPage : HowToPageBase
{
    public override string Name => "howto-prompt";
    public override string Title => "How to: Prompts";
    public override string Description => "Ask text, confirm yes/no, select from list";
    public override string Category => "prompts";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        var t = ThemeManager.Current;
        int col = 2, row = 1;
        WriteHeading(buffer, col, row++, Title);
        row++;

        WriteHeading(buffer, col, row++, "code");
        row = WriteCodeBlock(buffer, col, ref row, """
            // Simple API
            string? name = await UI.AskAsync("What is your name?");
            bool ok = await UI.ConfirmAsync("Continue?");
            
            // Or use controls directly
            var box = new TextBox { Label = "Email", Width = 40 };
            var confirm = new Confirm("Save?");
            """, 10) + row;

        row++;
        WriteHeading(buffer, col, row++, "interactive demo");
        row++;
        buffer.WriteText(col, row, "Use the 'input' page for interactive demos.", t.MutedStyle);

        WriteHints(buffer);    }
}

public sealed class HowToProgressPage : HowToPageBase
{
    public override string Name => "howto-progress";
    public override string Title => "How to: Progress";
    public override string Description => "Progress bars, spinners and status messages";
    public override string Category => "progress";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        var t = ThemeManager.Current;
        int col = 2, row = 1;
        WriteHeading(buffer, col, row++, Title);
        row++;

        WriteHeading(buffer, col, row++, "code");
        row = WriteCodeBlock(buffer, col, ref row, """
            // Simple API
            await using var progress = await UI.Progress("Processing", total: 100);
            for (int i = 0; i < 100; i++) {
                progress.Advance();
                await Task.Delay(50);
            }
            
            // Or use controls directly
            var bar = new ProgressBar("Building", max: 100);
            var spinner = new Spinner().WithLabel("Loading...");
            """, 12) + row;

        row++;
        WriteHeading(buffer, col, row++, "output");
        row++;
        buffer.WriteText(col, row, "See the 'progress' page for live demos.", t.MutedStyle);

        WriteHints(buffer);    }
}

public sealed class HowToLivePage : HowToPageBase
{
    public override string Name => "howto-live";
    public override string Title => "How to: Live Screens";
    public override string Description => "Real-time updating displays with LiveDisplay";
    public override string Category => "live";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        var t = ThemeManager.Current;
        int col = 2, row = 1;
        WriteHeading(buffer, col, row++, Title);
        row++;

        WriteHeading(buffer, col, row++, "code");
        row = WriteCodeBlock(buffer, col, ref row, """
            using var session = TerminalSession.Begin();
            var display = new LiveDisplay(output, width, height, minHeight);
            
            await display.StartAsync(async ctx => {
                ctx.Buffer.WriteText(0, 0, "Live update!", theme.Accent);
                await Task.Delay(16, ctx.CancellationToken);
            }, cts.Token);
            
            // ... later
            await display.StopAsync();
            """, 12) + row;

        row++;
        WriteHeading(buffer, col, row++, "output");
        row++;
        buffer.WriteText(col, row, "See the 'live-demo' page for a running example.", t.MutedStyle);

        WriteHints(buffer);    }
}

public sealed class HowToChartPage : HowToPageBase
{
    public override string Name => "howto-chart";
    public override string Title => "How to: Charts";
    public override string Description => "Bar charts and share/pie charts";
    public override string Category => "charts";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        var t = ThemeManager.Current;
        int col = 2, row = 1;
        WriteHeading(buffer, col, row++, Title);
        row++;

        WriteHeading(buffer, col, row++, "code");
        row = WriteCodeBlock(buffer, col, ref row, """
            var bar = new BarChart();
            bar.AddData("Mon", 45);
            bar.AddData("Tue", 72);
            bar.Render(buffer, 2, y, width, theme);
            
            var share = new ShareChart();
            share.AddSlice("Chrome", 65);
            share.AddSlice("Firefox", 20);
            share.Render(buffer, 2, y, width, theme);
            """, 12) + row;

        row++;
        WriteHeading(buffer, col, row++, "output");
        row++;
        buffer.WriteText(col, row, "See the 'charts' page for live examples.", t.MutedStyle);

        WriteHints(buffer);    }
}

public sealed class HowToThemePage : HowToPageBase
{
    public override string Name => "howto-theme";
    public override string Title => "How to: Themes";
    public override string Description => "Switch themes, create custom palettes";
    public override string Category => "theming";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        var t = ThemeManager.Current;
        int col = 2, row = 1;
        WriteHeading(buffer, col, row++, Title);
        row++;

        WriteHeading(buffer, col, row++, "code");
        row = WriteCodeBlock(buffer, col, ref row, """
            // Switch built-in theme
            ThemeManager.Use(UiThemes.Ember);
            
            // Or create a custom theme
            var custom = new UiTheme {
                Name = "My Theme",
                Accent = UiColor.FromHex("#FF6B35"),
                Success = UiColor.FromHex("#2ECC71"),
                // ...
            };
            ThemeManager.Use(custom);
            """, 12) + row;

        row++;
        WriteHeading(buffer, col, row++, "output");
        row++;
        buffer.WriteText(col, row, "See the 'theme' page for the theme switcher.", t.MutedStyle);

        WriteHints(buffer);    }
}

public sealed class HowToLayoutPage : HowToPageBase
{
    public override string Name => "howto-layout";
    public override string Title => "How to: Layout";
    public override string Description => "Panes, tabs, forms and screen organization";
    public override string Category => "layout";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        var t = ThemeManager.Current;
        int col = 2, row = 1;
        WriteHeading(buffer, col, row++, Title);
        row++;

        WriteHeading(buffer, col, row++, "code");
        row = WriteCodeBlock(buffer, col, ref row, """
            // Pane (bordered container)
            var pane = new Pane("Title") { Width = 50, Height = 10 };
            pane.Render(buffer, x, y, maxWidth);
            
            // Tab bar
            var tabs = new TabBar(["Home", "Settings"]);
            tabs.Render(buffer, x, y, width);
            
            // Form with focus cycling
            var form = new Form();
            form.AddField("Name", new TextBox { Width = 30 });
            form.HandleKey(key); // Tab cycles focus
            """, 14) + row;

        row++;
        WriteHeading(buffer, col, row++, "output");
        row++;
        buffer.WriteText(col, row, "See the 'layout' page for live examples.", t.MutedStyle);

        WriteHints(buffer);    }
}
