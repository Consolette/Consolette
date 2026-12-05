using Consolette.Layout;
using Consolette.Progress;
using Consolette.Style;
using Consolette.Theming;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Trees.</summary>
public static class TreeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Tree", Name = "From objects",
            Description = "Say what the name is and where the children are.",
            Build = _ => Tree.From(project, f => f.Name, f => f.Children),
            Code = """
                Tree.From(project, f => f.Name, f => f.Children).Print();
                """,
        },
        new()
        {
            Component = "Tree", Name = "Branch by branch",
            Description = "Add returns the new branch, so the next Add goes below it.",
            Build = _ => Hand(),
            Code = """
                var tree = new Tree();
                tree.Add("London").AddRange(["api-1", "api-2"]);
                tree.Add("Durham").Add("worker-1");
                tree.Print();
                """,
        },
        .. Presets.Of<TreeStyle>(typeof(TreeStyles)).Select(p => new Example
        {
            Component = "Tree", Name = p.Name,
            Description = $"TreeStyles.{p.Name}",
            Build = _ => Tree.From(project, f => f.Name, f => f.Children).Style(p.Style),
            Code = $"Tree.From(project, f => f.Name, f => f.Children).Style(TreeStyles.{p.Name}).Print();",
        }),
    ];

    private static Tree Hand()
    {
        var tree = new Tree();
        tree.Add("London").AddRange(["api-1", "api-2"]);
        tree.Add("Durham").Add("worker-1");
        return tree;
    }
}

/// <summary>Panes: a frame around other content.</summary>
public static class PaneExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Pane", Name = "Titled pane",
            Description = "A title in the border and two lines of text.",
            Build = _ => new Pane().WithTitle("Logs").WithContent("request completed\n200 GET /health"),
            Code = """
                UI.Print(new Pane().WithTitle("Logs").WithContent("request completed\n200 GET /health"));
                """,
        },
        new()
        {
            Component = "Pane", Name = "Table in a pane",
            Description = "A pane can hold every component.",
            Build = _ => new Pane().WithTitle("Servers").WithContent(Table.From(servers).Style(TableStyles.Airy).Build()),
            Code = """
                var table = Table.From(servers).Style(TableStyles.Airy).Build();
                UI.Print(new Pane().WithTitle("Servers").WithContent(table));
                """,
        },
        new()
        {
            Component = "Pane", Name = "Pane in a pane",
            Description = "Panes can be put into each other.",
            Build = _ => new Pane().WithTitle("London").WithContent(new Stack(
                new Pane().WithTitle("api-1").WithContent("41.5 % CPU"),
                new Pane().WithTitle("api-2").WithContent("93.1 % CPU").Style(PaneStyles.WarmTitle))),
            Code = """
                UI.Print(new Pane().WithTitle("London").WithContent(new Stack(
                    new Pane().WithTitle("api-1").WithContent("41.5 % CPU"),
                    new Pane().WithTitle("api-2").WithContent("93.1 % CPU").Style(PaneStyles.WarmTitle))));
                """,
        },
        new()
        {
            Component = "Pane", Name = "Own title color",
            Description = "WithTitleStyle changes only the title.",
            Build = theme => new Pane().WithTitle("Errors").WithTitleStyle(theme.ErrorStyle.WithBold()).WithContent("db-2 does not answer"),
            Code = """
                UI.Print(new Pane()
                    .WithTitle("Errors")
                    .WithTitleStyle(ThemeManager.Current.ErrorStyle.WithBold())
                    .WithContent("db-2 does not answer"));
                """,
        },
        .. Presets.Of<PaneStyle>(typeof(PaneStyles)).Select(p => new Example
        {
            Component = "Pane", Name = p.Name,
            Description = $"PaneStyles.{p.Name}",
            Build = _ => new Pane().WithTitle("Backup").WithContent("1,204 files copied, 3 will be copied again at 04:00.").Style(p.Style),
            Code = $$"""
                UI.Print(new Pane()
                    .WithTitle("Backup")
                    .WithContent("1,204 files copied, 3 will be copied again at 04:00.")
                    .Style(PaneStyles.{{p.Name}}));
                """,
        }),
    ];
}

/// <summary>Tab bars.</summary>
public static class TabBarExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "TabBar", Name = "Tabs",
            Description = "The first tab is selected.",
            Build = _ => new TabBar().WithTabs(["Overview", "Logs", "Settings"]),
            Code = """
                new TabBar().WithTabs(["Overview", "Logs", "Settings"]).Print();
                """,
        },
        new()
        {
            Component = "TabBar", Name = "Another tab",
            Description = "Select chooses the tab, counted from 0.",
            Build = _ => new TabBar().WithTabs(["Dev", "Staging", "Production"]).Select(2),
            Code = """
                new TabBar().WithTabs(["Dev", "Staging", "Production"]).Select(2).Print();
                """,
        },
        new()
        {
            Component = "TabBar", Name = "Own selection color",
            Description = "WithSelectedStyle takes any style.",
            Build = theme => new TabBar().WithTabs(["File", "Edit", "View", "Run"]).Select(1).WithSelectedStyle(theme.WarningStyle.WithUnderline()),
            Code = """
                new TabBar()
                    .WithTabs(["File", "Edit", "View", "Run"])
                    .Select(1)
                    .WithSelectedStyle(ThemeManager.Current.WarningStyle.WithUnderline())
                    .Print();
                """,
        },
        .. Presets.Of<TabBarStyle>(typeof(TabBarStyles)).Select(p => new Example
        {
            Component = "TabBar", Name = p.Name,
            Description = $"TabBarStyles.{p.Name}",
            Build = _ => new TabBar().WithTabs(["Overview", "Logs", "Settings"]).Select(1).Style(p.Style),
            Code = $$"""
                new TabBar().WithTabs(["Overview", "Logs", "Settings"]).Select(1).Style(TabBarStyles.{{p.Name}}).Print();
                """,
        }),
    ];
}

/// <summary>Components beside and below each other.</summary>
public static class LayoutExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Layout", Name = "Side by side",
            Description = "Columns that do not fit move below by themselves. Make the window narrow and see.",
            Build = _ => new Columns(
                new Pane().WithTitle("London").WithContent("api-1\napi-2"),
                new Pane().WithTitle("Durham").WithContent("worker-1\nworker-2")),
            Code = """
                new Columns(
                    new Pane().WithTitle("London").WithContent("api-1\napi-2"),
                    new Pane().WithTitle("Durham").WithContent("worker-1\nworker-2"))
                    .Print();
                """,
        },
        new()
        {
            Component = "Layout", Name = "Below each other",
            Description = "Stack makes one component out of several, here with an empty row between them.",
            Build = _ => new Stack(UI.Line().Accent("Servers"), Table.From(servers).Style(TableStyles.Airy).Build(), UI.Line().Muted("6 servers")).Gap(1),
            Code = """
                new Stack(
                    UI.Line().Accent("Servers"),
                    Table.From(servers).Style(TableStyles.Airy).Build(),
                    UI.Line().Muted("6 servers"))
                    .Gap(1)
                    .Print();
                """,
        },
        new()
        {
            Component = "Layout", Name = "Tree beside a chart",
            Description = "A column takes what it needs, the last one takes the rest.",
            Build = _ => new Columns(
                Tree.From(project, f => f.Name, f => f.Children),
                BarChart.From(servers, s => s.Name, s => s.Cpu).Build()).Style(ColumnsStyles.Divided),
            Code = """
                new Columns(
                    Tree.From(project, f => f.Name, f => f.Children),
                    BarChart.From(servers, s => s.Name, s => s.Cpu).Build())
                    .Style(ColumnsStyles.Divided)
                    .Print();
                """,
        },
        .. Presets.Of<ColumnsStyle>(typeof(ColumnsStyles)).Select(p => new Example
        {
            Component = "Layout", Name = p.Name,
            Description = $"ColumnsStyles.{p.Name}",
            Build = _ => new Columns().Add("build\n12 s").Add("tests\n334 passed").Add("deploy\nwaits").Style(p.Style),
            Code = $$"""
                new Columns()
                    .Add("build\n12 s")
                    .Add("tests\n334 passed")
                    .Add("deploy\nwaits")
                    .Style(ColumnsStyles.{{p.Name}})
                    .Print();
                """,
        }),
    ];
}

/// <summary>Every theme with the same small screen.</summary>
public static class ThemeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        .. ThemeNames.All.Select(t => new Example
        {
            Component = "Themes", Name = t.Name, Theme = t.Theme,
            Description = t.Theme.IsLight ? "For a light terminal." : "For a dark terminal.",
            Build = _ => new Stack(
                Lines.Heading("Acme services"),
                Lines.Ok("Deploy finished"),
                Lines.Warn("One server is slow"),
                Lines.Error("worker-2 does not answer"),
                Table.From(servers).Style(TableStyles.Rounded).Build(),
                new ProgressBar { Progress = 78 }.WithLabel("Backup"),
                BarChart.From(servers, s => s.Name, s => s.Cpu).Build()),
            Code = $$"""
                using (ThemeManager.Use(UiThemes.{{t.Name}}))
                {
                    UI.Heading("Acme services");
                    UI.Ok("Deploy finished");
                    UI.Warn("One server is slow");
                    UI.Error("worker-2 does not answer");
                    Table.From(servers).Style(TableStyles.Rounded).Print();
                    new ProgressBar { Progress = 78 }.WithLabel("Backup").Print();
                    BarChart.From(servers, s => s.Name, s => s.Cpu).Print();
                }
                """,
        }),
    ];
}
