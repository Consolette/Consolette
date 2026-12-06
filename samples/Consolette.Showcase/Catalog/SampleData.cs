namespace Consolette.Showcase.Catalog;

public sealed record Server(string Name, string Region, double Cpu, bool Online);
public sealed record Folder(string Name, params Folder[] Children);

public static class SampleData
{
    public static readonly Server[] servers =
    [
        new("api-1", "London", 41.5, true), new("api-2", "London", 93.1, true), new("worker-1", "Durham", 12.0, true),
        new("worker-2", "Durham", 0, false), new("cache-1", "Leeds", 63.2, true), new("db-1", "Bolton", 78.4, true),
    ];

    public static readonly Folder project =
        new("shop", [new("src", [new("Cart.cs"), new("Checkout.cs")]), new("tests", [new("CartTests.cs")]), new("README.md")]);

    public static readonly double[] load = [12, 18, 25, 41, 38, 52, 70, 93, 88, 61, 45, 47, 40, 28, 19, 22];
}
