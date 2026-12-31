namespace Consolette.Showcase.Catalog;

/// <summary>Programs with commands and options.</summary>
public static class AppExamples
{
    private sealed record Server(string Host, int Port);

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("App", "Commands", "Every command is one block. The help page is made from it.",
            () => UI.App("shop", "Manages a small shop")
                .Command("add|new", "Adds an item", c => c.Argument<string>("name", "Its name").Do(name => UI.Ok(name)))
                .Command("list", "Shows all items", c => c.Do(() => UI.Say("Nothing here")))
                .Example("shop add \"Red apples\"", "A name with spaces needs quotes")
                .Help(),
            code: """
                var app = UI.App("shop", "Manages a small shop")
                    .Command("add|new", "Adds an item", c => c
                        .Argument<string>("name", "Its name")
                        .Do(name => UI.Ok(name)))
                    .Command("list", "Shows all items", c => c
                        .Do(() => UI.Say("Nothing here")))
                    .Example("shop add \"Red apples\"", "A name with spaces needs quotes");
                app.Run(args);
                """),
        Example.Of("App", "Values with types", "Each one becomes a parameter of Do. Without a fallback it must be given.",
            () => UI.App("backup", "Copies a folder")
                .Argument<DirectoryInfo>("source", "What to copy").Folder(exists: true)
                .Option("wait|w", "Time between two copies", TimeSpan.FromMinutes(90))
                .Options<string>("skip", "Names to leave out")
                .Flag("force|f", "Also when nothing changed")
                .Do((source, wait, skip, force) => UI.Ok(source.Name))
                .Help(),
            code: """
                UI.App("backup", "Copies a folder")
                    .Argument<DirectoryInfo>("source", "What to copy").Folder(exists: true)
                    .Option("wait|w", "Time between two copies", TimeSpan.FromMinutes(90))
                    .Options<string>("skip", "Names to leave out")
                    .Flag("force|f", "Also when nothing changed")
                    .Do((source, wait, skip, force) => UI.Ok(source.Name))
                    .Run(["--help"]);
                """),
        Example.Of("App", "Options that belong together", "Group makes one value of them, and several commands can use the same group.",
            () => UI.App("ping", "Asks a server")
                .Group("Server", g => g
                    .Option("host", "Its name", "localhost")
                    .Option("port|p", "Its port", 443).FromEnvironment("PING_PORT")
                    .As((host, port) => new Server(host, port)))
                .Do(server => UI.Ok($"{server.Host} answers"))
                .Help(),
            code: """
                UI.App("ping", "Asks a server")
                    .Group("Server", g => g
                        .Option("host", "Its name", "localhost")
                        .Option("port|p", "Its port", 443).FromEnvironment("PING_PORT")
                        .As((host, port) => (Host: host, Port: port)))
                    .Do(server => UI.Ok($"{server.Host} answers"))
                    .Run(["--help"]);
                """),
        Example.Of("App", "Options for every command", "Options of the program work before and behind the command. Before runs first.",
            () => UI.Ansi(Notes().Test("list --theme nord -v").Output),
            code: """
                var app = UI.App("notes", "Keeps short notes")
                    .Option<string?>("theme", "Colors", null).OneOf("nord", "paper")
                    .Count("verbose|v", "Says more")
                    .Before((theme, level) => UI.Say($"theme {theme}, level {level}"))
                    .Command("list", "Shows all notes", c => c
                        .Do(() => UI.Ok("3 notes")));
                app.Run(["list", "--theme", "nord", "-v"]);
                """),
        Example.Of("App", "Mistakes", "Wrong words get an explanation and the exit code 2. Test runs a line in memory.",
            () => UI.Ansi(Deploy().Test("deploy --traget production").Errors),
            code: """
                var app = UI.App("site", "Works with a website")
                    .Command("deploy", "Brings it online", c => c
                        .Option("target", "Where to", "test").OneOf("test", "production")
                        .Do(target => UI.Ok($"Online: {target}")));
                UiAppResult result = app.Test("deploy --traget production");
                UI.Say(result.Errors);
                """),
        Example.Of("App", "Data for other programs", "With --json tables, lists and trees come out as JSON. Titles and messages go to the error stream.",
            () => UI.Line(Stock().Test("list --json").Output),
            code: """
                var app = UI.App("shop", "Manages a small shop")
                    .Json()
                    .Command("list", "Shows all items", c => c.Do(() =>
                    {
                        UI.Heading("In the shop");
                        UI.Table(["Item", "In stock"], [["Apple", 3], ["Pear", 12]]);
                    }));
                app.Run(["list", "--json"]);
                """),
        Example.Of("App", "A description for programs", "With --help --json another program reads what a command takes, in the words of JSON Schema.",
            () => JsonView.From(Stock().Test("add --help --json").Output),
            code: """
                var app = UI.App("shop", "Manages a small shop")
                    .Json()
                    .Command("add", "Adds an item", c => c
                        .Argument<string>("name", "Its name")
                        .Option("count|n", "How many", 1).Range(1, 100)
                        .Do((name, count) => UI.Ok($"{count} x {name}")));
                app.Run(["add", "--help", "--json"]);
                """),
        Example.Of("App", "Tools for AI agents", "With .Mcp() an AI agent uses every command as a tool. Typed by a person, shop mcp says what the agent needs.",
            () => new Typed(() => Tools().Run(["mcp"])),
            code: """
                UI.App("shop", "Manages a small shop")
                    .Json()
                    .Mcp()
                    .Command("list", "Shows all items", c => c
                        .ReadOnly()
                        .Do(() => UI.Table(["Item", "In stock"], [["Apple", 3], ["Pear", 12]])))
                    .Command("remove", "Takes an item away", c => c
                        .Argument<string>("name", "Its name")
                        .Do(name => UI.Ok($"{name} is gone")))
                    .Run(["mcp"]);
                """),
        Example.Of("App", "Its own shell", "Started without arguments the program asks for one command after the other. Tab, colors, a history and help work at once.",
            () => new Typed(() => Shop().Run([]), keys => keys.Type("add pear").Enter().Type("ad fig").Enter().Type("exit").Enter()),
            code: """
                UI.App("shop", "Manages a small shop")
                    .Command("add", "Adds an item", c => c
                        .Argument<string>("name", "Its name")
                        .Do(name => UI.Ok($"{name} is in the shop")))
                    .Command("list", "Shows all items", c => c
                        .Do(() => UI.Say("1 pear")))
                    .Shell("shop> ")
                    .Run(args);
                """),
    ];

    /// <summary>What a program shows in a window that is as wide as the picture. On a phone the ends of its lines would be missing.</summary>
    private sealed class Typed(Action program, Action<UiKeys>? keys = null) : UiPart
    {
        private readonly Dictionary<int, Recording> _shown = [];

        protected override UiComponent Build()
        {
            int width = Math.Min(Width, 76);
            if (!_shown.TryGetValue(width, out Recording? shown)) _shown[width] = shown = UI.Test(program, keys, width);
            return shown;
        }
    }

    private static UiCommandBase Shop() => UI.App("shop", "Manages a small shop")
        .Command("add", "Adds an item", c => c.Argument<string>("name", "Its name").Do(name => UI.Ok($"{name} is in the shop")))
        .Command("list", "Shows all items", c => c.Do(() => UI.Say("1 pear")))
        .Shell("shop> ");

    private static UiCommandBase Notes() => UI.App("notes", "Keeps short notes")
        .Option<string?>("theme", "Colors", null).OneOf("nord", "paper")
        .Count("verbose|v", "Says more")
        .Before((theme, level) => UI.Say($"theme {theme}, level {level}"))
        .Command("list", "Shows all notes", c => c.Do(() => UI.Ok("3 notes")));

    private static UiCommandBase Stock() => UI.App("shop", "Manages a small shop")
        .Json()
        .Command("add", "Adds an item", c => c
            .Argument<string>("name", "Its name")
            .Option("count|n", "How many", 1).Range(1, 100)
            .Do((name, count) => UI.Ok($"{count} x {name}")))
        .Command("list", "Shows all items", c => c.Do(() =>
        {
            UI.Heading("In the shop");
            UI.Table(["Item", "In stock"], [["Apple", 3], ["Pear", 12]]);
        }));

    private static UiCommandBase Tools() => UI.App("shop", "Manages a small shop")
        .Json()
        .Mcp()
        .Command("list", "Shows all items", c => c
            .ReadOnly()
            .Do(() => UI.Table(["Item", "In stock"], [["Apple", 3], ["Pear", 12]])))
        .Command("remove", "Takes an item away", c => c
            .Argument<string>("name", "Its name")
            .Do(name => UI.Ok($"{name} is gone")));

    private static UiCommand Deploy() => UI.App("site", "Works with a website")
        .Command("deploy", "Brings it online", c => c
            .Option("target", "Where to", "test").OneOf("test", "production")
            .Do(target => UI.Ok($"Online: {target}")));
}
