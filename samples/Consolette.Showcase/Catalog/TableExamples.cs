using System.Reflection;
using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Showcase.Catalog;

/// <summary>Tables: one example per built-in style preset, plus a titled table.</summary>
public static class TableExamples
{
    private static readonly string[] Headers = ["Service", "Region", "CPU"];
    private static readonly string[][] Rows =
    [
        ["api-1", "London", "41.5"],
        ["worker-1", "Durham", "12.0"],
        ["cache-1", "Leeds", "63.2"],
    ];

    public static IReadOnlyList<Example> All { get; } =
    [
        .. BuildStyleExamples(),
        new()
        {
            Component = "Table",
            Name = "Titled table",
            Description = "Table.Title adds a caption above the frame.",
            Build = _ => new Table(Headers)
                .AddRows(Rows)
                .WithStyle(TableStyles.Rounded)
                .Title("Fleet status"),
            Code = """
                var table = new Table(["Service", "Region", "CPU"])
                    .AddRows([
                        ["api-1", "London", "41.5"],
                        ["worker-1", "Durham", "12.0"],
                        ["cache-1", "Leeds", "63.2"]
                    ]);
                UI.Print(table.WithStyle(TableStyles.Rounded).WithTitle("Fleet status"));
                """,
        },
    ];

    private static List<Example> BuildStyleExamples()
    {
        var examples = new List<Example>();
        // Names come from the property names of TableStyles, so the list can
        // never drift from the library again.
        foreach (PropertyInfo property in typeof(TableStyles).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (property.PropertyType != typeof(TableStyle) || property.Name == "All") continue;
            TableStyle style = (TableStyle)property.GetValue(null)!;
            string name = property.Name;
            examples.Add(new()
            {
                Component = "Table",
                Name = name,
                Description = $"TableStyles.{name}",
                Build = _ => new Table(Headers)
                    .AddRows(Rows)
                    .WithStyle(style),
                Code = $$"""
                    var table = new Table(["Service", "Region", "CPU"])
                        .AddRows([
                            ["api-1", "London", "41.5"],
                            ["worker-1", "Durham", "12.0"],
                            ["cache-1", "Leeds", "63.2"]
                        ]);
                    UI.Print(table.WithStyle(TableStyles.{{name}}));
                    """,
            });
        }
        return examples;
    }

}