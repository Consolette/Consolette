using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Components side by side.</summary>
public static class ColumnsExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Columns", "Table and tree", "Any two components side by side.",
            () => new Columns(
                Table.From(servers.Take(3).Select(s => new { s.Name, s.Region })),
                Tree.From(project, f => f.Name, f => f.Children))),
        Example.Of("Columns", "Text", "Text breaks inside its column.",
            () => new Columns()
                .Add("Consolette measures every part and gives each one the width it needs.")
                .Add("When the window is too narrow, the last parts move below the first ones.")),
        Example.Of("Columns", "Below each other", "Stack is the same for rows, with a gap when you want one.",
            () => new Columns(
                new Stack(UI.Line().Accent("London"), UI.Line("api-1"), UI.Line("api-2")),
                new Stack(UI.Line().Accent("Durham"), UI.Line("worker-1"), UI.Line("worker-2")))
                .Gap(6)),
        Example.Of("Columns", "As many as fit", "Many short texts in even columns, sorted from top to bottom.",
            () => new Columns(["London", "Leeds", "Durham", "Bolton", "Lewes", "Bury", "Stoke on Trent", "Plymouth", "Derby", "Blackpool", "Brighton"]).Auto()),
        Example.Of("Columns", "Chart beside numbers", "The chart gets the room that is left.",
            () => new Columns(
                new KeyValueList()
                    .Add("Servers", servers.Length)
                    .Add("Online", servers.Count(s => s.Online))
                    .Add("Average", servers.Average(s => s.Cpu)),
                BarChart.From(servers.Take(3), s => s.Name, s => s.Cpu))
                .Style(ColumnsStyles.Divided)),
        .. Presets.Examples<ColumnsStyle>("Columns", typeof(ColumnsStyles),
            style => new Columns().Add("Build\n12 projects").Add("Tests\n334 passed").Add("Package\n1.2 MB").Style(style)),
    ];
}

/// <summary>Names and values.</summary>
public static class KeyValueListExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("KeyValueList", "From an object", "One line for every property.",
            () => KeyValueList.From(servers[0])),
        Example.Of("KeyValueList", "Line by line", "With a color where it helps.",
            () => new KeyValueList()
                .Title("shop.example.com")
                .Add("Certificate", "ends in 5 days", Tone.Warning)
                .Add("Uptime", "99.98%", Tone.Success)
                .Add("Requests", 1204380)),
        Example.Of("KeyValueList", "From a dictionary", "One line for every entry.",
            () => KeyValueList.From(new Dictionary<string, int> { ["London"] = 2, ["Durham"] = 2, ["Leeds"] = 1 }).Style(KeyValueListStyles.Colon),
            code: """
                var regions = new Dictionary<string, int> { ["London"] = 2, ["Durham"] = 2, ["Leeds"] = 1 };
                KeyValueList.From(regions).Style(KeyValueListStyles.Colon).Print();
                """),
        Example.Of("KeyValueList", "Components as values", "A badge, a bar, a small chart or a text with colors.",
            () => new KeyValueList()
                .Add("State", new Badge("online", Tone.Success))
                .Add("Memory", new ProgressBar("", 62))
                .Add("Last hour", new Sparkline(3, 5, 9, 6, 7, 12, 8))
                .Add("Owner", UI.Markup("<accent>Ann</>, since 2026"))),
        Example.Of("KeyValueList", "Long values", "A long value breaks in its own column. In a narrow window it moves below its name.",
            () => new KeyValueList()
                .Add("Name", "billing")
                .Add("Description", "Writes the invoices at the end of the month and sends them to the customers by e-mail.")
                .Style(KeyValueListStyles.Right)),
        .. Presets.Examples<KeyValueListStyle>("KeyValueList", typeof(KeyValueListStyles),
            style => KeyValueList.From(servers[0]).Title("Server").Style(style)),
    ];
}

/// <summary>One important number.</summary>
public static class StatCardExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("StatCard", "A number", "Thousands get a separator by themselves.",
            () => new StatCard("Requests today", 1204380)),
        Example.Of("StatCard", "Change and trend", "Up is green, the bars show the last values.",
            () => new StatCard("Orders", 1420).Change(6.8).Trend(820, 932, 901, 934, 1290, 1330, 1420).Note("last 7 days"),
            code: """
                new StatCard("Orders", 1420)
                    .Change(6.8)
                    .Trend(820, 932, 901, 934, 1290, 1330, 1420)
                    .Note("last 7 days")
                    .Print();
                """),
        Example.Of("StatCard", "Down is good", "Fewer errors are better, so down is green.",
            () => new StatCard("Errors", 3).Change(-40, downIsGood: true)),
        Example.Of("StatCard", "A row of cards", "Columns puts them side by side, below each other when the window is narrow.",
            () => new Columns(
                new StatCard("Orders", 1420).Change(6.8),
                new StatCard("Revenue", "€ 18,204").Change(-2.1),
                new StatCard("Errors", 3).Change(-40, downIsGood: true))
                .Gap(1)),
        .. Presets.Examples<StatCardStyle>("StatCard", typeof(StatCardStyles),
            style => new StatCard("Orders", 1420).Change(6.8).Trend(820, 932, 901, 934, 1290, 1330, 1420).Style(style)),
    ];
}

/// <summary>Very small charts.</summary>
public static class SparklineExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Sparkline", "Values", "Only the numbers, the scale comes from them.",
            () => new Sparkline(3, 5, 9, 6, 7, 12, 8, 4)),
        Example.Of("Sparkline", "With numbers", "A name on the left, the last, lowest and highest value on the right.",
            () => new Sparkline(load).Label("CPU").ShowNumbers(),
            code: """
                double[] load = [12, 18, 25, 41, 38, 52, 70, 93, 88, 61, 45, 47, 40, 28, 19, 22];
                new Sparkline(load).Label("CPU").ShowNumbers().Print();
                """),
        Example.Of("Sparkline", "From objects", "Say which property is the value.",
            () => Sparkline.From(servers, s => s.Cpu).Label("CPU of all servers")),
        Example.Of("Sparkline", "Many values", "500 values in one line: every column shows an average.",
            () => new Sparkline(Enumerable.Range(0, 500).Select(i => Math.Sin(i / 25.0) * i))),
        .. Presets.Examples<SparklineStyle>("Sparkline", typeof(SparklineStyles),
            style => new Sparkline(load).Label("Load").Style(style)),
    ];
}
