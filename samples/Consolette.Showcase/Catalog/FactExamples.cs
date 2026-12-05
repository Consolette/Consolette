using Consolette.Layout;
using Consolette.Progress;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Components side by side.</summary>
public static class ColumnsExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Columns", Name = "Table and tree",
            Description = "Any two components side by side.",
            Build = _ => new Columns(
                Table.From(servers.Take(3).Select(s => new { s.Name, s.Region })).Build(),
                Tree.From(project, f => f.Name, f => f.Children)),
            Code = """
                new Columns(
                    Table.From(servers.Take(3).Select(s => new { s.Name, s.Region })).Build(),
                    Tree.From(project, f => f.Name, f => f.Children))
                    .Print();
                """,
        },
        new()
        {
            Component = "Columns", Name = "Text",
            Description = "Text breaks inside its column.",
            Build = _ => new Columns()
                .Add("Consolette measures every part and gives each one the width it needs.")
                .Add("When the window is too narrow, the last parts move below the first ones."),
            Code = """
                new Columns()
                    .Add("Consolette measures every part and gives each one the width it needs.")
                    .Add("When the window is too narrow, the last parts move below the first ones.")
                    .Print();
                """,
        },
        new()
        {
            Component = "Columns", Name = "Below each other",
            Description = "Stack is the same for rows, with a gap when you want one.",
            Build = _ => new Columns(
                new Stack(UI.Line().Accent("London"), UI.Line("api-1"), UI.Line("api-2")),
                new Stack(UI.Line().Accent("Durham"), UI.Line("worker-1"), UI.Line("worker-2"))).Gap(6),
            Code = """
                new Columns(
                    new Stack(UI.Line().Accent("London"), UI.Line("api-1"), UI.Line("api-2")),
                    new Stack(UI.Line().Accent("Durham"), UI.Line("worker-1"), UI.Line("worker-2")))
                    .Gap(6)
                    .Print();
                """,
        },
        new()
        {
            Component = "Columns", Name = "Chart beside numbers",
            Description = "The chart gets the room that is left.",
            Build = _ => new Columns(
                new KeyValueList().Add("Servers", servers.Length).Add("Online", servers.Count(s => s.Online)).Add("Average", servers.Average(s => s.Cpu)),
                BarChart.From(servers.Take(3), s => s.Name, s => s.Cpu).Build()).Style(ColumnsStyles.Divided),
            Code = """
                new Columns(
                    new KeyValueList()
                        .Add("Servers", servers.Length)
                        .Add("Online", servers.Count(s => s.Online))
                        .Add("Average", servers.Average(s => s.Cpu)),
                    BarChart.From(servers.Take(3), s => s.Name, s => s.Cpu).Build())
                    .Style(ColumnsStyles.Divided)
                    .Print();
                """,
        },
        .. Presets.Examples<ColumnsStyle>("Columns", typeof(ColumnsStyles),
            style => new Columns().Add("Build\n12 projects").Add("Tests\n334 passed").Add("Package\n1.2 MB").Style(style),
            """
            new Columns()
                .Add("Build\n12 projects")
                .Add("Tests\n334 passed")
                .Add("Package\n1.2 MB")
                .Style(STYLE)
                .Print();
            """),
    ];
}

/// <summary>Names and values.</summary>
public static class KeyValueListExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "KeyValueList", Name = "From an object",
            Description = "One line for every property.",
            Build = _ => KeyValueList.From(servers[0]),
            Code = "KeyValueList.From(servers[0]).Print();",
        },
        new()
        {
            Component = "KeyValueList", Name = "Line by line",
            Description = "With a color where it helps.",
            Build = _ => new KeyValueList().Title("shop.example.com").Add("Certificate", "ends in 5 days", Tone.Warning).Add("Uptime", "99.98%", Tone.Success).Add("Requests", 1204380),
            Code = """
                new KeyValueList()
                    .Title("shop.example.com")
                    .Add("Certificate", "ends in 5 days", Tone.Warning)
                    .Add("Uptime", "99.98%", Tone.Success)
                    .Add("Requests", 1204380)
                    .Print();
                """,
        },
        new()
        {
            Component = "KeyValueList", Name = "From a dictionary",
            Description = "One line for every entry.",
            Build = _ => KeyValueList.From(new Dictionary<string, int> { ["London"] = 2, ["Durham"] = 2, ["Leeds"] = 1 }).Style(KeyValueListStyles.Colon),
            Code = """
                var regions = new Dictionary<string, int> { ["London"] = 2, ["Durham"] = 2, ["Leeds"] = 1 };
                KeyValueList.From(regions).Style(KeyValueListStyles.Colon).Print();
                """,
        },
        new()
        {
            Component = "KeyValueList", Name = "Long values",
            Description = "A long value breaks in its own column. In a narrow window it moves below its name.",
            Build = _ => new KeyValueList()
                .Add("Name", "billing")
                .Add("Description", "Writes the invoices at the end of the month and sends them to the customers by e-mail.")
                .Style(KeyValueListStyles.Right),
            Code = """
                new KeyValueList()
                    .Add("Name", "billing")
                    .Add("Description", "Writes the invoices at the end of the month and sends them to the customers by e-mail.")
                    .Style(KeyValueListStyles.Right)
                    .Print();
                """,
        },
        .. Presets.Examples<KeyValueListStyle>("KeyValueList", typeof(KeyValueListStyles),
            style => KeyValueList.From(servers[0]).Title("Server").Style(style),
            """KeyValueList.From(servers[0]).Title("Server").Style(STYLE).Print();"""),
    ];
}

/// <summary>One important number.</summary>
public static class StatCardExamples
{
    private static readonly double[] Week = [820, 932, 901, 934, 1290, 1330, 1420];

    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "StatCard", Name = "A number",
            Description = "Thousands get a separator by themselves.",
            Build = _ => new StatCard("Requests today", 1204380),
            Code = """new StatCard("Requests today", 1204380).Print();""",
        },
        new()
        {
            Component = "StatCard", Name = "Change and trend",
            Description = "Up is green, the bars show the last values.",
            Build = _ => new StatCard("Orders", 1420).Change(6.8).Trend(Week).Note("last 7 days"),
            Code = """
                new StatCard("Orders", 1420)
                    .Change(6.8)
                    .Trend(820, 932, 901, 934, 1290, 1330, 1420)
                    .Note("last 7 days")
                    .Print();
                """,
        },
        new()
        {
            Component = "StatCard", Name = "Down is good",
            Description = "Fewer errors are better, so down is green.",
            Build = _ => new StatCard("Errors", 3).Change(-40, downIsGood: true),
            Code = """new StatCard("Errors", 3).Change(-40, downIsGood: true).Print();""",
        },
        new()
        {
            Component = "StatCard", Name = "A row of cards",
            Description = "Columns puts them side by side, below each other when the window is narrow.",
            Build = _ => new Columns(
                new StatCard("Orders", 1420).Change(6.8),
                new StatCard("Revenue", "€ 18,204").Change(-2.1),
                new StatCard("Errors", 3).Change(-40, downIsGood: true)).Gap(1),
            Code = """
                new Columns(
                    new StatCard("Orders", 1420).Change(6.8),
                    new StatCard("Revenue", "€ 18,204").Change(-2.1),
                    new StatCard("Errors", 3).Change(-40, downIsGood: true))
                    .Gap(1)
                    .Print();
                """,
        },
        .. Presets.Examples<StatCardStyle>("StatCard", typeof(StatCardStyles),
            style => new StatCard("Orders", 1420).Change(6.8).Trend(Week).Style(style),
            """
            new StatCard("Orders", 1420)
                .Change(6.8)
                .Trend(820, 932, 901, 934, 1290, 1330, 1420)
                .Style(STYLE)
                .Print();
            """),
    ];
}

/// <summary>Very small charts.</summary>
public static class SparklineExamples
{
    private static readonly double[] Load = [12, 18, 25, 41, 38, 52, 70, 93, 88, 61, 45, 47, 40, 28, 19, 22];

    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Sparkline", Name = "Values",
            Description = "Only the numbers, the scale comes from them.",
            Build = _ => new Sparkline(3, 5, 9, 6, 7, 12, 8, 4),
            Code = "new Sparkline(3, 5, 9, 6, 7, 12, 8, 4).Print();",
        },
        new()
        {
            Component = "Sparkline", Name = "With numbers",
            Description = "A name on the left, the last, lowest and highest value on the right.",
            Build = _ => new Sparkline(Load).Label("CPU").ShowNumbers(),
            Code = """
                double[] load = [12, 18, 25, 41, 38, 52, 70, 93, 88, 61, 45, 47, 40, 28, 19, 22];
                new Sparkline(load).Label("CPU").ShowNumbers().Print();
                """,
        },
        new()
        {
            Component = "Sparkline", Name = "From objects",
            Description = "Say which property is the value.",
            Build = _ => Sparkline.From(servers, s => s.Cpu).Label("CPU of all servers"),
            Code = """Sparkline.From(servers, s => s.Cpu).Label("CPU of all servers").Print();""",
        },
        new()
        {
            Component = "Sparkline", Name = "Many values",
            Description = "500 values in one line: every column shows an average.",
            Build = _ => new Sparkline(Enumerable.Range(0, 500).Select(i => Math.Sin(i / 25.0) * i)),
            Code = "new Sparkline(Enumerable.Range(0, 500).Select(i => Math.Sin(i / 25.0) * i)).Print();",
        },
        .. Presets.Examples<SparklineStyle>("Sparkline", typeof(SparklineStyles),
            style => new Sparkline(Load).Label("Load").Style(style),
            """
            double[] load = [12, 18, 25, 41, 38, 52, 70, 93, 88, 61, 45, 47, 40, 28, 19, 22];
            new Sparkline(load).Label("Load").Style(STYLE).Print();
            """),
    ];
}
