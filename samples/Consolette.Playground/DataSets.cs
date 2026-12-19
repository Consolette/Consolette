namespace Consolette.Playground;

/// <summary>One row of a data set. In the code that is shown the type and its parts have real names, for example Server, City and Cpu.</summary>
internal sealed record Item(string Name, string Group, double Value);

/// <summary>Small real data for tables and charts.</summary>
internal static class DataSets
{
    /// <summary>The name of the knob that chooses the data.</summary>
    public const string Knob = "Data";

    public static IReadOnlyList<Option<Item[]>> All { get; } =
    [
        Set("Servers", "servers", "Server", ("City", "City"), ("Cpu", "CPU"),
            new("api-1", "London", 41.5), new("api-2", "London", 93.1), new("worker-1", "Durham", 12), new("worker-2", "Durham", 0),
            new("cache-1", "Leeds", 63.2), new("db-1", "Bolton", 78.4)),
        Set("Cities", "towns", "Town", ("Country", "Country"), ("Size", "km²"),
            new("London", "England", 1572), new("Leeds", "England", 551.7), new("Bristol", "England", 110),
            new("Vienna", "Austria", 414.8), new("Graz", "Austria", 127.6), new("Edinburgh", "Scotland", 263.4)),
        Set("Weather", "months", "Month", ("Season", "Season"), ("Degrees", "°C"),
            new("January", "Winter", -3.5), new("March", "Spring", 7.2), new("May", "Spring", 16.8), new("July", "Summer", 23.4),
            new("September", "Autumn", 17.1), new("November", "Autumn", 6.3)),
        Set("Shop", "products", "Product", ("Kind", "Kind"), ("Price", "Price"),
            new("Desk lamp", "Light", 24.9), new("Office chair", "Furniture", 189), new("Notebook", "Paper", 3.5),
            new("Monitor", "Screen", 249), new("Coffee mug", "Kitchen", 8.9)),
    ];

    private static Option<Item[]> Set(string name, string variable, string type, (string Name, string Head) group, (string Name, string Head) value, params Item[] items)
    {
        var rows = new List<string>();
        foreach (Item[] pair in items.Chunk(2))
            rows.Add("    " + string.Join(", ", pair.Select(i => $"new({CodeText.Quote(i.Name)}, {CodeText.Quote(i.Group)}, {CodeText.Number(i.Value)})")) + ",");
        return new Option<Item[]>(name, items, variable)
        {
            Above = $"{type}[] {variable} =\n[\n{string.Join('\n', rows)}\n];",
            Below = $"record {type}(string Name, string {group.Name}, double {value.Name});",
            Words =
            [
                ("k.Items", variable), ("x.Group", "x." + group.Name), ("x.Value", "x." + value.Name), ("<Item>", $"<{type}>"),
                ("k.Head(1)", CodeText.Quote(group.Head)), ("k.Head(2)", CodeText.Quote(value.Head)),
                ("Item ", type + " "),
            ],
        };
    }

    /// <summary>The headings of the second and third column.</summary>
    public static string Head(this Knobs k, int column) =>
        k.Find(Knob).Chosen(k[Knob])!.Words.First(word => word.From == $"k.Head({column})").To.Trim('"');
}
