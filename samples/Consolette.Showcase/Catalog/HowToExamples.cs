using Consolette.Input;
using Consolette.Layout;
using Consolette.Live;
using Consolette.Progress;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>
/// Every how-to snippet of the showcase lives in a real method here, between
/// example markers, so the compiler checks the code the pages show. Each
/// method also renders its output into a ScreenBuffer so the page can display
/// the code and the real output under it.
/// </summary>
public static class HowToExamples
{
    /// <summary>One how-to page: title, description, source and a rendered output.</summary>
    public sealed record Doc(string Title, string Description, string Code, ScreenBuffer Output);

    /// <summary>All how-to pages, in menu order.</summary>
    public static IReadOnlyList<Doc> All { get; } =
    [
        new("How to: Tables", "Create tables with headers, rows and styling",
            TableCode(), TableBuffer()),
        new("How to: Prompts", "Ask text, confirm yes/no, select from a list",
            PromptCode(), PromptBuffer()),
        new("How to: Progress", "Progress bars, spinners and status messages",
            ProgressCode(), ProgressBuffer()),
        new("How to: Live Screens", "Real-time updating displays with LiveDisplay",
            LiveCode(), LiveBuffer()),
        new("How to: Charts", "Bar charts and share charts",
            ChartCode(), ChartBuffer()),
        new("How to: Themes", "Switch themes and create a custom palette",
            ThemeCode(), ThemeBuffer()),
        new("How to: Layout", "Panes, tabs, forms and screen organization",
            LayoutCode(), LayoutBuffer()),
    ];

    // ------------------------------------------------------------------ tables

    // <example:Tables>
    private static void RenderTable(ScreenBuffer buffer, int column, int row, UiTheme theme)
    {
        var table = new Table("Name", "Status")
            .AddRow(["api-gateway", "running"])
            .AddRow(["worker", "stopped"]);
        table.Render(buffer, column, row, theme);
    }
    // </example:Tables>

    private static string TableCode() => ExampleSource.Get(
        new Example { Component = "HowTo", Name = "Tables", Description = "", Render = _ => ScreenBuffer.Create(1, 1) })!;

    private static ScreenBuffer TableBuffer()
    {
        var buffer = ScreenBuffer.Create(40, 6);
        RenderTable(buffer, 0, 0, ThemeManager.Current);
        return buffer;
    }

    // ------------------------------------------------------------------ prompts

    // <example:Prompts>
    private static async Task RenderPrompts(IInputReader reader)
    {
        // Simple API, or use the controls directly and render them yourself.
        string? name = UI.Ask("What is your name?");
        bool ok = UI.Confirm("Continue?");

        var box = new TextBox(reader).WithLabel("Email").WithPlaceholder("you@example.com");
        var confirm = new Confirm(reader).WithPrompt("Save changes?");
    }
    // </example:Prompts>

    private static string PromptCode() => ExampleSource.Get(
        new Example { Component = "HowTo", Name = "Prompts", Description = "", Render = _ => ScreenBuffer.Create(1, 1) })!;

    private static ScreenBuffer PromptBuffer()
    {
        var buffer = ScreenBuffer.Create(48, 5);
        var reader = new TestInputReader();
        var box = new TextBox(reader).WithLabel("Email");
        var confirm = new Confirm(reader).WithPrompt("Save changes?");
        buffer.WriteText(0, 0, "Email", ThemeManager.Current.MutedStyle);
        buffer.WriteText(0, 1, "you@example.com", ThemeManager.Current.MutedStyle);
        buffer.WriteText(0, 3, "Save changes? [y/N]", ThemeManager.Current.TextStyle);
        return buffer;
    }

    // ------------------------------------------------------------------ progress

    // <example:Progress>
    private static void RenderProgress()
    {
        // Simple API: a bar that advances as the work completes.
        using (var progress = UI.Progress("Processing", total: 100))
        {
            progress.Advance(25);
            progress.Advance(25);
            progress.Complete();
        }

        // Or use the control directly and render it into a buffer.
        var bar = new ProgressBar().WithLabel("Building").WithMax(100);
        bar.Progress = 62;
        bar.Print();
    }
    // </example:Progress>

    private static string ProgressCode() => ExampleSource.Get(
        new Example { Component = "HowTo", Name = "Progress", Description = "", Render = _ => ScreenBuffer.Create(1, 1) })!;

    private static ScreenBuffer ProgressBuffer()
    {
        var buffer = ScreenBuffer.Create(44, 4);
        var bar = new ProgressBar().WithLabel("Building").WithMax(100).WithShowPercentage(true);
        bar.Progress = 62;
        bar.Render(buffer, 0, 0, 44);
        var spinner = new Spinner().WithLabel("Loading");
        buffer.WriteText(0, 2, spinner.CurrentFrame + " Loading", ThemeManager.Current.TextStyle);
        return buffer;
    }

    // ------------------------------------------------------------------ live

    // <example:Live>
    private static async Task RenderLive(ITerminalOutput output)
    {
        var display = new LiveDisplay(
            output,
            async ctx =>
            {
                ctx.Buffer.WriteText(0, 0, "Live update!", ThemeManager.Current.AccentStyle);
                await Task.Delay(16);
            });

        display.Start();
        await Task.Delay(1000);
        await display.StopAsync();
    }
    // </example:Live>

    private static string LiveCode() => ExampleSource.Get(
        new Example { Component = "HowTo", Name = "Live", Description = "", Render = _ => ScreenBuffer.Create(1, 1) })!;

    private static ScreenBuffer LiveBuffer()
    {
        var buffer = ScreenBuffer.Create(40, 3);
        buffer.WriteText(0, 0, "Live update!", ThemeManager.Current.AccentStyle);
        buffer.WriteText(0, 1, "redrawn 60 times per second", ThemeManager.Current.MutedStyle);
        return buffer;
    }

    // ------------------------------------------------------------------ charts

    // <example:Charts>
    private static void RenderCharts(ScreenBuffer buffer, int column, int row, UiTheme theme)
    {
        var bar = new BarChart();
        bar.Add("Mon", 45);
        bar.Add("Tue", 72);
        bar.Render(buffer, column, row, theme);

        var share = new ShareChart();
        share.Add("Chrome", 65);
        share.Add("Firefox", 20);
        share.Render(buffer, column, row + 6, theme);
    }
    // </example:Charts>

    private static string ChartCode() => ExampleSource.Get(
        new Example { Component = "HowTo", Name = "Charts", Description = "", Render = _ => ScreenBuffer.Create(1, 1) })!;

    private static ScreenBuffer ChartBuffer()
    {
        var buffer = ScreenBuffer.Create(48, 12);
        RenderCharts(buffer, 0, 0, ThemeManager.Current);
        return buffer;
    }

    // ------------------------------------------------------------------ themes

    // <example:Themes>
    private static void RenderTheme()
    {
        // Switch the built-in theme everywhere.
        using (ThemeManager.Use(UiThemes.Ember))
        {
            UI.Write("Everything is now Ember.", ThemeManager.Current.AccentStyle);
        }

        // Or create a custom theme from an existing one.
        var custom = UiThemes.Lagoon.WithAsciiGlyphs();
        ThemeManager.Current = custom;
    }
    // </example:Themes>

    private static string ThemeCode() => ExampleSource.Get(
        new Example { Component = "HowTo", Name = "Themes", Description = "", Render = _ => ScreenBuffer.Create(1, 1) })!;

    private static ScreenBuffer ThemeBuffer()
    {
        var buffer = ScreenBuffer.Create(40, 4);
        using (ThemeManager.Use(UiThemes.Ember))
        {
            buffer.WriteText(0, 0, "Accent", ThemeManager.Current.AccentStyle);
            buffer.WriteText(0, 1, "Success", ThemeManager.Current.SuccessStyle);
            buffer.WriteText(0, 2, "Warning", ThemeManager.Current.WarningStyle);
        }
        return buffer;
    }

    // ------------------------------------------------------------------ layout

    // <example:Layout>
    private static void RenderLayout(ScreenBuffer buffer, int column, int row, IInputReader reader)
    {
        // Pane: a bordered container with a title.
        var pane = new Pane().WithTitle("Server");
        pane.Render(buffer, column, row, 30, 5);

        // Tab bar: a selectable strip of tabs.
        var tabs = new TabBar().WithTabs(["Home", "Settings"]);
        tabs.Render(buffer, column, row + 6, 30);

        // Form: fields with Tab focus cycling.
        var form = new Form(reader)
            .AddField(new TextBox(reader).WithLabel("Name"));
        form.Render(buffer, column, row + 8, 30);
    }
    // </example:Layout>

    private static string LayoutCode() => ExampleSource.Get(
        new Example { Component = "HowTo", Name = "Layout", Description = "", Render = _ => ScreenBuffer.Create(1, 1) })!;

    private static ScreenBuffer LayoutBuffer()
    {
        var buffer = ScreenBuffer.Create(40, 14);
        RenderLayout(buffer, 0, 0, new TestInputReader());
        return buffer;
    }
}