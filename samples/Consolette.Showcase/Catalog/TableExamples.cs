using Consolette.Theming;
using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Tables: from simple to advanced, then every preset.</summary>
public static class TableExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        new()
        {
            Component = "Table", Name = "From objects",
            Description = "One column per property. Numbers go to the right.",
            Build = _ => Table.From(servers).Build(),
            Code = """
                UI.Table(servers);
                """,
        },
        new()
        {
            Component = "Table", Name = "Row by row",
            Description = "For values that are not in a list yet.",
            Build = _ => new Table("Name", "Score").AddRow("Ann", "95").AddRow("Marty", "87"),
            Code = """
                new Table("Name", "Score")
                    .AddRow("Ann", "95")
                    .AddRow("Marty", "87")
                    .Print();
                """,
        },
        new()
        {
            Component = "Table", Name = "Own columns",
            Description = "Choose the columns, the format and a color that depends on the value.",
            Build = _ => Table.From(servers)
                .Title("Servers")
                .Style(TableStyles.Rounded)
                .Column("Name", s => s.Name)
                .Column("CPU", s => s.Cpu, c => c.Right().Format("0.0").ToneWhen(s => s.Cpu > 90, Tone.Error))
                .Column("Status", s => s.Online, c => c.Show(s => s.Online ? "online" : "offline").ToneWhen(s => !s.Online, Tone.Muted))
                .Build(),
            Code = """
                Table.From(servers)
                    .Title("Servers")
                    .Style(TableStyles.Rounded)
                    .Column("Name", s => s.Name)
                    .Column("CPU", s => s.Cpu, c => c.Right().Format("0.0").ToneWhen(s => s.Cpu > 90, Tone.Error))
                    .Column("Status", s => s.Online, c => c.Show(s => s.Online ? "online" : "offline").ToneWhen(s => !s.Online, Tone.Muted))
                    .Print();
                """,
        },
        new()
        {
            Component = "Table", Name = "Sorted, first three",
            Description = "Sort and limit without touching your list.",
            Build = _ => Table.From(servers)
                .Title("Busiest servers")
                .Column("Name", s => s.Name)
                .Column("CPU", s => s.Cpu)
                .SortByDescending(s => s.Cpu)
                .MaxRows(3)
                .Build(),
            Code = """
                Table.From(servers)
                    .Title("Busiest servers")
                    .Column("Name", s => s.Name)
                    .Column("CPU", s => s.Cpu)
                    .SortByDescending(s => s.Cpu)
                    .MaxRows(3)
                    .Print();
                """,
        },
        new()
        {
            Component = "Table", Name = "Grouped, with totals",
            Description = "Rows in groups and a last row with the sums.",
            Build = _ => Table.From(servers)
                .Column("Region", s => s.Region)
                .Column("Name", s => s.Name)
                .Column("CPU", s => s.Cpu)
                .GroupBy(s => s.Region)
                .Totals()
                .Build(),
            Code = """
                Table.From(servers)
                    .Column("Region", s => s.Region)
                    .Column("Name", s => s.Name)
                    .Column("CPU", s => s.Cpu)
                    .GroupBy(s => s.Region)
                    .Totals()
                    .Print();
                """,
        },
        .. Presets.Of<TableStyle>(typeof(TableStyles)).Select(p => new Example
        {
            Component = "Table", Name = p.Name,
            Description = $"TableStyles.{p.Name}",
            Build = _ => Table.From(servers).Style(p.Style).Build(),
            Code = $"Table.From(servers).Style(TableStyles.{p.Name}).Print();",
        }),
    ];
}
