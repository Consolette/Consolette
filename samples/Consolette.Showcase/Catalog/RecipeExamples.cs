using Consolette.Layout;
using Consolette.Progress;
using Consolette.Theming;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Short answers to "How do I ...". The how-to pages of the showcase show one recipe each.</summary>
public static class RecipeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Recipes", Name = "Show a list as a table",
            Description = "Give your list to Table.From and add only the columns you want.",
            Build = _ => Table.From(servers).Column("Name", s => s.Name).Column("Region", s => s.Region).SortBy(s => s.Region).Build(),
            Code = """
                Table.From(servers)
                    .Column("Name", s => s.Name)
                    .Column("Region", s => s.Region)
                    .SortBy(s => s.Region)
                    .Print();
                """,
        },
        new()
        {
            Component = "Recipes", Name = "Ask the user",
            Description = "Text, yes or no, and one item of a list. The fields grow with the answer.",
            Build = theme => new Stack(
                UI.Line("Project name? shop"),
                UI.Line("Use Docker? [Y/n] y"),
                UI.Line("Region?"),
                UI.Line().Accent("▶ London"),
                UI.Line("  Durham"),
                UI.Line("  Leeds"),
                Lines.Ok("shop runs in London")),
            Code = """
                string name = UI.Ask("Project name?", validator: text =>
                    string.IsNullOrWhiteSpace(text) ? (false, "Please type a name") : (true, ""));
                bool docker = UI.Confirm("Use Docker?", defaultToYes: true);
                string? region = UI.Select("Region?", ["London", "Durham", "Leeds"]);
                UI.Ok($"{name} runs in {region}");
                """,
        },
        new()
        {
            Component = "Recipes", Name = "Show how far the work is",
            Description = "One bar for one job. It disappears when the job is done.",
            Build = _ => new ProgressBar { Progress = 60 }.WithLabel("Copying"),
            Steps = _ => [.. new[] { 0, 20, 40, 60, 80, 100 }.Select(p => new ProgressBar { Progress = p }.WithLabel("Copying"))],
            Code = """
                string[] files = ["a.jpg", "b.jpg", "c.jpg"];
                UI.Progress("Copying", files.Length, task =>
                {
                    foreach (string file in files)
                    {
                        Thread.Sleep(300); // copy the file
                        task.Advance();
                    }
                });
                """,
        },
        new()
        {
            Component = "Recipes", Name = "Update the screen all the time",
            Description = "UI.Live draws at the same place again and again and follows the window.",
            Build = _ => Load(0),
            Steps = _ => [.. Enumerable.Range(0, 6).Select(Load)],
            Code = """
                UI.Live(live =>
                {
                    for (int i = 0; i < 6; i++)
                    {
                        live.Show(new BarChart().Add("api", 40 + i * 9).Add("worker", 80 - i * 7).Add("max", 100));
                        Thread.Sleep(200);
                    }
                });
                """,
        },
        new()
        {
            Component = "Recipes", Name = "Compare numbers",
            Description = "A bar chart with the colors by value: high values are red.",
            Build = _ => BarChart.From(servers.Where(s => s.Online), s => s.Name, s => s.Cpu).Style(BarChartStyles.ByValue).Build(),
            Code = """
                BarChart.From(servers.Where(s => s.Online), s => s.Name, s => s.Cpu)
                    .Style(BarChartStyles.ByValue)
                    .Print();
                """,
        },
        new()
        {
            Component = "Recipes", Name = "Use other colors",
            Description = "A theme for a part of the program. Set ThemeManager.Current for all of it.",
            Theme = UiThemes.Ember,
            Build = _ => new Stack(Lines.Heading("Release notes"), Lines.Ok("Everything is warm now")),
            Code = """
                using (ThemeManager.Use(UiThemes.Ember))
                {
                    UI.Heading("Release notes");
                    UI.Ok("Everything is warm now");
                }
                """,
        },
        new()
        {
            Component = "Recipes", Name = "Build a whole screen",
            Description = "Columns beside each other, a stack below each other, panes around them.",
            Build = _ => new Stack(
                new TabBar().WithTabs(["Overview", "Logs"]),
                new Columns(
                    new Pane().WithTitle("Today").WithContent("12 deploys\n0 errors"),
                    new Pane().WithTitle("Servers").WithContent(Table.From(servers).Style(TableStyles.Airy).Build()))),
            Code = """
                var today = new Pane().WithTitle("Today").WithContent("12 deploys\n0 errors");
                var table = Table.From(servers).Style(TableStyles.Airy).Build();
                new Stack(
                    new TabBar().WithTabs(["Overview", "Logs"]),
                    new Columns(today, new Pane().WithTitle("Servers").WithContent(table)))
                    .Print();
                """,
        },
    ];

    private static BarChart Load(int i) => new BarChart().Add("api", 40 + i * 9).Add("worker", 80 - i * 7).Add("max", 100);
}
