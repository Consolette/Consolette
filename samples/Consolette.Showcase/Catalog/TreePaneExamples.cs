using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Trees.</summary>
public static class TreeExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Tree", "From objects", "Say what the name is and where the children are.",
            () => Tree.From(project, f => f.Name, f => f.Children)),
        Example.Of("Tree", "Branch by branch", "Add returns the new branch, so the next Add goes below it.",
            Hand,
            code: """
                var tree = new Tree();
                tree.Add("London").AddRange(["api-1", "api-2"]);
                tree.Add("Durham").Add("worker-1");
                tree.Print();
                """),
        Example.Of("Tree", "In one chain", "Give the branches below as a second argument.",
            () => new Tree("shop")
                .Add("src", src => src
                    .Leaf("Cart.cs")
                    .Add("Pages", pages => pages.Leaf("Home.cs", "Pay.cs")))
                .Leaf("README.md")
                .Style(TreeStyles.Folders)),
        Example.Of("Tree", "Anything as a branch", "A table, a bar or text with colors.",
            () => new Tree(UI.Markup("<bold>api-1</> <success>● online</>"))
                .Leaf(new ProgressBar("Memory", 62))
                .Add("Services", services => services.Add(new Table("Name", "Load").Row("web", 41.5).Row("jobs", 12.0)))
                .Style(TreeStyles.Rainbow)),
        Example.Of("Tree", "Long names", "A long name goes on below its first letter. Cut keeps it in one row.",
            () => new Tree("Release 2.0")
                .Add("Changes", changes => changes.Leaf(
                    "The backup copies only the files that have changed since the last run",
                    "Smaller fixes"))
                .Leaf("Thanks")),
        Example.Of("Tree", "From paths", "Paths become folders, for example the files of a project.",
            () => Tree.FromPaths(["src/app.cs", "src/text/words.cs", "docs/index.md", "README.md"])),
        Movie.Played("Tree", "With keys", "In a window → opens a branch and ← closes it, + opens everything and - closes it. A closed one says how much is in it.",
            """
            Tree.From(project, f => f.Name, f => f.Children).Browse();
            """,
            () => Tree.From(project, f => f.Name, f => f.Children).Browse(),
            (keys, look) => keys.Look(look).Down().Look(look).Left().Look(look).Type("-").Look(look).Right().Look(look).Type("+").Look(look).Press(ConsoleKey.End).Look(look).Type("q"), still: 2, rows: 12),
        Movie.Played("Tree", "Beside its files", "In every window the keys work by themselves, and Tab goes to the next part. Current is the branch where the user is.",
            """
            Tree tree = Tree.FromPaths(["src/app.cs", "src/text/words.cs", "docs/index.md", "README.md"]);
            UI.FullScreen(() => Split.Columns("files", "text")
                .Show("files", tree)
                .Show("text", $"{tree.Current?.Path}"));
            """,
            () =>
            {
                Tree tree = Tree.FromPaths(["src/app.cs", "src/text/words.cs", "docs/index.md", "README.md"]);
                UI.FullScreen(() => Split.Columns("files", "text").Show("files", tree).Show("text", $"{tree.Current?.Path}"));
            },
            (keys, look) => keys.Down().Look(look).Down().Look(look).Down().Look(look).Left().Look(look).Left().Look(look).Type("q"), still: 1, rows: 10),
        .. Presets.Examples<TreeStyle>("Tree", typeof(TreeStyles), style => Tree.From(project, f => f.Name, f => f.Children).Style(style)),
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
        Example.Of("Pane", "Titled pane", "A title in the frame and two lines of text.",
            () => new Pane("request completed", "200 GET /health").Title("Logs")),
        Example.Of("Pane", "Around anything", "InPane puts a frame around every component.",
            () => Table.From(servers).Style(TableStyles.Airy).InPane("Servers")),
        Example.Of("Pane", "Pane in a pane", "Panes can be put into each other, as deep as you want.",
            () => new Pane(
                new Pane("41.5 % CPU").Title("api-1").Expand(),
                new Pane("93.1 % CPU").Title("api-2").Border(Tone.Warning).Expand())
                .Title("London")
                .Width(40)),
        Example.Of("Pane", "Own title color", "TitleStyle changes only the title.",
            () => new Pane("db-2 does not answer")
                .Title("Errors")
                .TitleStyle(ThemeManager.Current.ErrorStyle.Bold())),
        Example.Of("Pane", "Title and note", "A second text in the lower edge.",
            () => new Pane("12 deploys, 0 errors")
                .Title("Today")
                .TitleAt(TextAlignment.Center)
                .Footer("updated 10:41")
                .Width(40)
                .Expand()),
        .. Presets.Examples<PaneStyle>("Pane", typeof(PaneStyles),
            style => new Pane("1,204 files copied, 3 will be copied again at 04:00.")
                .Title("Backup")
                .Style(style)),
    ];
}

/// <summary>Tab bars.</summary>
public static class TabBarExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("TabBar", "Tabs", "The first tab is selected.",
            () => new TabBar("Overview", "Logs", "Settings")),
        Example.Of("TabBar", "Another tab", "Select takes the name or the number, counted from 0.",
            () => new TabBar("Dev", "Staging", "Production").Select("Production")),
        Example.Of("TabBar", "With content", "Only the content of the selected tab is shown.",
            () => new TabBar()
                .Add("Servers", Table.From(servers.Take(3)))
                .Add("Load", BarChart.From(servers, s => s.Name, s => s.Cpu))
                .Select("Load")),
        Example.Of("TabBar", "Own selection color", "SelectedStyle takes any style.",
            () => new TabBar("File", "Edit", "View", "Run")
                .Select(1)
                .SelectedStyle(ThemeManager.Current.WarningStyle.Underline())),
        .. Presets.Examples<TabBarStyle>("TabBar", typeof(TabBarStyles), style => new TabBar("Overview", "Logs", "Settings").Select(1).Style(style)),
    ];
}

/// <summary>Components beside and below each other.</summary>
public static class LayoutExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Layout", "Side by side", "Columns that do not fit move below by themselves. Make the window narrow and see.",
            () => new Columns(
                new Pane("api-1", "api-2").Title("London"),
                new Pane("worker-1", "worker-2").Title("Durham"))),
        Example.Of("Layout", "Below each other", "Stack makes one component out of several, here with an empty row between them.",
            () => new Stack(
                UI.Line().Accent("Servers"),
                Table.From(servers).Style(TableStyles.Airy),
                UI.Line().Muted("6 servers"))
                .Gap(1)),
        Example.Of("Layout", "Tree beside a chart", "A column takes what it needs, the last one takes the rest.",
            () => new Columns(
                Tree.From(project, f => f.Name, f => f.Children),
                BarChart.From(servers, s => s.Name, s => s.Cpu))
                .Style(ColumnsStyles.Divided)),
        Example.Of("Layout", "In the middle", "Center and ToTheRight move any component.",
            () => new Stack(
                new Badge("version", "2.0").Center(),
                UI.Line("Everything is ready").Center(),
                UI.Line().Muted("10:41").ToTheRight())),
        Example.Of("Layout", "Everything in everything", "Components in components in components, written in one go.",
            () => new Pane(
                new TabBar("Overview", "Logs"),
                new Columns(
                    new StatCard("Orders", 1420).Change(6.8),
                    new Stack(
                        new ProgressBar("Backup", 78),
                        new ProgressBar("Upload", 31).Style(ProgressBarStyles.Warning)))
                    .Gap(3))
                .Title("Shop")
                .Style(PaneStyles.Gradient)),
        .. Presets.Examples<ColumnsStyle>("Layout", typeof(ColumnsStyles),
            style => new Columns()
                .Add("build\n12 s")
                .Add("tests\n334 passed")
                .Add("deploy\nwaits")
                .Style(style)),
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
                Table.From(servers).Style(TableStyles.Rounded),
                new ProgressBar("Backup", 78).Style(ProgressBarStyles.Gradient),
                BarChart.From(servers, s => s.Name, s => s.Cpu)),
            Code = $$"""
                using (ThemeManager.Use(UiThemes.{{t.Name}}))
                {
                    UI.Heading("Acme services");
                    UI.Ok("Deploy finished");
                    UI.Warn("One server is slow");
                    UI.Error("worker-2 does not answer");
                    Table.From(servers).Style(TableStyles.Rounded).Print();
                    new ProgressBar("Backup", 78).Style(ProgressBarStyles.Gradient).Print();
                    BarChart.From(servers, s => s.Name, s => s.Cpu).Print();
                }
                """,
        }),
    ];
}
