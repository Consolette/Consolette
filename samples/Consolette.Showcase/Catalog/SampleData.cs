namespace Consolette.Showcase.Catalog;

public sealed record Server(string Name, string Region, double Cpu, bool Online);
public sealed record Folder(string Name, params Folder[] Children);
public sealed record Load(DateTime Time, double Cpu, double Memory);
public sealed record Visit(DayOfWeek Day, int Hour, int Count);
public sealed record Request(double Size, double Time, bool Cached);
public sealed record Suite(string Name, int Passed, int Failed, int Skipped);
public sealed record Buyer(string Name, string City, string Password);
public sealed record Product(string Sku, int Amount, double Price);
public sealed record Sale(int Number, DateOnly Day, string Customer, string City, string Product, int Amount, double Total, bool Paid);
public sealed record Purchase(int Number, DateOnly Day, Buyer Buyer, Product[] Products, string? Note);

/// <summary>An error with a fixed stack trace, so that every picture of it is the same.</summary>
public sealed class PaymentException(string message, string trace, Exception? cause = null) : Exception(message, cause)
{
    public override string StackTrace => trace;
}

public static class SampleData
{
    public static readonly Server[] servers =
    [
        new("api-1", "London", 41.5, true), new("api-2", "London", 93.1, true), new("worker-1", "Durham", 12.0, true),
        new("worker-2", "Durham", 0, false), new("cache-1", "Leeds", 63.2, true), new("db-1", "Bolton", 78.4, true),
    ];

    public static readonly Folder project =
        new("shop", [new("src", [new("Cart.cs"), new("Checkout.cs")]), new("tests", [new("CartTests.cs")]), new("README.md")]);

    public static readonly string[] cities = ["London", "Leeds", "Durham", "Bolton", "Bury"];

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

    public static readonly FileItem[] files =
    [
        new("photos/2025/snow.jpg", 2_400_000, new(2025, 1, 12)), new("photos/2026/beach.jpg", 3_100_000, new(2026, 8, 2)),
        new("photos/cat.png", 840_000, new(2026, 3, 9)), new("photos/img2.png", 48_200, new(2026, 5, 20)), new("photos/img10.png", 51_700, new(2026, 5, 21)),
        new("photos/.thumbs/cat.png", 4_100, new(2026, 3, 9)), new("photos/notes.txt", 820, new(2026, 9, 14)),
    ];

    public static readonly Suite[] suites = [new("Unit", 120, 4, 2), new("Web", 61, 18, 0), new("Database", 33, 0, 9)];

    // The commits of a day: busy weeks, quiet weeks and free weekends.
    public static double? Commits(DateOnly date) =>
        date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 0 : Math.Max(0, Math.Round((date.DayNumber * 31 % 11) * (0.6 + 0.6 * Math.Sin(date.DayOfYear / 24.0))));
    public static readonly Purchase purchase =
        new(1041, new DateOnly(2026, 3, 14), new Buyer("Ann", "London", "secret"), [new("A-1", 2, 45), new("B-7", 1, 39.9)], null);

    // The sales of a year. They come from a formula, so they are the same on every computer.
    private static readonly string[] Customers = ["Ann Walker", "Evan Smith", "Marty Baker", "Peter Moore", "Luke Jones", "Mia Nolan", "Kevin Kingsley", "Louise Vaughan", "Brian Mason", "Sara Tyler", "Jason Perry"];
    private static readonly string[] Cities = ["London", "Leeds", "Durham", "Bolton", "Lewes", "Bury", "London"];
    private static readonly (string Name, double Price)[] Products = [("Desk lamp", 39.9), ("Office chair", 189), ("Notebook", 4.5), ("Monitor", 249), ("Keyboard", 79), ("Coffee mug", 8.9), ("Headphones", 129), ("Cable", 12.5)];
    public static readonly Sale[] sales =
        [.. from i in Enumerable.Range(0, 480) let product = Products[i * 5 % 8] let amount = 1 + i * i % 7
            select new Sale(1000 + i, new DateOnly(2026, 1, 2).AddDays(i * 3 / 4), Customers[i * 7 % 11], Cities[i * 7 % 11 % 7], product.Name, amount, product.Price * amount, i % 13 != 4)];

    // Three hundred lines of a log.
    public static readonly string serverLog = string.Join('\n', from i in Enumerable.Range(0, 300)
                                                                let what = i % 23 == 9 ? "ERROR The bank did not answer in 30 seconds, the payment is tried again" : i % 11 == 6 ? $"WARN  The memory is {80 + i % 17} % full" : $"INFO  GET /products/{100 + i * 37 % 900} took {8 + i * 13 % 90} ms"
                                                                select $"{new TimeOnly(9, 0).Add(TimeSpan.FromSeconds(i * 7)):HH:mm:ss} {what}");

    public const string program = """
        using Consolette;

        // Shows how busy every server is.
        var chart = new BarChart().Title("CPU");
        foreach (Server server in await LoadAsync("eu"))
        {
            if (server.Cpu > 75) UI.Warn($"{server.Name} is busy");
            chart.Bar(server.Name, server.Cpu);
        }

        chart.Print();
        """;

    public const string json = """
        {
          "id": 1041,
          "customer": { "name": "Ann", "city": "London", "vip": true },
          "tags": ["new", "paid"],
          "products": [
            { "sku": "A-1", "amount": 2, "price": 45.0 },
            { "sku": "B-7", "amount": 1, "price": 39.9 }
          ],
          "note": null
        }
        """;

    public const string before = """
        public double Total()
        {
            var sum = items.Sum(item => item.Price);
            return sum;
        }

        public void Clear() => items.Clear();
        """;

    public const string after = """
        public decimal Total(string? coupon)
        {
            // Every product counts as often as it is in the cart.
            var sum = items.Sum(item => item.Price * item.Amount);
            return coupon is null ? sum : sum * 0.9m;
        }

        public void Clear() => items.Clear();
        """;

    public const string readme = """
        # Backup tool

        Copies your files to a **second place** every night. It is *small*, `fast`
        and works on [every system](https://example.com/systems).

        ## Start

        1. Install the tool.
        2. Choose a folder:
           - your documents
           - your pictures
        3. Run it once.

        ```csharp
        // Every night at two.
        await backup.RunAsync(at: "02:00");
        ```

        > [!TIP]
        > Try it first with a small folder.

        ### What it copies

        | Folder    | Files |    Size |
        |:----------|------:|--------:|
        | Documents | 1,204 |  2.1 GB |
        | Pictures  | 8,311 | 41.7 GB |

        - [x] Copy new files
        - [ ] Copy to the cloud
        """;

    public static readonly PaymentException failure = new("Purchase 1041 could not be paid.", """
           at Shop.Payments.Checkout.Pay(Purchase purchase, String currency) in /home/ann/shop/src/Payments/Checkout.cs:line 42
           at System.Threading.Tasks.Task.Execute()
           at System.Threading.ThreadPoolWorkQueue.Dispatch()
           at Shop.Program.Main(String[] args) in /home/ann/shop/src/Program.cs:line 12
        """, new PaymentException("The bank did not answer in 30 seconds.", """
           at System.Net.Http.HttpClient.SendAsync(HttpRequestMessage request)
           at Shop.Payments.Bank.Send(Payment payment) in /home/ann/shop/src/Payments/Bank.cs:line 88
        """));

    // A folder that is in itself, found by a method that calls itself.
    public static readonly PaymentException deep = new("The folders go on without an end.", string.Join('\n',
    [
        .. Enumerable.Repeat("""
               at Shop.Files.Scanner.Read(Folder folder) in /home/ann/shop/src/Files/Scanner.cs:line 27
               at Shop.Files.Scanner.ReadAll(IEnumerable`1 folders) in /home/ann/shop/src/Files/Scanner.cs:line 35
            """, 4218),
        "   at Shop.Program.Main(String[] args) in /home/ann/shop/src/Program.cs:line 12",
    ]));
}
