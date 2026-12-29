using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Short answers to "How do I ...". The how-to pages of the showcase show one recipe each.</summary>
public static class RecipeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Recipes", "Show a list as a table", "Give your list to Table.From and add only the columns you want.",
            () => Table.From(servers)
                .Column("Name", s => s.Name)
                .Column("Region", s => s.Region)
                .SortBy(s => s.Region)),
        Example.Of("Recipes", "Ask the user", "Every question becomes one line when it is answered.",
            () => new Stack(
                new TextBox("Project name").Type("shop").Press(ConsoleKey.Enter),
                new NumberBox("Port").Type("8080").Press(ConsoleKey.Enter),
                new Confirm("Use Docker?").Type("y"),
                new Select<string>("Region").Items("London", "Durham", "Leeds")),
            code: """
                string name = UI.Ask("Project name", validate: x => x.Length < 3 ? "At least 3 letters" : null);
                int port = UI.Ask("Port", 8080);
                bool docker = UI.Confirm("Use Docker?", defaultToYes: true);
                string region = UI.Select("Region", ["London", "Durham", "Leeds"]);
                UI.Ok($"{name} runs in {region}");
                """),
        new()
        {
            Component = "Recipes", Name = "Show how far the work is",
            Description = "One bar for one job. It disappears when the job is done.",
            Build = _ => new ProgressBar("Copying", 60),
            Steps = _ => Step.Work(300, [.. new[] { 0, 20, 40, 60, 80, 100 }.Select(p => new ProgressBar("Copying", p))]),
            Code = """
                string[] files = ["a.jpg", "b.jpg", "c.jpg", "d.jpg", "e.jpg"];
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
            Steps = _ => Step.Work(500, [.. Enumerable.Range(0, 6).Select(Load)]),
            Code = """
                UI.Live(live =>
                {
                    for (int i = 0; i < 6; i++)
                    {
                        live.Show(new BarChart().Add("api", 40 + i * 9).Add("worker", 80 - i * 7).Add("max", 100));
                        Thread.Sleep(500);
                    }
                });
                """,
        },
        Example.Of("Recipes", "Compare numbers", "A bar chart with the colors by value: high values are red.",
            () => BarChart.From(servers.Where(s => s.Online), s => s.Name, s => s.Cpu)
                .Style(BarChartStyles.ByValue)),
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
        Example.Of("Recipes", "Build a whole screen", "Columns beside each other, a stack below each other, panes around them.",
            () => new Stack(
                new TabBar("Overview", "Logs"),
                new Columns(
                    new Pane("12 deploys", "0 errors").Title("Today"),
                    Table.From(servers).Style(TableStyles.Airy).InPane("Servers")))),
    ];

    private static BarChart Load(int i) => new BarChart().Add("api", 40 + i * 9).Add("worker", 80 - i * 7).Add("max", 100);
}
