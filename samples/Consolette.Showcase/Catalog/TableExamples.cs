using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Tables: from simple to advanced, then every preset.</summary>
public static class TableExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Table", "From objects", "One column per property. Numbers go to the right.",
            () => Table.From(servers), code: "UI.Table(servers);"),
        Example.Of("Table", "Row by row", "For values that are not in a list yet. Any type is fine.",
            () => new Table("Name", "Score", "Passed")
                .Row("Ann", 95, true)
                .Row("Marty", 47.5, false)),
        Example.Of("Table", "Own columns", "Choose the columns, the format and a color that depends on the value.",
            () => Table.From(servers)
                .Title("Servers")
                .Style(TableStyles.Rounded)
                .Column("Name", s => s.Name)
                .Column("CPU", s => s.Cpu, c => c.Right().Format("0.0").ToneWhen(s => s.Cpu > 90, Tone.Error))
                .Column("Status", s => s.Online, c => c.Show(s => s.Online ? "online" : "offline").ToneWhen(s => !s.Online, Tone.Muted))),
        Example.Of("Table", "Sizes, times and money", "Bytes, Duration, Short and Money write a number for reading. The totals too.",
            () => Table.From(new[]
                {
                    (Name: "photos.tar", Size: 5_234_567_890L, Took: TimeSpan.FromMinutes(92), Price: 12.25m),
                    (Name: "notes.zip", Size: 48_200L, Took: TimeSpan.FromMilliseconds(340), Price: 0.4m),
                })
                .Column("Backup", b => b.Name)
                .Column("Size", b => b.Size, c => c.Bytes())
                .Column("Took", b => b.Took, c => c.Duration())
                .Column("Price", b => b.Price, c => c.Money("€"))
                .Totals()),
        Example.Of("Table", "Any list", "Texts, numbers, pairs and dictionaries are fine too.",
            () => new Columns(
                Table.From(["London", "Leeds"]),
                Table.From([("api-1", 41.5), ("db-1", 0.042)]),
                Table.From([new Dictionary<string, object> { ["Name"] = "Ann", ["Age"] = 31 }]))
                .Gap(6)),
        Example.Of("Table", "Sorted, first three", "Filter, sort and limit without touching your list.",
            () => Table.From(servers)
                .Title("Busiest servers")
                .Column("Name", s => s.Name)
                .Column("CPU", s => s.Cpu)
                .Where(s => s.Online)
                .SortByDescending(s => s.Cpu)
                .MaxRows(3)),
        Example.Of("Table", "Grouped, with totals", "Rows in groups and a last row with the sums.",
            () => Table.From(servers)
                .Column("Name", s => s.Name)
                .Column("CPU", s => s.Cpu)
                .GroupBy(s => s.Region)
                .Totals()
                .Style(TableStyles.ReportRounded)),
        Example.Of("Table", "Components in cells", "A cell can hold every component: a bar, a badge, a chart, another table.",
            () => new Table("Service", "Load", "Last hour", "State")
                .Row("api", new ProgressBar(value: 41).Style(ProgressBarStyles.Gradient), new Sparkline(3, 5, 9, 6, 7, 12, 8), new Badge("ok", Tone.Success))
                .Row("worker", new ProgressBar(value: 93).Style(ProgressBarStyles.Traffic), new Sparkline(1, 2, 4, 8, 9, 11, 12), new Badge("busy", Tone.Warning))
                .Style(TableStyles.RoundedLines)),
        Example.Of("Table", "Cells over several columns", "Span joins cells, Section starts a new part.",
            () => new Table("Item", "Count", "Price")
                .Section("Hardware")
                .Row("Laptop", 2, "2,400.00")
                .Row("Screen", 4, "960.00")
                .Section("Services")
                .Row(new TableCell("The contract is not signed yet").Span(3).Center().Tone(Tone.Warning))
                .Footer("Total", 6, "3,360.00")
                .Style(TableStyles.Grid)),
        Example.Of("Table", "Fixed and flexible columns", "Share gives a column the room that is left, Shorten keeps it in one line.",
            () => new Table("Time", "Message", "Host")
                .Column("Message", c => c.Share().Shorten())
                .Column("Host", c => c.Right().Tone(Tone.Muted))
                .Row("10:41", "The nightly backup copied 1,204 files to the second location", "db-1")
                .Row("10:42", "Ready", "api-1")
                .Width(60)
                .Expand()),
        Example.Of("Table", "From CSV", "The first line becomes the header.",
            () => Table.FromCsv("name,size,changed\nCart.cs,4096,today\nCheckout.cs,812,yesterday")),
        Example.Of("Table", "From JSON", "A list of objects becomes rows. Missing values show a dash.",
            () => Table.FromJson("""[{"name":"api-1","cpu":41.5,"ok":true},{"name":"db-1","cpu":78.4}]""")
                .Style(TableStyles.Rounded)),
        .. Presets.Examples<TableStyle>("Table", typeof(TableStyles), style => Table.From(servers).Style(style)),
    ];
}
