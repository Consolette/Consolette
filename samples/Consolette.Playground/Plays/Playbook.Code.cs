using System.Diagnostics.CodeAnalysis;
using static Consolette.Playground.Options;

namespace Consolette.Playground;

/// <summary>An order with parts, for the view of objects.</summary>
internal sealed record Order(int Number, DateOnly Day, Buyer Buyer, Product[] Products, string? Note);

/// <summary>Who has ordered.</summary>
internal sealed record Buyer(string Name, string City, string Password);

/// <summary>What was ordered.</summary>
internal sealed record Product(string Sku, int Amount, double Price);

public static partial class Playbook
{
    private const string Order = """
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

    /// <summary>Some code in a language. <c>k.Language</c> is the name of the language.</summary>
    private static Option<string> Source(string name, string language, string code) => new(name, code, "code")
    {
        Above = $"string code = {CodeText.Raw(code)};",
        Words = [("Language(k)", CodeText.Quote(language))],
    };

    private static string Language(Knobs k) => k.Find("Code").Chosen(k["Code"])!.Words[0].To.Trim('"');

    private static Option<string[]> Pair(string name, string before, string after) => new(name, [before, after], "texts")
    {
        Above = $"string before = {CodeText.Raw(before)};\nstring after = {CodeText.Raw(after)};",
        Words = [("k.Pick<string[]>(\"Texts\")[0]", "before"), ("k.Pick<string[]>(\"Texts\")[1]", "after")],
    };

    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(Order))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(Buyer))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties, typeof(Product))]
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The properties of the three types that are shown are kept.")]
    private static ObjectView View(object value) => new(value);

    private static Play[] Code =>
    [
        Play.Of("CodeBlock", k => new CodeBlock(k.Pick<string>("Code"), Language(k)))
            .Choice("Style", Looks<CodeStyle>(typeof(CodeStyles)), (c, style) => c.Style(style), "Pane")
            .Choice("Code",
            [
                Source("C#", "csharp", "public decimal Total(string? coupon)\n{\n    // Every product counts as often as it is in the cart.\n    var sum = items.Sum(item => item.Price * item.Amount);\n    return coupon is null ? sum : sum * 0.9m;\n}"),
                Source("Python", "python", "def greet(name: str) -> str:\n    \"\"\"Says hello.\"\"\"\n    return f\"Hello {name}\"  # friendly\n\nprint(greet(\"Ann\"))"),
                Source("SQL", "sql", "SELECT city, COUNT(*) AS people\nFROM customers -- all of them\nWHERE since > '2026-01-01'\nGROUP BY city;"),
                Source("YAML", "yaml", "server:\n  port: 8080   # the default\n  hosts: [\"a.example.com\", \"b.example.com\"]\n  debug: false"),
            ])
            .Text("Title", "", (c, title) => c.Title(title))
            .Toggle("Line numbers", c => c.LineNumbers())
            .Number("Marked line", 1, 6, (c, line) => c.Highlight(line))
            .Number("First number", 1, 990, (c, line) => c.From(line), 1, step: 10)
            .Toggle("Cut long lines", c => c.Shorten())
            .Number("Width", 20, 100, (c, columns) => c.Width(columns), step: 5),

        Play.Window("JsonView", k => JsonView.From(k.Pick<string>("Json")), j => j.Browse())
            .Choice("Style", Looks<JsonStyle>(typeof(JsonStyles)), (j, style) => j.Style(style))
            .Choice("Json", Options.Texts("json",
                ("An order", Order),
                ("A list", """[{ "name": "api-1", "cpu": 41.5, "ok": true }, { "name": "db-1", "cpu": 78.4, "ok": false }]"""),
                ("With a mistake", "{\n  \"id\": 1041,\n  \"name\": \"Ann\"\n  \"city\": \"London\"\n}")))
            .Number("Levels", 1, 5, (j, levels) => j.Depth(levels))
            .Number("Items of a list", 1, 5, (j, items) => j.MaxItems(items))
            .Toggle("Compact", j => j.Compact())
            .Toggle("Line numbers", j => j.LineNumbers())
            .Text("Secret name", "", (j, name) => j.Hide(name)),

        Play.Of("DiffView", k => DiffView.Of(k.Pick<string[]>("Texts")[0], k.Pick<string[]>("Texts")[1]))
            .Choice("Style", Looks<DiffStyle>(typeof(DiffStyles)), (d, style) => d.Style(style))
            .Choice("Texts",
            [
                Pair("Settings", "name: shop\nport: 8080\ndebug: true", "name: shop\nport: 9090\ndebug: false\nregion: eu"),
                Pair("Code", "public double Total()\n{\n    var sum = items.Sum(item => item.Price);\n    return sum;\n}",
                    "public decimal Total()\n{\n    // with tax\n    var sum = items.Sum(item => item.Price * item.Amount);\n    return sum * 1.25m;\n}"),
                Pair("A sentence", "The backup starts at four and copies all files.", "The nightly backup starts at five and copies all files."),
            ])
            .Text("Title", "", (d, title) => d.Title(title))
            .Number("Lines around", 0, 5, (d, lines) => d.Context(lines))
            .Toggle("Code in colors", d => d.Language("csharp")),

        Play.Of("ExceptionView", k => new ExceptionView(k.Pick<Exception>("Error")))
            .Choice("Style", Looks<ExceptionStyle>(typeof(ExceptionStyles)), (e, style) => e.Style(style))
            .Choice<Exception>("Error",
            [
                new("With a reason", new InvalidOperationException("Purchase 1041 could not be paid.", new TimeoutException("The bank did not answer in 30 seconds.")),
                    "new InvalidOperationException(\"Purchase 1041 could not be paid.\", new TimeoutException(\"The bank did not answer in 30 seconds.\"))"),
                new("One error", new FileNotFoundException("Could not find the file 'shop.json'."), "new FileNotFoundException(\"Could not find the file 'shop.json'.\")"),
                new("Several at once", new AggregateException(new TimeoutException("db-1 does not answer."), new IOException("The disk is full.")),
                    "new AggregateException(new TimeoutException(\"db-1 does not answer.\"), new IOException(\"The disk is full.\"))"),
            ])
            .Toggle("Everything", e => e.Full())
            .Text("Title", "", (e, title) => e.Title(title))
            .Number("Width", 30, 100, (e, columns) => e.Width(columns), step: 5),

        Play.Window("ObjectView", k => View(k.Pick<object>("Object")), o => o.Browse())
            .Choice("Style", Looks<ObjectStyle>(typeof(ObjectStyles)), (o, style) => o.Style(style))
            .Choice<object>("Object",
            [
                new("An order", new Order(1041, new DateOnly(2026, 3, 14), new Buyer("Ann", "London", "secret"), [new Product("A-1", 2, 45), new Product("B-7", 1, 39.9)], null), "order")
                {
                    Above = "var order = new Order(1041, new DateOnly(2026, 3, 14), new Buyer(\"Ann\", \"London\", \"secret\"),\n    [new Product(\"A-1\", 2, 45), new Product(\"B-7\", 1, 39.9)], null);",
                    Below = "record Order(int Number, DateOnly Day, Buyer Buyer, Product[] Products, string? Note);\nrecord Buyer(string Name, string City, string Password);\nrecord Product(string Sku, int Amount, double Price);",
                    Words = [("View(", "new ObjectView(")],
                },
                new("A dictionary", new Dictionary<string, object?> { ["ports"] = (int[])[80, 443, 8080, 9090], ["started"] = new DateOnly(2026, 3, 14), ["proxy"] = null }, "settings")
                {
                    Above = "var settings = new Dictionary<string, object?>\n{\n    [\"ports\"] = new[] { 80, 443, 8080, 9090 }, [\"started\"] = new DateOnly(2026, 3, 14), [\"proxy\"] = null,\n};",
                    Words = [("View(", "new ObjectView(")],
                },
            ])
            .Number("Levels", 1, 6, (o, levels) => o.Depth(levels), 6)
            .Number("Items of a list", 1, 50, (o, items) => o.MaxItems(items), 50)
            .Text("Secret name", "", (o, name) => o.Hide(name))
            .Text("Title", "", (o, title) => o.Title(title)),

        Play.Of("HexView", k => new HexView(k.Pick<byte[]>("Bytes")))
            .Choice("Style", Looks<HexStyle>(typeof(HexStyles)), (h, style) => h.Style(style))
            .Choice<byte[]>("Bytes",
            [
                new("A picture", Convert.FromHexString("89504E470D0A1A0A0000000D49484452000000900000006008020000007DB66C"), "bytes")
                {
                    Above = "byte[] bytes = Convert.FromHexString(\"89504E470D0A1A0A0000000D49484452000000900000006008020000007DB66C\");",
                },
                new("A request", "GET /orders HTTP/1.1\r\nHost: example.com\r\n\r\n"u8.ToArray(), "bytes")
                {
                    Above = "byte[] bytes = \"GET /orders HTTP/1.1\\r\\nHost: example.com\\r\\n\\r\\n\"u8.ToArray();",
                },
                new("Mostly empty", new byte[512], "bytes") { Above = "byte[] bytes = new byte[512];" },
            ])
            .Toggle("Mark the first 8", h => h.Mark(0, 8, "signature"))
            .Toggle("Find line ends", h => h.Find("\r\n"u8, "end of a line", Tone.Warning))
            .Number("Address", 0, 65536, (h, address) => h.Start(address), step: 4096)
            .Number("Rows", 1, 8, (h, rows) => h.MaxRows(rows))
            .Number("Width", 20, 100, (h, columns) => h.Width(columns), step: 5),
    ];
}
