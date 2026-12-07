namespace Consolette.Showcase.Catalog;

public sealed record Server(string Name, string Region, double Cpu, bool Online);
public sealed record Folder(string Name, params Folder[] Children);
public sealed record Load(DateTime Time, double Cpu, double Memory);
public sealed record Visit(DayOfWeek Day, int Hour, int Count);
public sealed record Request(double Size, double Time, bool Cached);
public sealed record Suite(string Name, int Passed, int Failed, int Skipped);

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

    // One day of a server, a value every ten minutes.
    public static readonly Load[] day =
        [.. Enumerable.Range(0, 144).Select(i => new Load(new DateTime(2026, 12, 28).AddMinutes(i * 10),
            Math.Round(46 - 34 * Math.Cos(i / 23.0) + 9 * Math.Sin(i / 4.0) + 4 * Math.Sin(i * 1.7), 1), Math.Round(38 + i / 6.0 + 4 * Math.Sin(i / 9.0), 1)))];

    public static readonly Visit[] visits =
        [.. from day in Enumerable.Range(0, 7) from hour in Enumerable.Range(8, 12)
            select new Visit((DayOfWeek)((day + 1) % 7), hour, (day < 5 ? 34 : 9) + (int)((day < 5 ? 30 : 7) * Math.Sin((hour - 6) / 2.2)) + day * hour % 7)];

    public static readonly Request[] requests =
        [.. Enumerable.Range(1, 60).Select(i => new Request(i * 37 % 100, 20 + i * 37 % 100 * (i % 3 == 0 ? 0.4 : 1.5) + i * 53 % 29, i % 3 == 0))];

    public static readonly Suite[] suites = [new("Unit", 120, 4, 2), new("Web", 61, 18, 0), new("Database", 33, 0, 9)];

    // The commits of a day: busy weeks, quiet weeks and free weekends.
    public static double? Commits(DateOnly date) =>
        date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 0 : Math.Max(0, Math.Round((date.DayNumber * 31 % 11) * (0.6 + 0.6 * Math.Sin(date.DayOfYear / 24.0))));
}
