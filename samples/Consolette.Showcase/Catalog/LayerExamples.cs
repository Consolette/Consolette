using static Consolette.Showcase.Catalog.SampleData;

namespace Consolette.Showcase.Catalog;

internal sealed partial class Movie
{
    /// <summary>
    /// A program that runs in a terminal in memory and gets keys. Every look between the keys is one picture that stays long enough to
    /// read it, and <paramref name="still"/> is the number of the one that is shown first.
    /// </summary>
    public static Example Played(string component, string name, string description, string code, Action program,
        Action<UiKeys, Action<Recording>> keys, int still = 0, int rows = 14, bool moves = true)
    {
        var movie = new Movie(width =>
        {
            var pictures = new List<UiComponent>();
            Recording end = UI.Test(program, pressed => keys(pressed, pictures.Add), width, rows);
            if (end.Height > 0) pictures.Add(end); // a full screen leaves nothing
            return [.. Step.Keys(pictures)];
        });
        return new Example
        {
            Component = component,
            Name = name,
            Description = description,
            Code = code,
            Build = _ => new Picture(movie, () => still, sameHeight: false),
            Steps = moves ? movie.Steps : null,
        };
    }
}

/// <summary>Parts that lie on other parts.</summary>
public static class OverlayExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Overlay", "A box over a table", "Any component lies on any other one. The part below keeps its place.",
            () => new Overlay(Table.From(servers).Style(TableStyles.Rounded)).Show(new Pane("api-2 is busy.").Title("Load"))),
        Example.Of("Overlay", "Dimmed", "Dim makes the part below quiet, so everybody looks at the box.",
            () => new Overlay(Table.From(servers).Style(TableStyles.Rounded)).Show(new Pane("api-2 is busy.").Title("Load")).Dim()),
        Example.Of("Overlay", "At a corner", "There are nine places: the middle, four sides and four corners.",
            () => new Overlay(new CodeBlock(program, "cs").Title("Program.cs"))
                .Show(new Pane("2 errors").Style(PaneStyles.Heavy), Spot.BottomRight)),
        Example.Of("Overlay", "Several parts", "The last one is on top.",
            () => new Overlay(new CodeBlock(json, "json"))
                .Show(new Pane("Order 1041").Border(Tone.Info), Spot.TopRight)
                .Show(new Pane("paid").Border(Tone.Success), Spot.Right)
                .Show(new Pane("no note").Border(Tone.Warning), Spot.BottomRight)),
        Example.Of("Overlay", "Wide characters", "A box may cut a wide character in the middle. The other half becomes empty, and nothing moves.",
            () => new Overlay(new Pane("東京サーバーが動いています\n大阪サーバーが動いています\n京都サーバーが動いています\n東京サーバーが動いています\n大阪サーバーが動いています"))
                .Show(new Pane("OK").Style(PaneStyles.Rounded))),
        .. Presets.Examples<OverlayStyle>("Overlay", typeof(OverlayStyles),
            style => new Overlay(Table.From(servers).Style(TableStyles.Rounded)).Show(new Pane("api-2 is busy.").Title("Load")).Style(style)),
    ];
}

/// <summary>Questions with buttons.</summary>
public static class DialogExamples
{
    private static UiComponent Servers() => Table.From(servers).Style(TableStyles.Airy).InPane("Servers");

    private static Form Fields() => new Form().Text("name", "Name", x => x.Required()).Select("city", "City", ["London", "Leeds", "Durham"]);

    public static IReadOnlyList<Example> All { get; } =
    [
        Movie.Played("Dialog", "One line of code", "True for the first button. The arrows and the first letter choose, Esc is the second button.",
            "bool ok = UI.Dialog(\"Send the report?\", \"Five people will get it.\");",
            () => UI.Dialog("Send the report?", "Five people will get it."),
            (keys, look) => keys.Look(look).Right().Look(look).Left().Look(look).Enter()),
        Movie.Played("Dialog", "Over a full screen", "The same call lies on the picture and gives it back. The picture below becomes quiet.",
            """
            UI.FullScreen(
                () => Table.From(servers).Style(TableStyles.Airy).InPane("Servers"),
                key => key.Key != ConsoleKey.R || !UI.Dialog("Restart api-2?", "It is busy.", "Restart", "Wait"));
            """,
            () => UI.FullScreen(Servers, key => key.Key != ConsoleKey.R || !UI.Dialog("Restart api-2?", "It is busy.", "Restart", "Wait")),
            (keys, look) => keys.Look(look).Type("r").Look(look).Right().Look(look).Enter().Look(look).Type("r").Enter(), still: 1),
        Asked.Of("Dialog", "Your own buttons", "The answer is the text of the button. A red button is never the one for Enter, so nobody deletes something by accident.", "string what",
            () => new Dialog("Delete 3 files?")
                .Show("They cannot be restored.")
                .Button("Delete", Tone.Error)
                .Button("Archive", Tone.Warning)
                .Button("Keep")),
        Example.Of("Dialog", "A form", "Tab goes through the fields and the buttons. Add checks the fields, Cancel does not.",
            () => new Dialog("New server").Show(Fields()).Button("Add", Tone.Success).Button("Cancel").Type("web-3"),
            code: """
                var form = new Form()
                    .Text("name", "Name", x => x.Required())
                    .Select("city", "City", ["London", "Leeds", "Durham"]);
                string what = new Dialog("New server").Show(form).Button("Add", Tone.Success).Button("Cancel").Ask();
                if (what == "Add") UI.Ok($"{form.Answer!.Text("name")} was added");
                """),
        Example.Of("Dialog", "Any content", "A table, a chart, a picture: everything fits in. What is too long scrolls.",
            () => new Dialog("Move these servers?").Show(Table.From(servers.Take(3)).Style(TableStyles.Airy)).Button("Move").Button("Cancel"),
            code: """
                bool move = UI.Dialog("Move these servers?", Table.From(servers.Take(3)).Style(TableStyles.Airy), "Move", "Cancel");
                """),
        .. Presets.Examples<DialogStyle>("Dialog", typeof(DialogStyles),
            style => new Dialog("Save the changes?")
                .Show("notes.md was changed.")
                .Button("Save")
                .Button("Discard", Tone.Error)
                .Button("Cancel")
                .Style(style)),
    ];
}

/// <summary>Short messages that go by themselves.</summary>
public static class ToastExamples
{
    private static UiComponent Editor() => new CodeBlock(program, "cs").Title("Program.cs");

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Toast", "Without a full screen", "One line, like UI.Ok. So the same code works everywhere, also in a file.",
            () => UI.Record(() => UI.Toast("Saved")),
            code: "UI.Toast(\"Saved\");"),
        Movie.Example("Toast", "Over a full screen", "It comes into a corner, stays four seconds and goes by itself. The next one stands below it.",
            """
            UI.FullScreen(screen =>
            {
                screen.Show(new CodeBlock(program, "cs").Title("Program.cs"));
                screen.Toast("Saved");
                screen.Toast("2 warnings", Tone.Warning);
                screen.ReadKey();
            });
            """,
            wait => UI.FullScreen(screen =>
            {
                screen.Show(Editor());
                wait(0.5);
                screen.Toast("Saved");
                wait(1);
                screen.Toast("2 warnings", Tone.Warning);
                wait(5);
            }), still: 0.35, rows: 17),
        Movie.Example("Toast", "Over a progress bar", "UI.Toast works from every place of the program, also while something moves.",
            """
            UI.Progress("Copying", 100, task =>
            {
                for (int i = 0; i < 100; i++)
                {
                    Thread.Sleep(60); // your work
                    task.Advance();
                    if (i == 30) UI.Toast("Half a gigabyte is done", Tone.Info);
                }
            });
            """,
            wait => UI.Progress("Copying", 100, task =>
            {
                for (int i = 0; i < 20; i++)
                {
                    wait(0.3);
                    task.Advance(5);
                    if (i == 6) UI.Toast("Half a gigabyte is done", Tone.Info);
                }
            }), still: 0.5, rows: 8),
        Example.Of("Toast", "Title, sign and time", "Stays sets the time, UntilClosed keeps it until you call Close.",
            () => new Toast("shop.zip is ready").Title("Backup").Sign("↓").Stays(TimeSpan.FromSeconds(10)).Style(ToastStyles.Timer)).Moves(100, 100),
        Example.Of("Toast", "Four tones", "The tone gives the color and the sign.",
            () => new Stack(
                new Toast("Saved"),
                new Toast("A new version is there", Tone.Info),
                new Toast("The disk is nearly full", Tone.Warning),
                new Toast("No connection", Tone.Error))),
        Movie.Example("Toast", "Another corner", "At sets the place of one message, UI.Toasts sets it for all of them.",
            """
            UI.FullScreen(screen =>
            {
                screen.Show(new CodeBlock(program, "cs").Title("Program.cs"));
                screen.Toast(new Toast("api-2 is busy", Tone.Warning).At(Spot.Bottom).Style(ToastStyles.Bar));
                screen.ReadKey();
            });
            """,
            wait => UI.FullScreen(screen =>
            {
                screen.Show(Editor());
                screen.Toast(new Toast("api-2 is busy", Tone.Warning).At(Spot.Bottom).Style(ToastStyles.Bar));
                wait(1);
            }), still: 0, rows: 17, moves: false),
        .. Presets.Examples<ToastStyle>("Toast", typeof(ToastStyles),
            style => new Toast("3 files were saved").Title("Backup").Style(style))
            .Zip(Presets.Of<ToastStyle>(typeof(ToastStyles)), (example, look) => look.Style.ShowsTime ? example.Moves(40, 100) : example),
    ];
}

/// <summary>All commands of a program in one list.</summary>
public static class PaletteExamples
{
    private static void Nothing()
    {
    }

    private static Palette Commands() => new Palette()
        .Add("Open file", "o", Nothing).Add("Save", "Ctrl+S", Nothing).Add("Find in files", "F3", Nothing).Add("Close", "Ctrl+W", Nothing);

    private static void Editor()
    {
        string last = "Ctrl+P shows all commands";
        var palette = new Palette()
            .Add("Open file", "o", () => last = "opened")
            .Add("Save", "Ctrl+S", () => last = "saved")
            .Add("Find in files", "F3", () => last = "found")
            .Add("Close", "Ctrl+W", () => last = "closed");
        UI.FullScreen(
            () => new Stack(new CodeBlock(program, "cs").Title("Program.cs"), UI.Line().Accent(last)),
            key => palette.Run(key) || key.Key != ConsoleKey.Q);
    }

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Palette", "From any list", "One line adds a command for every item: its text, what it does, and its key when it has one.",
            () => new Palette("Go to server").Add(SampleData.servers, s => $"{s.Name}  {s.Region}", s => UI.Ok($"Connected to {s.Name}")),
            code: """
                new Palette("Go to server")
                    .Add(servers, s => $"{s.Name}  {s.Region}", s => UI.Ok($"Connected to {s.Name}"))
                    .Run();
                """),
        Movie.Played("Palette", "Over a full screen", "Ctrl+P opens it. The keys of the commands work without the list too, so one list is the whole keyboard of the program.",
            """
            string last = "Ctrl+P shows all commands";
            var palette = new Palette()
                .Add("Open file", "o", () => last = "opened")
                .Add("Save", "Ctrl+S", () => last = "saved")
                .Add("Find in files", "F3", () => last = "found")
                .Add("Close", "Ctrl+W", () => last = "closed");
            UI.FullScreen(
                () => new Stack(new CodeBlock(program, "cs").Title("Program.cs"), UI.Line().Accent(last)),
                key => palette.Run(key) || key.Key != ConsoleKey.Q);
            """,
            Editor,
            (keys, look) => keys.Look(look).Press(ConsoleKey.P, with: ConsoleModifiers.Control).Look(look).Down().Look(look)
                .Type("f").Look(look).Type("f").Look(look).Enter().Look(look).Type("q"), still: 1, rows: 18),
        Movie.Played("Palette", "One line of code", "Outside of a full screen it is a list like all others. One line stays.",
            """
            UI.Palette(p => p
                .Add("Build", "b", () => UI.Ok("Built"))
                .Add("Test", "t", () => UI.Ok("Tested"))
                .Add("Publish", "p", () => UI.Ok("Published")));
            """,
            () => UI.Palette(p => p.Add("Build", "b", () => UI.Ok("Built")).Add("Test", "t", () => UI.Ok("Tested")).Add("Publish", "p", () => UI.Ok("Published"))),
            (keys, look) => keys.Look(look).Down().Look(look).Enter()),
        Example.Of("Palette", "Letters may be left out", "\"ff\" finds \"Find in files\". The best match comes first.",
            () => Commands().Type("ff"),
            code: """
                var palette = new Palette()
                    .Add("Open file", "o", () => { })
                    .Add("Save", "Ctrl+S", () => { })
                    .Add("Find in files", "F3", () => { })
                    .Add("Close", "Ctrl+W", () => { });
                palette.Run();
                """),
        Example.Of("Palette", "Groups", "A group has a name. While somebody searches, only the groups with a result are shown.",
            () => new Palette("Go to").Placeholder("a page")
                .Group("Shop", g => g.Add("Orders", () => { }).Add("Returns", () => { }))
                .Group("People", g => g.Add("Customers", () => { }).Add("Staff", () => { }))),
        Example.Of("Palette", "Your own keys", "OpenWith sets the keys that open it.",
            () => new Palette("Actions").OpenWith("Ctrl+K", ":").Style(PaletteStyles.Keyboard)
                .Add("Restart", "r", () => { })
                .Add("Stop", "s", () => { })),
        .. Presets.Examples<PaletteStyle>("Palette", typeof(PaletteStyles),
            style => new Palette()
                .Add("Open file", "o", () => { })
                .Add("Save", "Ctrl+S", () => { })
                .Add("Close", "Ctrl+W", () => { })
                .Style(style)),
    ];
}

/// <summary>Content that opens and closes.</summary>
public static class SectionExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Section", "Open and closed", "The title is always there, the content only when it is open.",
            () => new Stack(
                new Section("Summary", "12 files were copied.").Open(),
                new Section("Details", "This text is not shown."))),
        Example.Of("Section", "A note beside the title", "It says what is inside, also while the section is closed.",
            () => new Stack(
                new Section("Tests", Table.From(suites).Style(TableStyles.Airy)).Note("214 passed").Open(),
                new Section("Warnings", "None").Note("0"))),
        Example.Of("Section", "Several sections", "An accordion keeps them together. OnlyOne closes the others when one opens.",
            () => new Accordion()
                .Add("What is it?", "A shop for small companies.", open: true)
                .Add("What does it cost?", "Nothing for the first month.")
                .Add("Who made it?", "Five people in London.")
                .OnlyOne()),
        Movie.Played("Section", "With keys", "In a full screen ↑ and ↓ move, Enter opens and closes, Tab goes to the next part. You write nothing for that.",
            """
            var questions = new Accordion()
                .Add("What is it?", "A shop for small companies.", open: true)
                .Add("What does it cost?", "Nothing for the first month.")
                .Add("Who made it?", "Five people in London.");
            UI.FullScreen(() => questions.InPane("Questions"));
            """,
            () =>
            {
                Accordion questions = new Accordion().Add("What is it?", "A shop for small companies.", open: true)
                    .Add("What does it cost?", "Nothing for the first month.").Add("Who made it?", "Five people in London.");
                UI.FullScreen(() => questions.InPane("Questions"));
            },
            (keys, look) => keys.Look(look).Down().Look(look).Enter().Look(look).Up().Look(look).Enter().Look(look).Type("q"), still: 2, rows: 12),
        Example.Of("Section", "Sections in sections", "As deep as you like, with any content.",
            () => new Section("Europe",
                new Section("England", "London\nLeeds").Open(),
                new Section("Austria", "Wien")).Open()),
        .. Presets.Examples<SectionStyle>("Section", typeof(SectionStyles),
            style => new Accordion()
                .Add("Files", "report.md\nphoto.jpg", open: true)
                .Add("Network", "Everything is fine.")
                .Add("Users", "Nobody")
                .Style(style)),
    ];
}

/// <summary>A guided setup.</summary>
public static class GuideExamples
{
    private static void Project(Guide g)
    {
        string name = g.Ask("Name");
        string kind = g.Select("Kind", ["Web", "Console", "Library"]);
        if (g.Confirm("Add tests?", true)) g.Say($"Tests for <accent>{name}</> stand beside the {kind.ToLowerInvariant()} project.");
        g.Ok("4 files were created");
        g.End("Ready", $"cd {name}\ndotnet run");
    }

    private static void Look(UiKeys keys, Action<Recording> look) =>
        keys.Look(look).Type("shop").Look(look).Enter().Look(look).Down().Look(look).Enter().Look(look).Enter();

    private const string Code = """
        UI.Guide("Create a project", g =>
        {
            string name = g.Ask("Name");
            string kind = g.Select("Kind", ["Web", "Console", "Library"]);
            if (g.Confirm("Add tests?", true)) g.Say($"Tests for <accent>{name}</> stand beside the {kind.ToLower()} project.");
            g.Ok("4 files were created");
            g.End("Ready", $"cd {name}\ndotnet run");
        }
        """;

    public static IReadOnlyList<Example> All { get; } =
    [
        Movie.Played("Guide", "From the beginning to the end", "All questions, texts and answers hang on one line. The result is false after Esc.",
            Code + ");", () => UI.Guide("Create a project", Project), Look, still: 5, rows: 20),
        Movie.Example("Guide", "With work", "Status shows a spinner on the line and one row at the end. Progress and lists of tasks work too.",
            """
            UI.Guide("Install", g =>
            {
                g.Status("Loading the list", _ => Thread.Sleep(1200)); // your work
                UI.Progress("Copying", 100, task => task.Advance(100));
                g.End("Installed", "Start it with: shop --help");
            });
            """,
            wait => UI.Guide("Install", g =>
            {
                g.Status("Loading the list", _ => wait(1.2));
                UI.Progress("Copying", 100, task =>
                {
                    for (int i = 0; i < 5; i++)
                    {
                        wait(0.4);
                        task.Advance(20);
                    }
                });
                g.End("Installed", "Start it with: shop --help");
            }), still: 0.55, rows: 12),
        Movie.Played("Guide", "Everything fits in", "Tables, charts, forms and dialogs get the line at their left side by themselves. Part begins a new part.",
            """
            UI.Guide("Move the servers", g =>
            {
                g.Show(Table.From(servers.Take(3)).Style(TableStyles.Airy));
                g.Part("Where to?");
                string city = g.Select("City", ["Leeds", "Bolton"]);
                g.Warn("api-1 is off for a minute");
                g.End($"3 servers move to {city}");
            });
            """,
            () => UI.Guide("Move the servers", g =>
            {
                g.Show(Table.From(servers.Take(3)).Style(TableStyles.Airy));
                g.Part("Where to?");
                string city = g.Select("City", ["Leeds", "Bolton"]);
                g.Warn("api-1 is off for a minute");
                g.End($"3 servers move to {city}");
            }),
            (keys, look) => keys.Look(look).Down().Enter(), still: 1, rows: 24, moves: false),
        Movie.Played("Guide", "Your own question", "Every question of the library works, with all its checks.",
            """
            UI.Guide("Start the shop", g =>
            {
                int port = g.Ask(new NumberBox<int>("Port").Range(1024, 65535).Default(8080));
                string city = g.Ask(new TextBox("City").Suggest("London", "Leeds", "Durham"));
                g.End($"The shop runs in {city} on port {port}");
            });
            """,
            () => UI.Guide("Start the shop", g =>
            {
                int port = g.Ask(new NumberBox<int>("Port").Range(1024, 65535).Default(8080));
                string city = g.Ask(new TextBox("City").Suggest("London", "Leeds", "Durham"));
                g.End($"The shop runs in {city} on port {port}");
            }),
            (keys, look) => keys.Look(look).Type("80").Enter().Look(look).Backspace(2).Type("8081").Look(look).Enter().Type("Za").Look(look).Tab().Enter(), still: 1, rows: 16),
        Movie.Played("Guide", "The user stops", "Esc and Ctrl+C end the guide with your words, and the program goes on.",
            """
            bool ready = new Guide("Delete the shop").OnCancel("Nothing was deleted").Run(g =>
            {
                g.Ask("Type the name of the shop");
                g.End("Deleted");
            });
            """,
            () => new Guide("Delete the shop").OnCancel("Nothing was deleted").Run(g =>
            {
                g.Ask("Type the name of the shop");
                g.End("Deleted");
            }),
            (keys, look) => keys.Look(look).Escape(), still: 1, rows: 12, moves: false),
        .. Presets.Of<GuideStyle>(typeof(GuideStyles)).Select(p => Movie.Played("Guide", p.Name, $"GuideStyles.{p.Name}",
            Code + $", GuideStyles.{p.Name});", () => UI.Guide("Create a project", Project, p.Style), Look, still: 2, rows: 24)),
    ];
}
