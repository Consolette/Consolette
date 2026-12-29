namespace Consolette.Showcase.Catalog;

/// <summary>How long something takes, and how much time is left.</summary>
public static class TimeCounterExamples
{
    private static readonly TimeSpan Break = TimeSpan.FromSeconds(9);

    public static IReadOnlyList<Example> All { get; } =
    [
        Movie.Example("TimeCounter", "How long it takes", "UI.Time runs your work and shows the time beside the text. One line stays. In a pipe or on a build server it is written without codes.",
            """
            UI.Time("Build", () => Thread.Sleep(3200)); // your work
            """,
            wait => UI.Time("Build", () => wait(3.2)), every: 0.25),
        Movie.Example("TimeCounter", "The parts of the work", "The work can have the counter. Lap says that a part is done, and its time stands below.",
            """
            UI.Time("Build", time =>
            {
                Thread.Sleep(1200); // your work
                time.Lap("Restore");
                Thread.Sleep(3400);
                time.Lap("Compile");
                Thread.Sleep(800);
                time.Lap("Pack");
            });
            """,
            wait => UI.Time("Build", time =>
            {
                wait(1.2);
                time.Lap("Restore");
                wait(3.4);
                time.Lap("Compile");
                wait(0.8);
                time.Lap("Pack");
            }), still: 1, every: 0.4),
        Movie.Example("TimeCounter", "A result", "What the work returns comes back, also with \"await\". When it throws, the line says why.",
            """
            int orders = await UI.Time("Reading the orders", async () =>
            {
                await Task.Delay(2300); // your work
                return 1204;
            });
            UI.Say($"<b>{orders}</> orders");
            """,
            wait =>
            {
                int orders = UI.Time("Reading the orders", () =>
                {
                    wait(2.3);
                    return 1204;
                });
                UI.Say($"<b>{orders}</> orders");
            }, still: 1, every: 0.25),
        Movie.Example("TimeCounter", "The time that is left", "UI.Countdown waits and shows it. At the end nothing stays, and shortly before it becomes yellow.",
            """
            UI.Countdown("The server starts again", TimeSpan.FromSeconds(9));
            """,
            wait => Left("The server starts again", TimeCounterStyles.Text, wait), still: 0.4, every: 0.5),
        Movie.Example("TimeCounter", "Beside other parts", "It is a component as all others. In a live picture and in a full screen it moves by itself, also in a card, a table or a pane.",
            """
            var screen = new Columns(
                new StatCard("Running for", new TimeCounter()).Note("since the start"),
                new TimeCounter("Next backup").Down(TimeSpan.FromSeconds(9)).Style(TimeCounterStyles.Ring));
            UI.Live(screen, () => Thread.Sleep(8500)); // your work
            """,
            wait => UI.Live(new Columns(
                new StatCard("Running for", new TimeCounter()).Note("since the start"),
                new TimeCounter("Next backup").Down(Break).Style(TimeCounterStyles.Ring)), () => wait(8.5)), still: 0.4, every: 1),
        Movie.Example("TimeCounter", "With keys", "Pause, Start, Restart and Lap work at any time and from every thread.",
            """
            var time = new TimeCounter("Training").Style(TimeCounterStyles.Digits).Tenths();
            UI.FullScreen(() => time, keys => keys
                .On("Space", "pause", () => _ = time.State == WorkState.Paused ? time.Start() : time.Pause())
                .On("l", "lap", () => time.Lap())
                .On("r", "start again", () => time.Restart()));
            """,
            wait =>
            {
                TimeCounter time = new TimeCounter("Training").Style(TimeCounterStyles.Digits).Tenths();
                UI.Live(new Stack(time, "", new KeyHelp().Add("Space", "pause").Add("l", "lap").Add("r", "start again")), () =>
                {
                    wait(2.4);
                    time.Lap();
                    wait(2.8);
                    time.Lap();
                    wait(0.8);
                    time.Pause();
                    wait(0.4);
                });
            }, still: 0.9, every: 0.4),
        Movie.Example("TimeCounter", "Something at the end", "OnEnd is called once when a countdown is at zero, also when nobody shows it.",
            """
            var tea = new TimeCounter("Tea").Down(TimeSpan.FromSeconds(4)).OnEnd(() => UI.Ok("The tea is ready"));
            UI.Live(tea, () => Thread.Sleep(4200)); // your work
            """,
            wait => UI.Live(new TimeCounter("Tea").Down(TimeSpan.FromSeconds(4)).OnEnd(() => UI.Ok("The tea is ready")), () => wait(4.2)), still: 1, every: 0.25),
        Example.Of("TimeCounter", "A time that you know", "At takes a time from somewhere else, for example from a file.",
            () => new Stack(
                new TimeCounter("Backup").At(TimeSpan.FromMinutes(83)).Stop(),
                new TimeCounter("Import").At(TimeSpan.FromSeconds(4.21)).Stop(),
                new TimeCounter("Upload").At(TimeSpan.FromSeconds(95)).Pause())),
        .. Presets.Of<TimeCounterStyle>(typeof(TimeCounterStyles)).Select(p => Movie.Example("TimeCounter", p.Name, $"TimeCounterStyles.{p.Name}",
            $"UI.Countdown(\"Break\", TimeSpan.FromSeconds(9), TimeCounterStyles.{p.Name});",
            wait => Left("Break", p.Style, wait), still: 0.3, every: 0.5)),
    ];

    /// <summary>The film ends a moment before the countdown, so that its last picture is not empty.</summary>
    private static void Left(string text, TimeCounterStyle style, Action<double> wait)
    {
        _ = UI.CountdownAsync(text, Break, style);
        wait(8);
    }
}
