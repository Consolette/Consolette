namespace Consolette.Showcase.Catalog;

/// <summary>What the library finds out about the terminal by itself, and what the terminal can do for a program.</summary>
public static class TerminalExamples
{
    private static readonly string[] Requests =
    [
        "2026-03-14 10:41:07 INFO  GET https://shop.example.com/cart?id=7 took 23.5 ms",
        "2026-03-14 10:41:09 WARN  /var/log/shop/orders.log is 1.2 GB, 91% full",
        "2026-03-14 10:41:12 ERROR user=\"ann\" from 10.0.0.7:5432 retry=true v2.4.1",
    ];

    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Terminal", "What it can do", "Everything that was found out. A program can use it too: if (UI.Terminal.CanMove) and so on.",
            () => new TerminalInfo
            {
                Name = "kitty", Size = (120, 34), Colors = ColorMode.TrueColor, IsLight = false, Background = "#1e1e2e", Pictures = PictureMode.Kitty,
                HasLinks = true, CanCopy = true, CanNotify = true, HasTabState = true, CanMove = true,
            },
            code: "UI.Terminal.Print();"),
        new()
        {
            Component = "Terminal", Name = "Light or dark", Theme = UiThemes.Latte,
            Description = "The library asks the terminal for its background. Auto gives every theme a partner: here Mocha becomes Latte in a light window.",
            Build = _ => new Stack(Lines.Heading("Acme services"), Lines.Ok("Deploy finished"), Lines.Warn("One server is slow"), new ProgressBar("Backup", 78)),
            Code = """
                UI.Theme = UiThemes.Mocha.Auto();
                UI.Heading("Acme services");
                UI.Ok("Deploy finished");
                UI.Warn("One server is slow");
                new ProgressBar("Backup", 78).Print();
                UI.Theme = UiThemes.Auto; // what you get without a word: Aurora or Daybreak
                """,
        },
        Example.Of("Terminal", "Values in color", "For the output of other programs: numbers, units, addresses, paths, dates and names get a color. The text stays the same.",
            () => new Stack([.. Requests.Select(line => UI.Line(line).Highlight())]),
            code: """
                string[] lines =
                [
                    "2026-03-14 10:41:07 INFO  GET https://shop.example.com/cart?id=7 took 23.5 ms",
                    "2026-03-14 10:41:09 WARN  /var/log/shop/orders.log is 1.2 GB, 91% full",
                    "2026-03-14 10:41:12 ERROR user=\"ann\" from 10.0.0.7:5432 retry=true v2.4.1",
                ];
                // The same for a pipe: while (Console.ReadLine() is { } line) UI.Highlight(line);
                foreach (string line in lines) UI.Highlight(line);
                """),
        Example.Of("Terminal", "Your own words", "Name the words that matter. Upper and lower case are the same.",
            () => UI.Line("Order 1041 waits: timeout at the bank, retry in 30 s").Highlight().Highlight("timeout", Tone.Error).Highlight("retry", Tone.Warning)),
        Example.Of("Terminal", "Into the clipboard", "Works through SSH too. A terminal can refuse, so show the text as well.",
            () => new Stack(UI.Line("Your key: ").Accent("7F3A-22-KLM"), Lines.Muted("It is in the clipboard.")),
            code: """
                UI.Line("Your key: ").Accent("7F3A-22-KLM").Print();
                if (UI.Copy("7F3A-22-KLM")) UI.Muted("It is in the clipboard.");
                """),
        Example.Of("Terminal", "A message on the desktop", "Calls somebody who looks at another window: the program is done, went wrong or asks something. Only terminals that are known to show it get it.",
            () => new Pane(new Stack(UI.Line().Muted("shop"), UI.Line("Delete the old ones?"))).Style(PaneStyles.Rounded),
            code: """
                UI.NotifyAfter = TimeSpan.FromSeconds(30); // from now on after everything that takes longer
                UI.Status("Backup", () => Thread.Sleep(40_000));
                if (UI.Confirm("Delete the old ones?")) UI.Ok("Deleted");

                UI.Notify("Backup", "1,204 files are safe"); // or by yourself, in the middle of the work
                """),
        Example.Of("Terminal", "What the tab says", "A person with many tabs sees which program works, which one waits for an answer and which one is done. You write nothing for it.",
            () => new KeyValueList().Add("backup", UI.Line().Accent("● ").Text("works, 33%")).Add("deploy", UI.Line().Warning("? ").Text("waits: Delete the old ones?"))
                .Add("tests", UI.Line().Success("✓ ").Text("done")).Add("import", UI.Line().Error("✗ ").Text("went wrong: no answer")),
            code: """
                UI.Progress("Backup", 3, task =>
                {
                    task.Advance();                                  // it works, 33%
                    if (!UI.Confirm("Delete the old ones?")) return; // it waits for an answer
                    task.Advance(2);
                });                                                  // it is done
                UI.WindowTitle = "Backup: done"; // a title of your own. The old one comes back at the end
                """),
        Example.Of("Terminal", "Without drawings", "For screen readers: words instead of signs, lists instead of charts, no movement. A user switches it on with the variable CONSOLETTE_PLAIN=1.",
            () => Both(Report),
            code: """
                void Report()
                {
                    UI.Ok("Connected");
                    UI.Error("db-2 does not answer");
                    new ProgressBar("Disk", 93).Print();
                    new BarChart().Add("api-1", 41).Add("api-2", 93).Print();
                    new Steps("Build", "Test", "Deploy").Current("Test").Print();
                }

                Recording normal = UI.Record(Report, width: 26);
                UI.Plain = true;
                Recording plain = UI.Record(Report, width: 26);
                UI.Plain = false;
                new Columns(normal.InPane("Normal"), plain.InPane("Plain")).Print();
                """),
        Example.Of("Terminal", "A window in words", "The keys work in it as always. The sign > stands where the user is, and after a key only what is new is said.",
            () => Talk().InPane("What is said"),
            code: """
                var towns = new Select<string>("Town").Items("London", "Leeds", "York");
                UI.Plain = true;
                Recording talk = UI.Test(
                    () => UI.FullScreen(towns),
                    keys => keys.Down().Down().Type("q"),
                    width: 40);
                UI.Plain = false;
                talk.InPane("What is said").Print();
                """),
    ];

    private static Recording Talk()
    {
        bool before = UI.Plain;
        try
        {
            UI.Plain = true;
            return UI.Test(() => UI.FullScreen(new Select<string>("Town").Items("London", "Leeds", "York")), keys => keys.Down().Down().Type("q"), width: 40);
        }
        finally
        {
            UI.Plain = before;
        }
    }

    private static void Report()
    {
        UI.Ok("Connected");
        UI.Error("db-2 does not answer");
        new ProgressBar("Disk", 93).Print();
        new BarChart().Add("api-1", 41).Add("api-2", 93).Print();
        new Steps("Build", "Test", "Deploy").Current("Test").Print();
    }

    private static Columns Both(Action report)
    {
        bool before = UI.Plain;
        try
        {
            UI.Plain = false;
            Recording normal = UI.Record(report, width: 26);
            UI.Plain = true;
            Recording plain = UI.Record(report, width: 26);
            UI.Plain = before;
            return new Columns(normal.InPane("Normal"), plain.InPane("Plain"));
        }
        finally
        {
            UI.Plain = before;
        }
    }
}
