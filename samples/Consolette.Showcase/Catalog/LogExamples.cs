namespace Consolette.Showcase.Catalog;

/// <summary>Lines of a log, and the last ones of them inside a live screen.</summary>
public static class LogExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Movie.Example("Log", "Write a log", "Values stand behind the text with their names. From gives a part of the program its own name.",
            """
            UI.Log.Info("Server started", ("port", 5000));
            var orders = UI.Log.From("Orders");
            orders.Debug("Reading the new orders");
            orders.Ok("Saved", ("id", 4711), ("total", 19.9));
            orders.Warn("The bank answers slowly", ("seconds", 12.4));
            orders.Error("Not saved", ("id", 4712));
            """,
            wait =>
            {
                UiLog log = Quiet();
                log.Info("Server started", ("port", 5000));
                wait(0.8);
                UiLog orders = log.From("Orders");
                orders.Debug("Reading the new orders");
                wait(1.2);
                orders.Ok("Saved", ("id", 4711), ("total", 19.9));
                wait(1.6);
                orders.Warn("The bank answers slowly", ("seconds", 12.4));
                wait(0.4);
                orders.Error("Not saved", ("id", 4712));
            }, still: 1, every: 0.4),
        Movie.Example("Log", "An error with its reason", "Hand over the exception. The log shows what it says, what caused it and where it happened.",
            """
            try
            {
                File.ReadAllText("/no/such/file");
            }
            catch (IOException error)
            {
                UI.Log.Error("The settings were not read", error);
            }
            """,
            _ =>
            {
                Quiet().Error("The settings were not read", new FileNotFoundException("Could not find the file '/no/such/file'."));
            }, still: 1, moves: false),
        Movie.Example("Log", "Also into a file", "The file gets every line, also the ones that the screen does not show. With the ending .jsonl every line is JSON.",
            """
            UI.Log.AlsoTo("shop.log").AlsoTo("shop.jsonl", LogKind.Warning).Level(LogKind.Warning);
            UI.Log.Info("Server started", ("port", 5000)); // only in shop.log
            UI.Log.Warn("The bank answers slowly", ("seconds", 12.4));
            UI.Rule("shop.log");
            Console.Write(File.ReadAllText("shop.log"));
            UI.Rule("shop.jsonl");
            Console.Write(File.ReadAllText("shop.jsonl"));
            """,
            _ =>
            {
                Quiet().Warn("The bank answers slowly", ("seconds", 12.4));
                UI.Rule("shop.log");
                UiLog file = Quiet().Style(LogStyles.Columns with { Time = "yyyy-MM-dd HH:mm:ss.fff" });
                file.Info("Server started", ("port", 5000));
                file.Warn("The bank answers slowly", ("seconds", 12.4));
                UI.Rule("shop.jsonl");
                Quiet().Style(LogStyles.Json).Warn("The bank answers slowly", ("seconds", 12.4));
            }, still: 1, moves: false),
        Movie.Example("Log", "Colors in a text", "In a text with values, tags give colors. The values are never read as tags.",
            """
            string name = "Ann";
            UI.Log.Style(LogStyles.Signs);
            UI.Log.Info($"<b>{name}</> came back after <accent>{12} days</>");
            """,
            _ =>
            {
                string name = "Ann";
                Quiet().Style(LogStyles.Signs).Info($"<b>{name}</> came back after <accent>{12} days</>");
            }, still: 1, moves: false),
        Example.Of("Log", "Values in color", "Highlight finds numbers, addresses, paths and more in the texts. UI.Log.Highlight() does the same for the log of your program.",
            () => new LogView(4)
                .Highlight()
                .Highlight("refused", Tone.Error)
                .Add(LogKind.Info, "GET /api/orders/1041 took 23.5 ms", new DateTime(2026, 5, 4, 9, 12, 7))
                .Add(LogKind.Info, "Read 4.2 MB from https://shop.example.com/feed", new DateTime(2026, 5, 4, 9, 12, 8))
                .Add(LogKind.Warning, "10.0.0.7:5432 refused the connection, try 2 of 5", new DateTime(2026, 5, 4, 9, 12, 9))),
        Movie.Example("Log", "Inside a live screen", "A LogView shows the last lines. Everything that UI.Log writes goes there until the end.",
            """
            var view = new LogView(5).Fill();
            var progress = new Progress();
            var task = progress.Add("Import", 40);
            using (UI.Log.Into(view))
            {
                UI.Live(new Stack(view.InPane("Log"), progress), () =>
                {
                    for (int i = 1; i <= 40; i++)
                    {
                        Thread.Sleep(100); // your work
                        task.Advance();
                        if (i % 5 == 0) UI.Log.Info("Saved", ("rows", i * 100));
                    }
                });
            }
            """,
            wait =>
            {
                TimeProvider clock = UI.Output.Clock;
                LogView view = new LogView(5, clock).Fill();
                var progress = new Progress(clock);
                ProgressTask task = progress.Add("Import", 40);
                UI.Live(new Stack(view.InPane("Log"), progress), () =>
                {
                    for (int i = 1; i <= 40; i++)
                    {
                        wait(0.2);
                        task.Advance();
                        if (i % 5 == 0) view.Log.Info("Saved", ("rows", i * 100));
                    }
                });
            }),
        Example.Of("Log", "Lines from somewhere else", "A LogView can also show lines that you read from a file.",
            () => new LogView()
                .Title("Last night")
                .Style(LogStyles.Short)
                .Add(LogKind.Info, "Backup started", new DateTime(2026, 5, 4, 2, 0, 0))
                .Add(LogKind.Warning, "photo-812.jpg is locked", new DateTime(2026, 5, 4, 2, 14, 0))
                .Add(LogKind.Success, "812 files are safe", new DateTime(2026, 5, 4, 2, 31, 0), "Backup", ("size", "4.2 GB"))),
        .. Presets.Examples<LogStyle>("Log", typeof(LogStyles), style => new LogView(20)
            .Style(style)
            .Add(LogKind.Info, "Server started", new DateTime(2026, 5, 4, 9, 12, 7), "Web", ("port", 5000))
            .Add(LogKind.Debug, "Reading the new orders", new DateTime(2026, 5, 4, 9, 12, 8), "Orders")
            .Add(LogKind.Success, "Saved", new DateTime(2026, 5, 4, 9, 12, 8), "Orders", ("id", 4711), ("total", 19.9))
            .Add(LogKind.Warning, "The bank answers slowly", new DateTime(2026, 5, 4, 9, 12, 20), "Payment", ("seconds", 12.4))
            .Add(LogKind.Error, "Not saved", new DateTime(2026, 5, 4, 9, 12, 21), "Orders", ("id", 4712))),
    ];

    /// <summary>A log of its own, so that an example never changes the settings of the showcase.</summary>
    private static UiLog Quiet() => UI.Log.Copy();
}
