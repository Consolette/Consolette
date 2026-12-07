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
    ];

    private static UiCommandBase Notes() => UI.App("notes", "Keeps short notes")
        .Option<string?>("theme", "Colors", null).OneOf("nord", "paper")
        .Count("verbose|v", "Says more")
        .Before((theme, level) => UI.Say($"theme {theme}, level {level}"))
        .Command("list", "Shows all notes", c => c.Do(() => UI.Ok("3 notes")));

    private static UiCommand Deploy() => UI.App("site", "Works with a website")
        .Command("deploy", "Brings it online", c => c
            .Option("target", "Where to", "test").OneOf("test", "production")
            .Do(target => UI.Ok($"Online: {target}")));
}
