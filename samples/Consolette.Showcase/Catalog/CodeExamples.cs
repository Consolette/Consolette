using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

/// <summary>Code in colors.</summary>
public static class CodeBlockExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("CodeBlock", "With a title", "The code and the name of its language, more is not needed.",
            () => new CodeBlock("""
                var total = cart.Items.Sum(item => item.Price);
                Console.WriteLine($"You pay {total:0.00}");
                """, "csharp").Title("Program.cs")),
        Example.Of("CodeBlock", "Marked lines", "From gives the first line its number, Highlight marks the important ones.",
            () => new CodeBlock("""
                public decimal Total()
                {
                    var sum = Items.Sum(item => item.Price);
                    return sum * 1.25m;
                }
                """, "csharp").LineNumbers().From(10).Highlight(12, 13)),
        Example.Of("CodeBlock", "A note at a mistake", "Line, column and text, like the message of a compiler.",
            () => new CodeBlock("""
                SELECT name, price
                FORM products
                WHERE price > 10
                """, "sql").Note(2, 1, "Do you mean FROM?").Style(CodeStyles.Numbered)),
        Example.Of("CodeBlock", "Only a part", "Only shows a few lines of a long text. The numbers stay right.",
            () => new CodeBlock(program, "csharp").Only(5, 9).Highlight(7).Style(CodeStyles.Editor)),
        Example.Of("CodeBlock", "Many languages", "C#, JSON, XML, HTML, YAML, SQL, shell, PowerShell, Python, JavaScript, TypeScript, Go, Rust and changes.",
            () => new Stack(
                new CodeBlock("""
                    def greet(name: str) -> str:
                        return f"Hello {name}"  # friendly
                    """, "python").Title("greet.py"),
                new CodeBlock("""
                    server:
                      port: 8080   # the default
                      hosts: ["a.example.com", "b.example.com"]
                    """, "yaml").Title("config.yaml"),
                new CodeBlock("""
                    for file in *.log; do
                      gzip "$file" && echo "done: $file"
                    done
                    """, "sh").Title("pack.sh"))),
        Example.Of("CodeBlock", "Cut long lines", "Without Cut a long line goes on in the next row, behind a small sign.",
            () => new CodeBlock("""
                var message = "This line is much longer than the window, so its end is not shown.";
                """, "csharp").Shorten().Width(50)),
        .. Presets.Examples<CodeStyle>("CodeBlock", typeof(CodeStyles), style => new CodeBlock(program, "csharp").Title("Program.cs").Style(style)),
    ];
}

/// <summary>JSON in colors.</summary>
public static class JsonViewExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("JsonView", "From a text", "Any JSON, for example the answer of a web service.",
            () => JsonView.From("""{"id":1041,"paid":true,"total":129.9,"tags":["new","gift"],"note":null}""")),
        Example.Of("JsonView", "From an object", "Any object of your program. In a pipe or a file another program can read it.",
            () => JsonView.From(purchase),
            code: """
                UI.Json(purchase);
                """),
        Example.Of("JsonView", "Only the first levels", "Depth folds what is deeper and says how much there is.",
            () => JsonView.From(json).Depth(1).Title("Order")),
        Example.Of("JsonView", "Compact", "What fits into one row stays in one row.",
            () => JsonView.From(json).Compact()),
        Example.Of("JsonView", "Broken JSON", "It never throws. It shows the text and a mark at the mistake.",
            () => JsonView.From("""
                {
                  "id": 1041,
                  "name": "Ann"
                  "city": "London"
                }
                """)),
        Example.Of("JsonView", "Secrets", "Hide shows dots instead of a value. Items shows only the first items of a list.",
            () => JsonView.From("""{ "user": "ann", "token": "8f3a-11c9", "roles": ["admin", "editor", "reader"] }""").Hide("token").MaxItems(1).Style(JsonStyles.Tree)),
        Movie.Played("JsonView", "With keys", "In a window → opens a group and ← closes it, + opens everything and - closes it. Levels and items that were left out come with the same keys.",
            """
            JsonView.From(json).MaxItems(1).Browse();
            """,
            () => JsonView.From(json).MaxItems(1).Browse(),
            (keys, look) => keys.Look(look).Down().Look(look).Type("-").Look(look).Down().Look(look).Right().Look(look).Type("+").Look(look).Press(ConsoleKey.End).Look(look).Type("q"), still: 2, rows: 14),
        .. Presets.Examples<JsonStyle>("JsonView", typeof(JsonStyles), style => JsonView.From(json).Style(style)),
    ];
}

/// <summary>What changed between two texts.</summary>
public static class DiffViewExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("DiffView", "Two texts", "The changed words inside of a line are marked too.",
            () => DiffView.Of("""
                name: shop
                port: 8080
                debug: true
                """, """
                name: shop
                port: 9090
                debug: false
                region: eu
                """).Title("config.yaml")),
        Example.Of("DiffView", "With the colors of the code", "Language colors the code. The background shows the change.",
            () => DiffView.Of(before, after).Language("csharp").Title("Cart.cs")),
        Example.Of("DiffView", "Few lines around", "Context says how many lines without a change stay. The rest is folded.",
            () => DiffView.Of(before, after).Context(1).Style(DiffStyles.Numbers)),
        Example.Of("DiffView", "A sentence", "Old and new words in one line.",
            () => DiffView.Of("The backup starts at four and copies all files.", "The nightly backup starts at five and copies all files.").Style(DiffStyles.Words)),
        Example.Of("DiffView", "From git", "FromPatch reads what git diff writes, also with many files.",
            () => DiffView.FromPatch("""
                --- a/src/Cart.cs
                +++ b/src/Cart.cs
                @@ -11,3 +11,4 @@ Total
                 {
                -    return sum;
                +    // with tax
                +    return sum * 1.25m;
                 }
                """)),
        Example.Of("DiffView", "Nothing changed", "Then it says so.",
            () => DiffView.Of("port: 8080", "port: 8080").Title("config.yaml")),
        .. Presets.Examples<DiffStyle>("DiffView", typeof(DiffStyles), style => DiffView.Of(before, after).Title("Cart.cs").Style(style)),
    ];
}

/// <summary>Errors that a person can read.</summary>
public static class ExceptionViewExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("ExceptionView", "After a catch", "The message, your own lines, and the error that caused it.",
            () => new ExceptionView(failure),
            code: """
                try
                {
                    throw failure;
                }
                catch (Exception error)
                {
                    UI.Error(error);
                }
                """),
        Example.Of("ExceptionView", "Everything", "Full shows the lines of .NET, namespaces and whole paths.",
            () => new ExceptionView(failure).Full().Style(ExceptionStyles.Pane).Width(64)),
        Example.Of("ExceptionView", "A method that calls itself", "Lines that repeat are shown once, also when there are 100,000 of them.",
            () => new ExceptionView(deep)),
        Example.Of("ExceptionView", "Every crash of a program", "One line at the start: an error that nobody catches is shown like this, and the program ends with exit code 1.",
            () => new ExceptionView(failure).Hide("Shop.Payments.Bank"),
            code: """
                UI.CatchErrors(error => error.Hide("Shop.Payments.Bank")); // the first line of your program

                throw failure;
                """),
        Example.Of("ExceptionView", "Several errors at once", "An error of many tasks shows every one of them.",
            () => new ExceptionView(new AggregateException(new TimeoutException("db-1 does not answer."), new IOException("The disk is full.")))),
        Example.Of("ExceptionView", "In a log", "One row for every error.",
            () => new ExceptionView(failure).Style(ExceptionStyles.OneLine).Title("Last night")),
        Example.Of("ExceptionView", "Beside other parts", "It is a component like all others, so it can stand in a pane.",
            () => new Pane(new ExceptionView(new InvalidOperationException("The cart is empty."))).Title("Checkout")),
        .. Presets.Examples<ExceptionStyle>("ExceptionView", typeof(ExceptionStyles), style => new ExceptionView(failure).Style(style)),
    ];
}

/// <summary>Objects with everything in them.</summary>
public static class ObjectViewExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("ObjectView", "Any object", "Dump writes the object and gives it back, so it fits into any line of code.",
            () => new ObjectView(purchase),
            code: """
                double first = UI.Dump(purchase).Products[0].Price;
                """),
        Example.Of("ObjectView", "Without secrets", "Hide shows dots instead of a value, on every level.",
            () => new ObjectView(purchase).Hide("Password").Style(ObjectStyles.Compact)),
        Example.Of("ObjectView", "Only the first level", "Depth folds what is deeper.",
            () => new ObjectView(purchase).Depth(1)),
        Example.Of("ObjectView", "Lists and dictionaries", "Items says how many items of a list are shown.",
            () => new ObjectView(new Dictionary<string, object?> { ["ports"] = new[] { 80, 443, 8080, 9090 }, ["started"] = new DateOnly(2026, 3, 14), ["proxy"] = null }).MaxItems(3)),
        Example.Of("ObjectView", "A quick look", "An object without a name is good for a few values.",
            () => new ObjectView(new { Host = "api-1", Cpu = 41.5, Online = true }).Title("Now")),
        Movie.Played("ObjectView", "With keys", "In a window the arrows open and close the parts of the object. OnChoose gets the path and the value.",
            """
            new ObjectView(purchase).Depth(1).Browse();
            """,
            () => new ObjectView(purchase).Depth(1).Browse(),
            (keys, look) => keys.Look(look).Down(2).Look(look).Right().Look(look).Right().Look(look).Type("+").Look(look).Type("-").Look(look).Type("q"), still: 2, rows: 14),
        .. Presets.Examples<ObjectStyle>("ObjectView", typeof(ObjectStyles), style => new ObjectView(purchase).Style(style)),
    ];
}

/// <summary>Texts that are written in Markdown.</summary>
public static class MarkdownExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Markdown", "A short text", "Bold, italic, code, links and lists.",
            () => new Markdown("""
                Version **2.0** is ready. Read the [notes](https://example.com/notes).

                - *faster* start
                - new command `backup --all`
                - ~~old settings~~
                """)),
        Example.Of("Markdown", "Notes and warnings", "Messages as on the big code pages.",
            () => new Markdown("""
                > [!NOTE]
                > The backup starts at **04:00**.

                > [!WARNING]
                > The disk is almost full.
                """)),
        Example.Of("Markdown", "Tasks and quotes", "Lists can stand in lists.",
            () => new Markdown("""
                - [x] Write the code
                - [ ] Write the tests
                  1. small ones
                  2. big ones

                > A backup that nobody tested is not a backup.
                """)),
        Example.Of("Markdown", "Addresses for paper", "Addresses writes them behind the links.",
            () => new Markdown("See [the guide](https://example.com/guide) and <https://example.com>.").Addresses()),
        Example.Of("Markdown", "A text that grows", "Append adds text while it comes in, for example from a chat. It works in a live area too.",
            () => new Markdown("## Answer").Append("\nThe port is ").Append("`8080`").Append(" and not **80**.")),
        Example.Of("Markdown", "Boxes and arrows", "A block of mermaid with a graph or a flowchart is drawn. Pictures in the folder of a file are shown too.",
            () => new Markdown("""
                ```mermaid
                flowchart LR
                  Code --> Review
                  Review -->|good| Merge
                ```
                """)),
        Example.Of("Markdown", "A table of contents", "Contents gives the headings as a tree.",
            () => new Markdown(readme).Contents()),
        .. WorkExamples.Texts,
        Example.Of("Markdown", "Your own look", "Start from a preset and change what you want.",
            () => new Markdown("# Menu\n- soup\n- bread").Style(MarkdownStyles.Quiet with { Heading = MarkdownHeading.Filled, Bullets = "→" })),
        .. Presets.Examples<MarkdownStyle>("Markdown", typeof(MarkdownStyles), style => new Markdown(readme).Style(style)),
    ];
}

/// <summary>The path of a file.</summary>
public static class TextPathExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("TextPath", "A path", "Folders and name have their own colors.",
            () => new TextPath("/home/ann/shop/src/Payments/Checkout.cs")),
        Example.Of("TextPath", "Too long for the window", "Folders in the middle are left out. The start and the name stay.",
            () => new TextPath("/home/ann/projects/2026/shop/src/Payments/Providers/Checkout.cs").Width(40)),
        Example.Of("TextPath", "With a line", "The way most editors read it.",
            () => new TextPath("src/Payments/Checkout.cs").Line(42)),
        Example.Of("TextPath", "Your own sign", "Any text can stand between the parts.",
            () => new TextPath("Settings/Network/Proxy").Separator(" → ")),
        Example.Of("TextPath", "Windows and web", "The path keeps its own sign.",
            () => new Stack(new TextPath(@"C:\Users\ann\report.xlsx"), new TextPath("https://example.com/shop/orders/1041"))),
        Example.Of("TextPath", "In a table", "It gets shorter with its column.",
            () => new Table("File", "Lines")
                .Column("Lines", c => c.Right())
                .Row(new TextPath("src/Payments/Checkout.cs").Style(PathStyles.Quiet), 212)
                .Row(new TextPath("src/Cart.cs").Style(PathStyles.Quiet), 87)),
        .. Presets.Examples<PathStyle>("TextPath", typeof(PathStyles), style => new TextPath("/home/ann/shop/src/Payments/Checkout.cs").Line(42).Style(style)),
    ];
}
